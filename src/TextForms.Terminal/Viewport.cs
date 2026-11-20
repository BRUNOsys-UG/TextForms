using System.Drawing;

namespace TextForms.Terminal;

/// <summary>
/// Relates the three sizes TextForms distinguishes: the virtual screen, the physical
/// terminal and the part of the virtual screen that is currently visible.
/// </summary>
public static class Viewport
{
    /// <summary>The virtual screen never shrinks below <paramref name="minimum"/>.</summary>
    public static Size GetVirtualSize(Size terminal, Size minimum) =>
        new(Math.Max(terminal.Width, minimum.Width), Math.Max(terminal.Height, minimum.Height));

    /// <summary>
    /// The visible part of the virtual screen. If the terminal is smaller than the
    /// virtual screen, the user sees a centered cut-out.
    /// </summary>
    public static Rectangle GetVisibleRegion(Size virtualSize, Size terminal)
    {
        int width = Math.Min(virtualSize.Width, Math.Max(terminal.Width, 0));
        int height = Math.Min(virtualSize.Height, Math.Max(terminal.Height, 0));
        return new Rectangle((virtualSize.Width - width) / 2, (virtualSize.Height - height) / 2, width, height);
    }
}
