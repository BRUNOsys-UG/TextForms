using System.Runtime.CompilerServices;
using System.Runtime.Loader;

// The runtime requires this exact name in the global namespace.
internal static class StartupHook
{
    public static void Initialize()
    {
        string directory = Path.GetDirectoryName(typeof(StartupHook).Assembly.Location)!;
        string applicationDirectory = Path.GetDirectoryName(Environment.GetEnvironmentVariable("TEXTFORMS_RUNNER_APPLICATION"))
            ?? AppContext.BaseDirectory;
        // --depsfile points at the runner for classic EXEs. Their own relative assets must
        // still resolve against the application's directory, not the runner's directory.
        AppContext.SetData("APP_CONTEXT_BASE_DIRECTORY", Path.TrimEndingDirectorySeparator(applicationDirectory) + Path.DirectorySeparatorChar);
        AssemblyLoadContext.Default.Resolving += (_, name) =>
        {
            string path = Path.Combine(directory, name.Name + ".dll");
            if (File.Exists(path)) return AssemblyLoadContext.Default.LoadFromAssemblyPath(path);
            string cultureDirectory = string.IsNullOrEmpty(name.CultureName) ? applicationDirectory
                : Path.Combine(applicationDirectory, name.CultureName);
            foreach (string extension in new[] { ".dll", ".exe" })
            {
                path = Path.Combine(cultureDirectory, name.Name + extension);
                if (File.Exists(path)) return AssemblyLoadContext.Default.LoadFromAssemblyPath(path);
            }
            return null;
        };
        string? config = Environment.GetEnvironmentVariable("TEXTFORMS_RUNNER_APP_CONFIG");
        if (!string.IsNullOrEmpty(config)) AppContext.SetData("APP_CONFIG_FILE", config);
        Start();
    }

    // Resolve dependencies only after the resolver above is registered.
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void Start() => TextForms.Runner.Hook.RunnerRuntime.Start();
}
