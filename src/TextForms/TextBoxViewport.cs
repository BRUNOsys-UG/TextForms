using System.Runtime.InteropServices;
using TextForms.Presenters;

namespace TextForms;

/// <summary>Scrolls a multiline TextBox without changing its text, caret or selection, in GUI and TUI mode.</summary>
public static class TextBoxViewport
{
    /// <summary>
    /// Sets the first visible zero-based line and character column. Use WordWrap=false for
    /// stable document lines and horizontal scrolling. This operation does not move focus.
    /// </summary>
    public static void ScrollTo(TextBox textBox, int firstLine, int firstColumn = 0)
    {
        ArgumentNullException.ThrowIfNull(textBox);
        ObjectDisposedException.ThrowIf(textBox.IsDisposed, textBox);
        ArgumentOutOfRangeException.ThrowIfNegative(firstLine);
        ArgumentOutOfRangeException.ThrowIfNegative(firstColumn);
        if (!textBox.Multiline) throw new ArgumentException("A multiline TextBox is required.", nameof(textBox));
        if (TerminalSession.FindFor(textBox) is not null)
        {
            TextBoxPresenter.ScrollTo(textBox, firstLine, firstColumn);
            return;
        }
        IntPtr handle = textBox.Handle;
        int currentLine = (int)SendMessage(handle, 0x00CE, IntPtr.Zero, IntPtr.Zero); // EM_GETFIRSTVISIBLELINE
        SendMessage(handle, 0x0114, (IntPtr)6, IntPtr.Zero); // WM_HSCROLL / SB_LEFT
        SendMessage(handle, 0x00B6, (IntPtr)firstColumn, (IntPtr)(firstLine - currentLine)); // EM_LINESCROLL
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr SendMessage(IntPtr window, uint message, IntPtr wParam, IntPtr lParam);
}
