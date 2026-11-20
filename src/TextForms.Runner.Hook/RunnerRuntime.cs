using System.Reflection;
using HarmonyLib;
using TextForms.Interop;
using TextForms.Terminal;

namespace TextForms.Runner.Hook;

internal static class RunnerRuntime
{
    private static TerminalSession? s_session;
    private static ITerminal? s_terminal;

    internal static void Start()
    {
        AppDomain.CurrentDomain.ProcessExit += (_, _) => Stop();
        AppDomain.CurrentDomain.UnhandledException += (_, _) => Stop();
        try
        {
            if (Thread.CurrentThread.GetApartmentState() != ApartmentState.STA)
                Thread.CurrentThread.SetApartmentState(ApartmentState.STA);

            TerminalEnvironment.Prepare(null);
            // Harmony's net8 build defaults to BinaryFormatter when the switch is absent.
            // Single-file apps need not have the SDK-generated explicit false setting.
            const string formatterSwitch = "System.Runtime.Serialization.EnableUnsafeBinaryFormatterSerialization";
            if (!AppContext.TryGetSwitch(formatterSwitch, out _)) AppContext.SetSwitch(formatterSwitch, false);
            var harmony = new Harmony("TextForms.Runner");
            LegacyResources.Install(harmony);
            Patch(harmony, nameof(Application.Run), [typeof(Form)], nameof(RunForm));
            Patch(harmony, nameof(Application.Run), [typeof(ApplicationContext)], nameof(RunContext));
            Patch(harmony, nameof(Application.Run), [], nameof(RunWithoutForm));
            Patch(harmony, nameof(Application.ExitThread), [], nameof(ExitThread));
            harmony.Patch(typeof(Application).GetMethod(nameof(Application.SetDefaultFont), [typeof(Font)])!,
                postfix: new HarmonyMethod(typeof(RunnerRuntime).GetMethod(nameof(NormalizeFonts), BindingFlags.Static | BindingFlags.NonPublic)!));

            string? script = Environment.GetEnvironmentVariable("TEXTFORMS_RUNNER_INPUT_SCRIPT");
            s_terminal = string.IsNullOrEmpty(script) ? new ConsoleTerminal() : InputScript.Load(script);
            s_session = new TerminalSession(s_terminal);
        }
        catch
        {
            Stop();
            throw;
        }
    }

    private static void Stop()
    {
        TerminalSession? session = Interlocked.Exchange(ref s_session, null);
        if (session is null) return;
        try
        {
            string? capture = Environment.GetEnvironmentVariable("TEXTFORMS_RUNNER_CAPTURE");
            if (!string.IsNullOrEmpty(capture))
                File.WriteAllText(capture, s_terminal is ScriptedTerminal scripted ? scripted.Output.ToString() : session.Screen.ToString());
        }
        finally { session.Dispose(); }
    }

    private static bool RunForm(Form mainForm)
    {
        Session.Run(mainForm);
        return false;
    }

    private static bool RunContext(ApplicationContext context)
    {
        Session.RunContext(context);
        return false;
    }

    private static bool RunWithoutForm()
    {
        using var context = new ApplicationContext();
        Session.RunContext(context);
        return false;
    }

    private static bool ExitThread()
    {
        Session.RequestExit();
        return false;
    }

    private static void NormalizeFonts() => TerminalEnvironment.NormalizeFonts();
    private static TerminalSession Session => s_session ?? throw new InvalidOperationException("The TextForms runner session is not active.");

    private static void Patch(Harmony harmony, string name, Type[] arguments, string prefix) =>
        harmony.Patch(typeof(Application).GetMethod(name, arguments)!,
            prefix: new HarmonyMethod(typeof(RunnerRuntime).GetMethod(prefix, BindingFlags.Static | BindingFlags.NonPublic)!));
}
