namespace RetroForms;

internal sealed class FontDemo : UserControl
{
    private readonly List<Font> _fonts = [];

    public FontDemo()
    {
        Controls.Add(new Label { Text = "Feste Blockschrift: 2, 3 und 4 Zeilen. Kleine Schrift bleibt normal.", Bounds = new Rectangle(12, 4, 620, 24) });
        AddHeading("Font2", "2: Hallo!", 2, new Rectangle(12, 36, 620, 45));
        AddHeading("Font3", "3: Grüße", 3, new Rectangle(12, 96, 620, 60));
        AddHeading("Font4", "4: ÄÖÜ ß", 4, new Rectangle(12, 172, 620, 75));
        Button button = SampleButtons.Create("&Los", new Point(12, 252), 240);
        button.Name = "LargeFontButton"; button.Height = 56; button.Font = CreateFont(2);
        var result = new Label { Name = "FontClickResult", Text = "Button: 0 Klicks", Bounds = new Rectangle(280, 268, 300, 24) };
        int clicks = 0; button.Click += (_, _) => result.Text = $"Button: {++clicks} Klicks";
        Controls.AddRange([button, result]);
    }

    private Font CreateFont(int scale)
    {
        var font = new Font(Font.FontFamily, Font.SizeInPoints * scale, FontStyle.Bold, GraphicsUnit.Point);
        _fonts.Add(font); return font;
    }

    private void AddHeading(string name, string text, int scale, Rectangle bounds) => Controls.Add(new Label
    {
        Name = name, Text = text, Font = CreateFont(scale), Bounds = bounds,
        ForeColor = scale == 2 ? Color.DarkBlue : scale == 3 ? Color.DarkGreen : Color.DarkRed,
    });

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing) foreach (Font font in _fonts) font.Dispose();
    }
}
