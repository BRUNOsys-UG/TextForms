using TextForms;

namespace TextForms.Demo;

internal static class Program
{
    [STAThread]
    private static void Main(string[] args)
    {
        ApplicationConfiguration.Initialize();
        TextFormsApplication.Run(new MainForm());
    }
}
