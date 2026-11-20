namespace RetroForms;

/// <summary>A reusable WinForms control composed entirely of ordinary child controls.</summary>
internal sealed class NestedControlsDemo : UserControl
{
    public NestedControlsDemo()
    {
        Name = "NestedDemo";
        var panel = new Panel { Name = "ScrollPanel", Dock = DockStyle.Fill, Padding = new Padding(8) };
        Controls.Add(panel);
        var editor = new TextBox { Name = "NestedEditor", Dock = DockStyle.Top, Text = "TextBox im UserControl" };
        var hint = new Label { Dock = DockStyle.Top, Height = 32, Text = "Text bearbeiten und markieren: Shift+Pfeile, Strg+A oder Mausziehen" };
        var horizontal = new HScrollBar { Name = "HorizontalScroll", Dock = DockStyle.Bottom, Minimum = 0, Maximum = 119, LargeChange = 20, SmallChange = 1, TabStop = true };
        var vertical = new VScrollBar { Name = "VerticalScroll", Dock = DockStyle.Right, Minimum = 0, Maximum = 99, LargeChange = 10, SmallChange = 1, TabStop = true };
        var viewport = new Panel { Name = "Viewport", Dock = DockStyle.Fill, BackColor = SystemColors.Window };
        var preview = new TextBox
        {
            Name = "ScrollPreview", Dock = DockStyle.Fill, Multiline = true,
            AcceptsReturn = true, WordWrap = false, HideSelection = false,
            BorderStyle = BorderStyle.None, MaxLength = 0,
            Text = string.Join(Environment.NewLine, Enumerable.Range(1, 100)
                .Select(row => $"Zeile {row:000}: " + string.Concat(Enumerable.Repeat("ABCDEFGHIJKLMNOPQRSTUVWXYZ ", 6)))),
        };
        viewport.Controls.Add(preview);
        panel.Controls.AddRange([viewport, vertical, horizontal, editor, hint]);
        void UpdatePreview() => TextForms.TextBoxViewport.ScrollTo(preview, vertical.Value, horizontal.Value);
        preview.TextChanged += (_, _) =>
        {
            int lineCount = Math.Max(1, preview.Lines.Length);
            vertical.Maximum = Math.Max(0, lineCount - 1);
            horizontal.Maximum = Math.Max(0, preview.Lines.Select(line => line.Length).DefaultIfEmpty(0).Max() - 1);
        };
        horizontal.ValueChanged += (_, _) => UpdatePreview();
        vertical.ValueChanged += (_, _) => UpdatePreview();
    }
}
