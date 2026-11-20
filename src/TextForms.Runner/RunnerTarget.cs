using System.Reflection.PortableExecutable;
using System.Text.Json;

namespace TextForms.Runner;

internal sealed record RunnerTarget(string AssemblyPath, string RuntimeConfig, bool IsFrameworkCompatibility, bool Requires32Bit, string? OriginalAssemblyPath = null)
{
    internal static RunnerTarget Resolve(string input, string runnerDirectory)
    {
        string path = Path.GetFullPath(input);
        if (!File.Exists(path)) throw new FileNotFoundException("Application not found.", path);
        if (!path.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) && !path.EndsWith(".dll", StringComparison.OrdinalIgnoreCase))
            throw new NotSupportedException("Pass a managed WinForms .exe or .dll.");

        bool IsManaged(string candidate)
        {
            using var stream = File.OpenRead(candidate);
            using var pe = new PEReader(stream);
            return pe.HasMetadata;
        }

        if (!IsManaged(path))
        {
            if (path.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) && DotNetBundle.IsBundle(path))
                return Resolve(DotNetBundle.Prepare(path), runnerDirectory);
            string sidecar = Path.ChangeExtension(path, ".dll");
            if (!path.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) || !File.Exists(sidecar) || !IsManaged(sidecar))
                throw new NotSupportedException("No managed assembly or .NET single-file bundle found. Native and Native AOT applications are not supported.");
            path = sidecar;
        }

        bool requires32Bit;
        using (var stream = File.OpenRead(path))
        using (var pe = new PEReader(stream))
        {
            if (pe.PEHeaders.CorHeader is not { EntryPointTokenOrRelativeVirtualAddress: not 0 } header)
                throw new NotSupportedException("The assembly has no executable entry point.");
            if ((header.Flags & CorFlags.ILOnly) == 0)
                throw new NotSupportedException("Mixed-mode C++/CLI applications cannot run in this compatibility host.");
            requires32Bit = (header.Flags & CorFlags.Requires32Bit) != 0;
        }

        string config = Path.ChangeExtension(path, ".runtimeconfig.json");
        bool compatibility = !File.Exists(config);
        if (compatibility)
            config = Path.Combine(runnerDirectory, "TextForms.Runner.runtimeconfig.json");
        else
        {
            using JsonDocument document = JsonDocument.Parse(File.ReadAllText(config));
            JsonElement options = document.RootElement.GetProperty("runtimeOptions");
            if (options.TryGetProperty("tfm", out JsonElement tfm)
                && Version.TryParse(tfm.GetString()?.Replace("netcoreapp", "").Replace("net", ""), out Version? version)
                && version.Major < 8)
                throw new NotSupportedException("Modern .NET applications require .NET 8 or newer for this runner.");
            if (options.TryGetProperty("configProperties", out JsonElement properties)
                && properties.TryGetProperty("System.StartupHookProvider.IsSupported", out JsonElement supported)
                && supported.ValueKind == JsonValueKind.False)
                throw new NotSupportedException("This application disables .NET startup hooks.");
            if (!options.TryGetProperty("framework", out _) && !options.TryGetProperty("frameworks", out _))
                throw new NotSupportedException("Self-contained applications need a framework-dependent build for this runner.");
        }
        string original = path;
        if (compatibility) path = LegacyApis.Prepare(path);
        return new RunnerTarget(path, config, compatibility, requires32Bit, OriginalAssemblyPath: original);
    }
}
