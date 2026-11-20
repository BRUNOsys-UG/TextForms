using TextForms;

namespace HelloForms;

internal static class Program
{
    /// <summary>
    /// The only line that differs from a plain WinForms application is the last one:
    /// TextFormsApplication.Run instead of Application.Run.
    ///
    ///   HelloForms.exe          Windows GUI (terminal UI when started in an SSH session)
    ///   HelloForms.exe --tui    terminal UI
    /// </summary>
    [STAThread]
    private static void Main()
    {
        ApplicationConfiguration.Initialize();
        TextFormsApplication.Run(new MainForm());
    }
}
