using System.IO.Compression;
using System.Text;
using System.Text.Json.Nodes;
using Xunit;

namespace TextForms.Runner.Tests;

public sealed class BundleTests
{
    private sealed record BundleFile(string Name, byte Kind, byte[] Data, bool Compressed = false, long? Size = null);
    private const string Config = """
        {"runtimeOptions":{"tfm":"net8.0","includedFrameworks":[
          {"name":"Microsoft.NETCore.App","version":"8.0.0"},
          {"name":"Microsoft.WindowsDesktop.App","version":"8.0.0"}],
          "configProperties":{"System.Reflection.Metadata.MetadataUpdater.IsSupported":false}}}
        """;
    private const string Deps = """
        {"runtimeTarget":{"name":".NETCoreApp,Version=v8.0/win-x64"},"targets":{
          ".NETCoreApp,Version=v8.0/win-x64":{
            "App/1.0":{"dependencies":{"runtimepack.Microsoft.NETCore.App.Runtime.win-x64":"8.0.0","ThirdParty":"1.0"},"runtime":{"App.dll":{}}},
            "runtimepack.Microsoft.NETCore.App.Runtime.win-x64/8.0.0":{"runtime":{"System.Runtime.dll":{}}},
            "ThirdParty/1.0":{"native":{"e_sqlite3.dll":{}}}}},"libraries":{
              "App/1.0":{},"runtimepack.Microsoft.NETCore.App.Runtime.win-x64/8.0.0":{},"ThirdParty/1.0":{}}}
        """;

    [Fact]
    public void ExtractsCompressedFilesRehostsFrameworksAndReusesCache()
    {
        using var fixture = new Fixture();
        string bundle = fixture.Write([
            new("App.dll", 1, [1, 2, 3]),
            new("App.runtimeconfig.json", 4, Encoding.UTF8.GetBytes(Config), true),
            new("App.deps.json", 3, Encoding.UTF8.GetBytes(Deps), true),
            new("System.Runtime.dll", 1, [4, 5]),
            new("e_sqlite3.dll", 2, [6, 7]),
            new("assets/content.txt", 0, Encoding.UTF8.GetBytes("compressed content"), true),
        ]);
        string main = DotNetBundle.Prepare(bundle, fixture.Cache);
        Assert.Equal(new byte[] { 1, 2, 3 }, File.ReadAllBytes(main));
        string directory = Path.GetDirectoryName(main)!;
        Assert.False(File.Exists(Path.Combine(directory, "System.Runtime.dll")));
        Assert.True(File.Exists(Path.Combine(directory, "e_sqlite3.dll")));
        Assert.Equal("compressed content", File.ReadAllText(Path.Combine(directory, "assets", "content.txt")));
        JsonNode config = JsonNode.Parse(File.ReadAllText(Path.ChangeExtension(main, ".runtimeconfig.json")))!;
        Assert.Null(config["runtimeOptions"]!["includedFrameworks"]);
        Assert.Equal(2, config["runtimeOptions"]!["frameworks"]!.AsArray().Count);
        Assert.False(config["runtimeOptions"]!["configProperties"]!["System.Reflection.Metadata.MetadataUpdater.IsSupported"]!.GetValue<bool>());
        JsonNode deps = JsonNode.Parse(File.ReadAllText(Path.ChangeExtension(main, ".deps.json")))!;
        Assert.False(deps["libraries"]!.AsObject().ContainsKey("runtimepack.Microsoft.NETCore.App.Runtime.win-x64/8.0.0"));
        JsonObject target = deps["targets"]![".NETCoreApp,Version=v8.0/win-x64"]!.AsObject();
        Assert.False(target["App/1.0"]!["dependencies"]!.AsObject().ContainsKey("runtimepack.Microsoft.NETCore.App.Runtime.win-x64"));
        Assert.True(target.ContainsKey("ThirdParty/1.0"));
        Assert.Equal(main, DotNetBundle.Prepare(bundle, fixture.Cache));
    }

    [Theory]
    [InlineData("../outside.dll")]
    [InlineData("..\\outside.dll")]
    [InlineData("/absolute.dll")]
    [InlineData("C:\\absolute.dll")]
    [InlineData("sub/../outside.dll")]
    [InlineData("file:stream")]
    [InlineData("sub./file")]
    [InlineData("sub /file")]
    public void RejectsUnsafePathsBeforeExtracting(string name)
    {
        using var fixture = new Fixture();
        string bundle = fixture.Write([new(name, 1, [1])]);
        Assert.Throws<InvalidDataException>(() => DotNetBundle.ReadEntries(bundle));
        Assert.False(Directory.Exists(fixture.Cache));
    }

    [Fact]
    public void RejectsExtremeExpandedBundleSizeBeforeWritingFiles()
    {
        using var fixture = new Fixture();
        string bundle = fixture.Write([
            new("large.dll", 1, [1], Size: 3L * 1024 * 1024 * 1024),
            new("App.runtimeconfig.json", 4, Encoding.UTF8.GetBytes(Config)),
            new("App.deps.json", 3, Encoding.UTF8.GetBytes(Deps)),
        ]);
        Assert.Throws<InvalidDataException>(() => DotNetBundle.ReadEntries(bundle));
        Assert.False(Directory.Exists(fixture.Cache));
    }

    [Fact]
    public void RejectsCumulativeExpandedBundleSizeBeforeWritingFiles()
    {
        using var fixture = new Fixture();
        var files = Enumerable.Range(0, 5)
            .Select(index => new BundleFile($"file-{index}.bin", 0, [1], Size: 2L * 1024 * 1024 * 1024))
            .ToArray();
        string bundle = fixture.Write(files);
        Assert.Throws<InvalidDataException>(() => DotNetBundle.ReadEntries(bundle));
        Assert.False(Directory.Exists(fixture.Cache));
    }

    [Fact]
    public void DetectsSignatureAcrossReadBoundaryButNotUnpopulatedApphost()
    {
        using var fixture = new Fixture();
        string bundle = fixture.Write([new("App.dll", 1, [1])], marker: 65526);
        Assert.True(DotNetBundle.IsBundle(bundle));
        using (var stream = File.OpenWrite(bundle))
        {
            stream.Position = 65526 - 8;
            stream.Write(new byte[8]);
        }
        Assert.False(DotNetBundle.IsBundle(bundle));
    }

    [Fact]
    public void RejectsCompressedOutputLargerThanDeclared()
    {
        using var fixture = new Fixture();
        string bundle = fixture.Write([
            new("App.dll", 1, new byte[100], true, Size: 1),
            new("App.runtimeconfig.json", 4, Encoding.UTF8.GetBytes(Config)),
            new("App.deps.json", 3, Encoding.UTF8.GetBytes(Deps)),
        ]);
        Assert.Throws<InvalidDataException>(() => DotNetBundle.Prepare(bundle, fixture.Cache));
        Assert.Empty(Directory.GetDirectories(fixture.Cache));
    }

    [Fact]
    public void DoesNotOverrideDisabledStartupHooks()
    {
        using var fixture = new Fixture();
        JsonNode config = JsonNode.Parse(Config)!;
        config["runtimeOptions"]!["configProperties"]!["System.StartupHookProvider.IsSupported"] = false;
        string bundle = fixture.Write([
            new("App.dll", 1, [1]),
            new("App.runtimeconfig.json", 4, Encoding.UTF8.GetBytes(config.ToJsonString())),
            new("App.deps.json", 3, Encoding.UTF8.GetBytes(Deps)),
        ]);
        Assert.Throws<NotSupportedException>(() => DotNetBundle.Prepare(bundle, fixture.Cache));
        Assert.False(Directory.Exists(fixture.Cache));
    }

    private sealed class Fixture : IDisposable
    {
        private readonly string _directory = Path.Combine(Path.GetTempPath(), "TextForms-bundle-test-" + Guid.NewGuid());
        internal string Cache => Path.Combine(_directory, "cache");

        internal string Write(BundleFile[] files, int marker = 80)
        {
            Directory.CreateDirectory(_directory);
            string path = Path.Combine(_directory, "App.exe");
            using var stream = File.Create(path);
            using var writer = new BinaryWriter(stream, Encoding.UTF8, true);
            stream.SetLength(marker + 64);
            stream.Position = stream.Length;
            var entries = new List<DotNetBundle.Entry>();
            foreach (BundleFile file in files)
            {
                byte[] data = file.Data;
                if (file.Compressed)
                {
                    using var compressed = new MemoryStream();
                    using (var deflater = new DeflateStream(compressed, CompressionLevel.Optimal, true)) deflater.Write(data);
                    data = compressed.ToArray();
                }
                entries.Add(new(stream.Position, file.Size ?? file.Data.Length, file.Compressed ? data.Length : 0, file.Kind, file.Name));
                writer.Write(data);
            }
            long header = stream.Position;
            writer.Write(6); writer.Write(0); writer.Write(files.Length); writer.Write("fixture"); writer.Write(new byte[40]);
            foreach (DotNetBundle.Entry entry in entries)
            {
                writer.Write(entry.Offset); writer.Write(entry.Size); writer.Write(entry.CompressedSize);
                writer.Write(entry.Kind); writer.Write(entry.Path);
            }
            stream.Position = marker - 8;
            writer.Write(header);
            writer.Write(Convert.FromHexString("8B1202B96A612038727B930214D7A03213F5B9E6EFAE3318EE3B2DCE24B36AAE"));
            return path;
        }

        public void Dispose()
        {
            string full = Path.GetFullPath(_directory);
            if (!full.StartsWith(Path.GetFullPath(Path.GetTempPath()), StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("Test cleanup escaped the temporary directory.");
            if (Directory.Exists(full)) Directory.Delete(full, recursive: true);
        }
    }
}
