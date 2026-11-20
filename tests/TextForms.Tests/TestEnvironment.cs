using System.Runtime.CompilerServices;

namespace TextForms.Tests;

internal static class TestEnvironment
{
    [ModuleInitializer]
    internal static void Initialize()
    {
        // Golden text layouts use the samples' authored 96-DPI coordinates.
        // Apply this before a test can initialize WinForms on a runner's desktop.
        TextForms.Interop.TerminalEnvironment.Prepare(null);
    }
}
