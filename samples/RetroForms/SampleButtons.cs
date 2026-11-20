namespace RetroForms;

/// <summary>
/// Shared construction for sample buttons. Ordinary commands are 28 px high so
/// TextForms treats them as single-line controls, just like its dialog buttons.
/// Grid cells use the same base style; only their layout and state colors differ.
/// </summary>
internal static class SampleButtons
{
    internal static Button Create(string text, Point location, int width) => new()
    {
        Text = text,
        Location = location,
        Size = new Size(width, 28),
        BackColor = SystemColors.Control,
        ForeColor = SystemColors.ControlText,
        FlatStyle = FlatStyle.Standard,
        UseVisualStyleBackColor = false,
    };

    internal static Button CreateCell(Point location, Size size)
    {
        Button button = Create("", location, size.Width);
        button.Size = size;
        button.UseMnemonic = false;
        return button;
    }
}
