using TextForms.Interop;
using TextForms.Terminal;

namespace TextForms;

/// <summary>
/// Entry point for applications that run as Windows GUI or in a terminal from the same build.
/// Replace <c>Application.Run(new MainForm())</c> with <c>TextFormsApplication.Run(new MainForm())</c>;
/// forms and designer files stay as they are.
/// </summary>
public static class TextFormsApplication
{
    /// <summary>Whether the control can dispatch through a terminal session, including from a worker thread.</summary>
    public static bool HasSession(Control control)
    {
        ArgumentNullException.ThrowIfNull(control);
        return TerminalSession.FindFor(control) != null;
    }
    /// <summary>Environment variable that selects the mode: <c>tui</c> or <c>gui</c>.</summary>
    public const string ModeEnvironmentVariable = "TEXTFORMS_MODE";

    /// <summary>
    /// Runs the application with <paramref name="mainForm"/> as its main window, either through
    /// the regular Windows Forms message loop or as a text user interface in the terminal.
    /// </summary>
    public static void Run(Form mainForm, TextFormsOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(mainForm);
        options ??= new TextFormsOptions();

        if (ResolveMode(options.Mode) == TextFormsMode.Native)
        {
            NativeConsole.DetachIfOwned();
            Application.Run(mainForm);
            return;
        }

        ITerminal? terminal = options.Terminal;
        if (terminal is null)
        {
            NativeConsole.EnsureAttached();
            terminal = new ConsoleTerminal();
        }

        using var session = new TerminalSession(terminal, options);
        session.Run(mainForm);
    }

    /// <summary>Determines the mode the application will run in.</summary>
    public static TextFormsMode ResolveMode(TextFormsMode requested = TextFormsMode.Auto) =>
        ResolveMode(
            requested,
            Environment.GetCommandLineArgs().Skip(1),
            Environment.GetEnvironmentVariable,
            Environment.UserInteractive);

    internal static TextFormsMode ResolveMode(
        TextFormsMode requested,
        IEnumerable<string> arguments,
        Func<string, string?> getEnvironmentVariable,
        bool userInteractive)
    {
        if (requested != TextFormsMode.Auto)
        {
            return requested;
        }

        foreach (string argument in arguments)
        {
            if (argument.Equals("--tui", StringComparison.OrdinalIgnoreCase))
            {
                return TextFormsMode.Terminal;
            }

            if (argument.Equals("--gui", StringComparison.OrdinalIgnoreCase))
            {
                return TextFormsMode.Native;
            }
        }

        switch (getEnvironmentVariable(ModeEnvironmentVariable)?.Trim().ToLowerInvariant())
        {
            case "tui" or "terminal" or "text":
                return TextFormsMode.Terminal;
            case "gui" or "native":
                return TextFormsMode.Native;
        }

        // No desktop to show windows on (service session, Server Core over SSH), or a remote shell.
        bool remoteShell = !string.IsNullOrEmpty(getEnvironmentVariable("SSH_CONNECTION"))
            || !string.IsNullOrEmpty(getEnvironmentVariable("SSH_CLIENT"));
        return !userInteractive || remoteShell ? TextFormsMode.Terminal : TextFormsMode.Native;
    }
}
