using System.Diagnostics;

namespace TextForms.Runner;

internal static class Program
{
    private const string Usage = """
        TextForms.Runner [options] <application.exe|application.dll> [--] [application arguments]

        Runs WinForms applications through TextForms without changing their binaries.
        Modern .NET: .NET 8+ applications, including apphost and single-file EXEs.
        Classic .NET Framework: managed EXEs run in modern .NET compatibility mode, not CLR 4.
        Windows and an installed .NET Desktop Runtime are required.

        Options (before the application path):
          --dotnet <path>          Select a dotnet host, e.g. the x86 host for 32-bit applications.
          --input-script <json>    Replay keyboard input instead of opening a real terminal.
          --capture <path>         Save terminal output at process exit (VT text with input scripts).
          --help                  Show this help.

        Example: TextForms.Runner.exe "C:\Tools\LegacyApp.exe" -- "an argument"
        """;

    private static int Main(string[] args)
    {
        if (args.Length == 0 || args[0] is "--help" or "-h")
        {
            Console.WriteLine(Usage);
            return args.Length == 0 ? 2 : 0;
        }
        try
        {
            if (!OperatingSystem.IsWindows()) throw new PlatformNotSupportedException("The WinForms runner requires Windows.");
            string dotnet = Environment.GetEnvironmentVariable("DOTNET_HOST_PATH") ?? "dotnet";
            bool explicitHost = false;
            string? script = null;
            string? capture = null;
            int index = 0;
            while (index < args.Length && args[index].StartsWith("--", StringComparison.Ordinal))
            {
                string option = args[index++];
                if (index >= args.Length) throw new ArgumentException($"Missing value for {option}.");
                string value = args[index++];
                switch (option)
                {
                    case "--dotnet": dotnet = value; explicitHost = true; break;
                    case "--input-script": script = Path.GetFullPath(value); break;
                    case "--capture": capture = Path.GetFullPath(value); break;
                    default: throw new ArgumentException($"Unknown runner option: {option}.");
                }
            }
            if (index >= args.Length) throw new ArgumentException("Missing application path.");
            RunnerTarget target = RunnerTarget.Resolve(args[index++], AppContext.BaseDirectory);
            if (target.Requires32Bit && !explicitHost && Environment.Is64BitOperatingSystem)
            {
                string x86Host = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "dotnet", "dotnet.exe");
                if (!File.Exists(x86Host))
                    throw new NotSupportedException("This application requires a 32-bit .NET host and Desktop Runtime. Install them or pass --dotnet <x86-dotnet.exe>.");
                dotnet = x86Host;
            }
            if (index < args.Length && args[index] == "--") index++;
            if (script is not null && !File.Exists(script)) throw new FileNotFoundException("Input script not found.", script);
            var start = new ProcessStartInfo(dotnet) { UseShellExecute = false };
            start.ArgumentList.Add("exec");
            start.ArgumentList.Add("--runtimeconfig");
            start.ArgumentList.Add(target.RuntimeConfig);
            if (target.IsFrameworkCompatibility)
            {
                Console.Error.WriteLine("TextForms: .NET Framework compatibility mode on modern .NET; CLR 4-only APIs and native controls are not supported.");
                start.ArgumentList.Add("--depsfile");
                start.ArgumentList.Add(Path.Combine(AppContext.BaseDirectory, "TextForms.Runner.deps.json"));
            }
            start.ArgumentList.Add(target.AssemblyPath);
            foreach (string argument in args[index..]) start.ArgumentList.Add(argument);

            string hook = Path.Combine(AppContext.BaseDirectory, "TextForms.Runner.Hook.dll");
            string? existingHooks = Environment.GetEnvironmentVariable("DOTNET_STARTUP_HOOKS");
            start.Environment["DOTNET_STARTUP_HOOKS"] = string.IsNullOrEmpty(existingHooks) ? hook : hook + Path.PathSeparator + existingHooks;
            start.Environment["TEXTFORMS_MODE"] = "tui";
            start.Environment["TEXTFORMS_RUNNER_INPUT_SCRIPT"] = script;
            start.Environment["TEXTFORMS_RUNNER_CAPTURE"] = capture;
            start.Environment["TEXTFORMS_RUNNER_APP_CONFIG"] = (target.OriginalAssemblyPath ?? target.AssemblyPath) + ".config";
            start.Environment["TEXTFORMS_RUNNER_APPLICATION"] = target.OriginalAssemblyPath ?? target.AssemblyPath;

            using Process child = Process.Start(start) ?? throw new InvalidOperationException("Could not start the application.");
            ConsoleCancelEventHandler cancel = (_, e) => e.Cancel = true;
            Console.CancelKeyPress += cancel;
            try { child.WaitForExit(); }
            finally { Console.CancelKeyPress -= cancel; }
            return child.ExitCode;
        }
        catch (Exception exception)
        {
            Console.Error.WriteLine($"TextForms.Runner: {exception.Message}");
            return 1;
        }
    }
}
