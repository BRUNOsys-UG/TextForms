namespace TextForms;

/// <summary>
/// Converts the pixel coordinates of a form into character cells.
/// <para>
/// Horizontally, one cell corresponds to the average character width of the form's design font,
/// which is what WinForms stores in <see cref="ContainerControl.AutoScaleDimensions"/> (7x15 px
/// for Segoe UI 9pt). Because WinForms scales the layout and this value together, the mapping
/// does not depend on the DPI setting of the machine that runs the application.
/// </para>
/// <para>
/// Vertically there are two densities. Compact: one row per text line, a standard control takes
/// one row. Roomy: two rows per text line, which gives a standard control the three rows it
/// needs for a border above and below its text, as controls had in Visual Basic for MS-DOS.
/// </para>
/// </summary>
public readonly record struct CellMetrics(float CellWidth, float CellHeight, float LineHeight, bool Roomy)
{
    private static readonly SizeF s_defaultCharacterBox = new(7f, 15f);

    public static CellMetrics Create(Form form, SizeF scale, bool roomy)
    {
        SizeF box = s_defaultCharacterBox;
        if (form.AutoScaleMode == AutoScaleMode.Font && form.AutoScaleDimensions is { Width: > 0, Height: > 0 } font)
        {
            box = font;
        }
        else if (form.AutoScaleMode == AutoScaleMode.Dpi)
        {
            float dpiFactor = form.DeviceDpi / 96f;
            box = new SizeF(box.Width * dpiFactor, box.Height * dpiFactor);
        }

        float lineHeight = Math.Max(1f, box.Height * scale.Height);
        return new CellMetrics(
            Math.Max(1f, box.Width * scale.Width),
            roomy ? lineHeight / 2f : lineHeight,
            lineHeight,
            roomy);
    }

    /// <summary>Rows of a control that holds one line of text: three with a border, else one.</summary>
    public int ControlRows => Roomy ? 3 : 1;

    public int ToColumns(int pixels) => (int)MathF.Round(pixels / CellWidth, MidpointRounding.AwayFromZero);

    public int ToRows(int pixels) => (int)MathF.Round(pixels / CellHeight, MidpointRounding.AwayFromZero);

    public int ToPixelsX(int columns) => (int)MathF.Round(columns * CellWidth, MidpointRounding.AwayFromZero);

    public int ToPixelsY(int rows) => (int)MathF.Round(rows * CellHeight, MidpointRounding.AwayFromZero);

    /// <summary>Whether a control of this pixel height was designed for a single line of text.</summary>
    public bool IsSingleLine(int pixelHeight) => pixelHeight < LineHeight * 2f;

    /// <summary>
    /// Maps a pixel rectangle to cells edge by edge, so that controls which touch in pixels
    /// also touch in cells. Used for containers and for controls with several lines.
    /// </summary>
    public Rectangle ToCells(Rectangle pixels)
    {
        int left = ToColumns(pixels.Left);
        int top = ToRows(pixels.Top);
        return new Rectangle(
            left,
            top,
            Math.Max(1, ToColumns(pixels.Right) - left),
            Math.Max(1, ToRows(pixels.Bottom) - top));
    }

    /// <summary>
    /// Maps a single-line control to <paramref name="rows"/> rows around the row that contains
    /// its vertical center. Controls that a designer aligned on a common center line - a label
    /// next to a text box - end up on the same row, whatever their individual heights are.
    /// </summary>
    public Rectangle ToLine(Rectangle pixels, int rows)
    {
        int left = ToColumns(pixels.Left);
        int centerRow = (int)MathF.Floor((pixels.Top + pixels.Height / 2f) / CellHeight + 0.001f);
        return new Rectangle(
            left,
            centerRow - (rows - 1) / 2,
            Math.Max(1, ToColumns(pixels.Right) - left),
            rows);
    }
}
