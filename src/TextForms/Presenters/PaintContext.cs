using TextForms.Terminal;

namespace TextForms.Presenters;

/// <summary>A control and the cells it occupies on the virtual screen.</summary>
internal readonly record struct HitTarget(Control Control, Rectangle Bounds, Rectangle Visible);

/// <summary>Everything a presenter needs while one window is painted.</summary>
public sealed class PaintContext
{
    private readonly PresenterRegistry presenters;
    private readonly Control? focusedControl;
    private readonly List<HitTarget> hitTargets;

    internal PaintContext(PresenterRegistry presenters, Theme theme, CellMetrics metrics,
        Control? focusedControl, List<HitTarget> hitTargets, float imageCellAspectRatio = 0.5f)
    {
        this.presenters = presenters;
        this.focusedControl = focusedControl;
        this.hitTargets = hitTargets;
        Theme = theme;
        Metrics = metrics;
        ImageCellAspectRatio = imageCellAspectRatio;
    }

    public Theme Theme { get; }

    public GlyphSet Glyphs => Theme.Glyphs;

    public CellMetrics Metrics { get; }

    public float ImageCellAspectRatio { get; }

    /// <summary>Draws a host-owned image using the same clipped, cached renderer as PictureBox.
    /// Increment revision when changing pixels in the same image. The host retains ownership.</summary>
    public void DrawImage(Control owner, Image image, Canvas canvas,
        PictureBoxSizeMode mode = PictureBoxSizeMode.Zoom, int revision = 0) =>
        PictureBoxPresenter.PaintImage(owner, owner, image, canvas, mode, ImageCellAspectRatio,
            Metrics.CellWidth, StyleOf(owner).Background, revision);

    /// <summary>Where the terminal cursor belongs, in screen coordinates, if a presenter asked for it.</summary>
    public Point? Cursor { get; private set; }

    public bool IsFocused(Control control) => ReferenceEquals(control, focusedControl);

    /// <summary>Changes whenever the control calls Invalidate, including without a native window.</summary>
    public int GetInvalidationVersion(Control control) => ControlInvalidation.Version(control);

    /// <summary>The style that results from the control's own colors and font.</summary>
    public CellStyle StyleOf(Control control) => StyleMapper.GetStyle(control, Theme);

    /// <summary>The style of a caption that shows the input focus: inverted, as in DOS dialogs.</summary>
    public CellStyle FocusStyleOf(Control control) =>
        StyleOf(control) with { Foreground = Theme.FocusText, Background = Theme.FocusBackground };

    /// <summary>The color of the access key within a caption drawn in <paramref name="style"/>.</summary>
    public TerminalColor MnemonicColor(Control control, CellStyle style)
    {
        if (!control.Enabled)
        {
            return style.Foreground;
        }

        // On the inverted caption of the focused control the highlight would be invisible.
        return style.Background == Theme.FocusBackground ? Theme.ControlBackground : Theme.MnemonicText;
    }

    /// <summary>
    /// Draws a border with a light and a dark edge. Raised borders are light at the top left
    /// (buttons), sunken ones dark (input fields).
    /// </summary>
    public void DrawFrame(Canvas canvas, Rectangle bounds, BoxStyle box, CellStyle style, bool raised)
    {
        CellStyle dark = style with { Foreground = Theme.BorderDark, Attributes = TextAttributes.None };
        CellStyle light = Theme.ThreeD ? dark with { Foreground = Theme.BorderLight } : dark;
        canvas.DrawBox(bounds, box, raised ? light : dark, raised ? dark : light);
    }

    /// <summary>
    /// Draws a vertical scroll bar if <paramref name="total"/> items do not fit into
    /// <paramref name="visible"/> rows. Returns whether it did.
    /// </summary>
    public bool DrawScrollBar(Canvas canvas, int x, int top, int height, int first, int visible, int total, CellStyle style)
    {
        if (height < 2 || total <= visible)
        {
            return false;
        }

        canvas.Set(x, top, Glyphs.ScrollUp, style);
        canvas.Set(x, top + height - 1, Glyphs.ScrollDown, style);
        int track = height - 2;
        int thumb = track <= 1 ? 0 : (int)((long)first * (track - 1) / Math.Max(1, total - visible));
        for (int i = 0; i < track; i++)
        {
            canvas.Set(x, top + 1 + i, i == thumb ? Glyphs.ScrollThumb : Glyphs.ScrollTrack, style);
        }

        return true;
    }

    /// <summary>Places the terminal cursor at a position of the canvas, unless it is clipped away.</summary>
    public void SetCursor(Canvas canvas, Point local)
    {
        if (canvas.IsVisible(local))
        {
            Cursor = canvas.ToScreen(local);
        }
    }

    /// <summary>
    /// Paints the visible children of a container, back to front. In WinForms the first control
    /// of the collection is the topmost one.
    /// </summary>
    public void PaintChildren(Control parent, Canvas canvas)
    {
        Control.ControlCollection children = parent.Controls;
        for (int i = children.Count - 1; i >= 0; i--)
        {
            Control child = children[i];
            if (!child.Visible)
            {
                continue;
            }

            ControlPresenter presenter = presenters.For(child);
            Canvas slice = canvas.Slice(presenters.BoundsOf(child, Metrics));

            // Recorded in paint order, so the last match for a position is the topmost control.
            hitTargets.Add(new HitTarget(child, new Rectangle(slice.Origin, slice.Size), slice.Clip));
            presenter.Paint(child, slice, this);
        }
    }
}
