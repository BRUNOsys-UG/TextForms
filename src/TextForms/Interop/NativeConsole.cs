using System.Runtime.InteropServices;

namespace TextForms.Interop;

/// <summary>
/// Handles the one property of an executable that cannot be switched at run time: its subsystem.
/// An application that should run in both modes from a single build is a console application.
/// </summary>
internal static class NativeConsole
{
    /// <summary>
    /// For native mode: if the application was started from Explorer, Windows opened a console
    /// window just for this process. Release it, so only the forms remain. A console that is
    /// shared with a shell stays untouched.
    /// </summary>
    public static void DetachIfOwned()
    {
        if (GetConsoleWindow() != IntPtr.Zero && GetConsoleProcessList(new uint[2], 2) == 1)
        {
            FreeConsole();
        }
    }

    /// <summary>
    /// For terminal mode: makes sure the process has a console at all. It has none if it was
    /// started from Explorer with a manifest that opts out of the automatic console window.
    /// The call fails harmlessly if the process is already attached to a console.
    /// </summary>
    public static void EnsureAttached()
    {
        if (GetConsoleWindow() == IntPtr.Zero)
        {
            AllocConsole();
        }
    }

    [DllImport("kernel32.dll")]
    private static extern IntPtr GetConsoleWindow();

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern uint GetConsoleProcessList(uint[] lpdwProcessList, uint dwProcessCount);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool FreeConsole();

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool AllocConsole();
}
