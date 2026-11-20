namespace TextForms.Presenters;

/// <summary>Hit testing for the vertical scrollbar drawn by PaintContext.</summary>
internal static class ScrollBar
{
    internal static bool TryScroll(Point cell, Rectangle area, int first, int visible, int total, out int top)
    {
        top = Math.Clamp(first, 0, Math.Max(0, total - visible));
        if (area.Height < 2 || total <= visible || cell.X != area.Right - 1 || cell.Y < area.Top || cell.Y >= area.Bottom)
            return false;
        int row = cell.Y - area.Top;
        int thumb = 1 + (int)((long)top * Math.Max(0, area.Height - 3) / Math.Max(1, total - visible));
        int delta = row == 0 ? -1 : row == area.Height - 1 ? 1 : row < thumb ? -visible : row > thumb ? visible : 0;
        top = Math.Clamp(top + delta, 0, Math.Max(0, total - visible));
        return true;
    }
}
