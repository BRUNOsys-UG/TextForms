using System.Buffers.Binary;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;

namespace TextForms.Runner;

/// <summary>Recognizes a populated .NET single-file apphost, without extracting or loading it.</summary>
internal static class DotNetBundle
{
    // A managed bundle is untrusted input: reject extreme declarations before creating cache files.
    private const long MaxEntryBytes = 2L * 1024 * 1024 * 1024;
    private const long MaxTotalExpandedBytes = 8L * 1024 * 1024 * 1024;
    private const int MaxEntryCount = 20_000;

    private static readonly byte[] s_signature = Convert.FromHexString("8B1202B96A612038727B930214D7A03213F5B9E6EFAE3318EE3B2DCE24B36AAE");

    internal static bool IsBundle(string path)
        => HeaderOffset(path) is not null;

    private static long? HeaderOffset(string path)
    {
        using var stream = File.OpenRead(path);
        byte[] buffer = new byte[65536 + 40];
        int carry = 0;
        Span<byte> header = stackalloc byte[12];
        while (true)
        {
            int read = stream.Read(buffer.AsSpan(carry, 65536));
            if (read == 0) return null;
            int length = carry + read;
            int search = 0;
            while (search <= length - s_signature.Length)
            {
                int relative = buffer.AsSpan(search, length - search).IndexOf(s_signature);
                if (relative < 0) break;
                int marker = search + relative;
                if (marker >= 8)
                {
                    long offset = BinaryPrimitives.ReadInt64LittleEndian(buffer.AsSpan(marker - 8, 8));
                    // Unbundled apphosts also contain the signature, with an offset of zero.
                    if (offset > 0 && offset <= stream.Length - header.Length
                        && RandomAccess.Read(stream.SafeFileHandle, header, offset) == header.Length)
                    {
                        int major = BinaryPrimitives.ReadInt32LittleEndian(header);
                        int minor = BinaryPrimitives.ReadInt32LittleEndian(header[4..]);
                        int files = BinaryPrimitives.ReadInt32LittleEndian(header[8..]);
                        if (major is 2 or 6 && minor == 0 && files is > 0 and <= MaxEntryCount) return offset;
                    }
                }
                search = marker + 1;
            }
            carry = Math.Min(39, length);
            buffer.AsSpan(length - carry, carry).CopyTo(buffer);
        }
    }

    internal sealed record Entry(long Offset, long Size, long CompressedSize, byte Kind, string Path);

    internal static IReadOnlyList<Entry> ReadEntries(string path)
    {
        long header = HeaderOffset(path) ?? throw new InvalidDataException("Not a .NET bundle.");
        using var stream = File.OpenRead(path);
        using var reader = new BinaryReader(stream, Encoding.UTF8);
        stream.Position = header;
        int major = reader.ReadInt32();
        _ = reader.ReadInt32();
        int count = reader.ReadInt32();
        string ReadString()
        {
            int length = reader.Read7BitEncodedInt();
            if (length is < 0 or > 4096) throw new InvalidDataException("Invalid bundle path length.");
            byte[] bytes = reader.ReadBytes(length);
            if (bytes.Length != length) throw new EndOfStreamException();
            return new UTF8Encoding(false, true).GetString(bytes);
        }
        _ = ReadString(); // Bundle ID.
        stream.Position += 40; // Deps/runtimeconfig locations and flags (v2+).
        var entries = new List<Entry>(count);
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        long totalExpanded = 0;
        for (int index = 0; index < count; index++)
        {
            long offset = reader.ReadInt64(), size = reader.ReadInt64();
            long compressed = major >= 6 ? reader.ReadInt64() : 0;
            byte kind = reader.ReadByte();
            string name = ReadString();
            long stored = compressed > 0 ? compressed : size;
            if (offset < 0 || size < 0 || compressed < 0 || offset > header || stored > header - offset)
                throw new InvalidDataException("Bundle entry exceeds its payload bounds.");
            if (size > MaxEntryBytes || size > MaxTotalExpandedBytes - totalExpanded)
                throw new InvalidDataException("Bundle declares too much expanded data.");
            totalExpanded += size;
            _ = ExtractionPath(Path.GetTempPath(), name);
            if (!names.Add(name.Replace('\\', '/'))) throw new InvalidDataException("Duplicate bundle entry.");
            entries.Add(new Entry(offset, size, compressed, kind, name));
        }
        return entries;
    }

    internal static string ExtractionPath(string directory, string relative)
    {
        if (Path.IsPathRooted(relative) || relative.Contains(':') || relative.Contains('\0')
            || relative.Split('/', '\\').Any(part => part.Length == 0 || part is "." or ".." || part.EndsWith('.') || part.EndsWith(' ')))
            throw new InvalidDataException("Unsafe bundle entry path.");
        string root = Path.GetFullPath(directory).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
        string result = Path.GetFullPath(Path.Combine(root, relative.Replace('/', Path.DirectorySeparatorChar)));
        if (!result.StartsWith(root, StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException("Bundle entry escapes its directory.");
        return result;
    }

    internal static string Prepare(string path, string? cacheRoot = null)
    {
        IReadOnlyList<Entry> entries = ReadEntries(path);
        Entry configEntry = entries.SingleOrDefault(entry => entry.Kind == 4)
            ?? throw new NotSupportedException("The bundle has no unique runtime configuration.");
        Entry depsEntry = entries.SingleOrDefault(entry => entry.Kind == 3)
            ?? throw new NotSupportedException("The bundle has no unique dependency manifest.");
        if (!configEntry.Path.EndsWith(".runtimeconfig.json", StringComparison.Ordinal))
            throw new InvalidDataException("Invalid bundle runtime configuration name.");
        string assemblyName = configEntry.Path[..^".runtimeconfig.json".Length] + ".dll";
        if (!entries.Any(entry => entry.Path == assemblyName)) throw new NotSupportedException("The bundle entry assembly could not be identified.");

        using var source = File.OpenRead(path);
        JsonObject ReadJson(Entry entry)
        {
            if (entry.Size > 16 * 1024 * 1024) throw new InvalidDataException("Bundle metadata is too large.");
            using var output = new MemoryStream();
            CopyEntry(source, entry, output);
            return JsonNode.Parse(output.ToArray())?.AsObject() ?? throw new InvalidDataException("Invalid bundle metadata.");
        }
        JsonObject config = ReadJson(configEntry), deps = ReadJson(depsEntry);
        JsonObject options = config["runtimeOptions"]!.AsObject();
        if (options["configProperties"]?["System.StartupHookProvider.IsSupported"]?.GetValue<bool>() == false)
            throw new NotSupportedException("This bundle disables .NET startup hooks.");
        string tfm = options["tfm"]?.GetValue<string>() ?? "";
        if (!Version.TryParse(tfm.Replace("net", ""), out Version? version) || version.Major < 8)
            throw new NotSupportedException("The bundle requires a .NET 8 or newer WinForms build.");
        if (options.Remove("includedFrameworks", out JsonNode? included)) options["frameworks"] = included;
        if (options["frameworks"] is null && options["framework"] is null)
            throw new NotSupportedException("The bundle has no supported shared framework configuration.");

        // Rehost against the installed runtime. Never mix bundled framework assemblies
        // with that runtime; keep application and third-party dependencies instead.
        var excluded = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        bool Framework(string name) => name.StartsWith("runtimepack.Microsoft.NETCore.App.Runtime.", StringComparison.Ordinal)
            || name.StartsWith("runtimepack.Microsoft.WindowsDesktop.App.Runtime.", StringComparison.Ordinal);
        foreach (JsonObject target in deps["targets"]!.AsObject().Select(pair => pair.Value!.AsObject()))
        {
            foreach (var library in target.ToArray())
            {
                if (Framework(library.Key))
                {
                    foreach (string group in new[] { "runtime", "native", "resources" })
                        if (library.Value?[group] is JsonObject files)
                            foreach (var file in files) excluded.Add(file.Key.Replace('\\', '/'));
                    target.Remove(library.Key);
                }
                else if (library.Value?["dependencies"] is JsonObject dependencies)
                    foreach (string name in dependencies.Select(pair => pair.Key).Where(Framework).ToArray()) dependencies.Remove(name);
            }
        }
        JsonObject libraries = deps["libraries"]!.AsObject();
        foreach (string name in libraries.Select(pair => pair.Key).Where(Framework).ToArray()) libraries.Remove(name);

        source.Position = 0;
        string digest = Convert.ToHexString(SHA256.HashData(source));
        string root = cacheRoot ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "TextForms", "Runner", "Bundles");
        string cached = ExtractionPath(root, "v1-" + digest);
        string main = ExtractionPath(cached, assemblyName);
        if (File.Exists(Path.Combine(cached, ".complete")) && File.Exists(main)) return main;
        string directory = ExtractionPath(root, "v1-" + digest + "-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            foreach (Entry entry in entries)
            {
                if (excluded.Contains(entry.Path.Replace('\\', '/'))) continue;
                string destination = ExtractionPath(directory, entry.Path);
                Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
                using var output = new FileStream(destination, FileMode.CreateNew, FileAccess.Write);
                CopyEntry(source, entry, output);
            }
            File.WriteAllText(ExtractionPath(directory, configEntry.Path), config.ToJsonString());
            File.WriteAllText(ExtractionPath(directory, depsEntry.Path), deps.ToJsonString());
            File.WriteAllText(Path.Combine(directory, ".complete"), path);
            try
            {
                Directory.Move(directory, cached);
                return main;
            }
            catch (IOException) when (File.Exists(Path.Combine(cached, ".complete")) && File.Exists(main))
            {
                // Another runner finished the same digest while this one extracted.
                // Reuse the complete winner and dispose of the redundant staging tree.
                return main;
            }
        }
        finally
        {
            if (Directory.Exists(directory))
                Directory.Delete(directory, recursive: true);
        }
    }

    private static void CopyEntry(FileStream source, Entry entry, Stream destination)
    {
        source.Position = entry.Offset;
        if (entry.CompressedSize == 0)
        {
            byte[] buffer = new byte[65536];
            long remaining = entry.Size;
            while (remaining > 0)
            {
                int count = source.Read(buffer, 0, (int)Math.Min(buffer.Length, remaining));
                if (count == 0) throw new EndOfStreamException();
                destination.Write(buffer, 0, count);
                remaining -= count;
            }
        }
        else
        {
            // Bound the compressed input to this entry, so malformed data cannot consume
            // another file or the manifest. Native output remains unmodified.
            if (entry.CompressedSize > int.MaxValue) throw new InvalidDataException("Compressed bundle entry is too large.");
            byte[] compressed = new byte[(int)entry.CompressedSize];
            source.ReadExactly(compressed);
            using var input = new MemoryStream(compressed, false);
            using var inflater = new DeflateStream(input, CompressionMode.Decompress);
            byte[] buffer = new byte[65536];
            long remaining = entry.Size;
            while (remaining > 0)
            {
                int count = inflater.Read(buffer, 0, (int)Math.Min(buffer.Length, remaining));
                if (count == 0) throw new InvalidDataException("Truncated compressed bundle entry.");
                destination.Write(buffer, 0, count);
                remaining -= count;
            }
            if (inflater.ReadByte() != -1) throw new InvalidDataException("Decompressed bundle entry exceeds its declared size.");
        }
    }
}
