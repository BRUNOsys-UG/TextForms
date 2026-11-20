using TextForms.Presenters;
using TextForms.Terminal;
using Xunit;

namespace TextForms.Tests;

public sealed class BlockFontTests
{
    [Theory]
    [InlineData(2, LayoutDensity.Compact)]
    [InlineData(3, LayoutDensity.Compact)]
    [InlineData(4, LayoutDensity.Compact)]
    [InlineData(2, LayoutDensity.Roomy)]
    [InlineData(3, LayoutDensity.Roomy)]
    [InlineData(4, LayoutDensity.Roomy)]
    public void EnlargedLabelUsesSharpGlyphsAndAutoSizeInBothDensities(int rows, LayoutDensity density)
    {
        using var tui = new Tui(new TextFormsOptions { Density = density }); tui.Terminal.Size = new Size(120, 65);
        using var form = new Form { AutoScaleMode = AutoScaleMode.None, ClientSize = new Size(420, 300) };
        using var font = new Font(form.Font.FontFamily, form.Font.SizeInPoints * rows);
        var label = new Label { Text = "A", Font = font, AutoSize = true, Location = new Point(14, 15), ForeColor = Color.Red, BackColor = Color.White };
        form.Controls.Add(label); tui.Session.Show(form); tui.Pump();
        Rectangle bounds = tui.Session.GetScreenBounds(label)!.Value;
        Assert.Equal(rows, bounds.Height); Assert.InRange(bounds.Width, 3, 5);
        int[] inkRows = Enumerable.Range(bounds.Top, bounds.Height).Where(y => Enumerable.Range(bounds.Left, bounds.Width)
            .Any(x => IsBlock(tui.Session.Screen[x, y].Character))).ToArray();
        Assert.Equal(rows, inkRows.Length);
        foreach (int y in inkRows)
            foreach (int x in Enumerable.Range(bounds.Left, bounds.Width))
                if (IsBlock(tui.Session.Screen[x, y].Character)) Assert.Equal(TerminalColor.Rgb(255, 0, 0), tui.Session.Screen[x, y].Style.Foreground);
        Tui.AssertNoHandles(form);
    }

    [Fact]
    public void TwoRowAHasAnExplicitHandAuthoredPattern()
    {
        var screen = new ScreenBuffer(3, 2);
        BlockFont.Draw(new Canvas(screen), MnemonicText.Parse("A", false), 2, ContentAlignment.TopLeft, default, default);
        Assert.Equal("▄▀▄", screen.GetLine(0)); Assert.Equal("█▀█", screen.GetLine(1));
    }

    [Theory]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    public void UmlauteAndSharpSAreDistinctAndLowercaseUsesSameBlockAlphabet(int rows)
    {
        string Paint(string text)
        {
            var screen = new ScreenBuffer(50, rows); screen.Clear(Cell.Blank);
            BlockFont.Draw(new Canvas(screen), MnemonicText.Parse(text, false), rows, ContentAlignment.TopLeft, default, default);
            return screen.ToString();
        }
        Assert.NotEqual(Paint("A"), Paint("Ä")); Assert.NotEqual(Paint("O"), Paint("Ö")); Assert.NotEqual(Paint("U"), Paint("Ü"));
        Assert.NotEqual(Paint("B"), Paint("ß")); Assert.Equal(Paint("ÄÖÜß"), Paint("äöüẞ"));
        // Unsupported Unicode is represented by one question mark per rune, not per surrogate.
        Assert.Equal(Paint("?"), Paint("😀"));
    }

    [Theory]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    public void AlphabetDigitsAndPunctuationHaveTheirOwnGlyphs(int rows)
    {
        string Paint(string text)
        {
            var screen = new ScreenBuffer(8, rows); screen.Clear(Cell.Blank);
            BlockFont.Draw(new Canvas(screen), MnemonicText.Parse(text, false), rows, ContentAlignment.TopLeft, default, default);
            return screen.ToString();
        }
        string fallback = Paint("?");
        foreach (char character in Enumerable.Range('!', '~' - '!' + 1).Select(value => (char)value).Where(character => character != '?').Concat("ÄÖÜß°€"))
            Assert.NotEqual(fallback, Paint(character.ToString()));
    }

    [Theory]
    [InlineData(ContentAlignment.TopLeft, 0, 0)]
    [InlineData(ContentAlignment.MiddleCenter, 3, 2)]
    [InlineData(ContentAlignment.BottomRight, 6, 4)]
    public void FixedLabelAlignmentPositionsTheWholeGlyph(ContentAlignment alignment, int expectedX, int expectedY)
    {
        using var tui = new Tui(new TextFormsOptions { Density = LayoutDensity.Compact }); using var form = new Form();
        using var font = new Font(form.Font.FontFamily, form.Font.SizeInPoints * 2);
        var label = new Label { Text = "H", Font = font, TextAlign = alignment, Bounds = new Rectangle(14, 15, 63, 90) };
        form.Controls.Add(label); tui.Session.Show(form); tui.Pump();
        Rectangle bounds = tui.Session.GetScreenBounds(label)!.Value;
        Point first = FindInk(tui.Session.Screen, bounds);
        Assert.Equal(new Point(bounds.Left + expectedX, bounds.Top + expectedY), first);
        Tui.AssertNoHandles(form);
    }

    [Fact]
    public void MultilineAutoSizeAndFixedContainerClippingUseBlockDimensions()
    {
        using var tui = new Tui(new TextFormsOptions { Density = LayoutDensity.Compact }); using var form = new Form();
        using var font = new Font(form.Font.FontFamily, form.Font.SizeInPoints * 3);
        var panel = new Panel { Bounds = new Rectangle(14, 15, 70, 60) };
        var label = new Label { Text = "A\r\nB", Font = font, AutoSize = true, Location = new Point(56, 15) };
        panel.Controls.Add(label); form.Controls.Add(panel); tui.Session.Show(form); tui.Pump();
        Rectangle bounds = tui.Session.GetScreenBounds(label)!.Value, parent = tui.Session.GetScreenBounds(panel)!.Value;
        Assert.Equal(7, bounds.Height);
        Assert.False(IsBlock(tui.Session.Screen[parent.Right, bounds.Top].Character));
        Assert.False(IsBlock(tui.Session.Screen[bounds.Left, parent.Bottom].Character));
        Tui.AssertNoHandles(form);
    }

    [Fact]
    public void LargeButtonKeepsMnemonicMouseClicksAndFocusWithoutRecoloringSurface()
    {
        using var tui = new Tui(new TextFormsOptions { Density = LayoutDensity.Compact }); using var form = new Form();
        using var font = new Font(form.Font.FontFamily, form.Font.SizeInPoints * 2);
        var button = new Button { Text = "&Los", Font = font, AutoSize = true, Bounds = new Rectangle(14, 15, 140, 60), BackColor = Color.Cyan };
        form.Controls.Add(button); form.AcceptButton = button; int clicks = 0; button.Click += (_, _) => clicks++;
        tui.Session.Show(form); button.Focus(); tui.Pump();
        Rectangle bounds = tui.Session.GetScreenBounds(button)!.Value;
        Assert.True(bounds.Height >= 4); Assert.Equal('┏', tui.Session.Screen[bounds.Left, bounds.Top].Character);
        Assert.Equal(TerminalColor.Rgb(0, 255, 255), tui.Session.Screen[bounds.Left + 1, bounds.Top + 1].Style.Background);
        Assert.Contains(Enumerable.Range(bounds.Top + 1, bounds.Height - 2).SelectMany(y => Enumerable.Range(bounds.Left + 1, bounds.Width - 2).Select(x => tui.Session.Screen[x, y])),
            cell => IsBlock(cell.Character) && cell.Style.Foreground == tui.Session.Options.Theme.MnemonicText);
        tui.Terminal.Press(ConsoleKey.L, ConsoleModifiers.Alt).Click(bounds.Left + bounds.Width / 2, bounds.Top + bounds.Height / 2); tui.Pump();
        Assert.Equal(2, clicks); Tui.AssertNoHandles(form);
    }

    [Fact]
    public void OptionDisablesBlockFontsAndFontChangesTakeEffectImmediately()
    {
        var options = new TextFormsOptions { Density = LayoutDensity.Compact, UseBlockFonts = false };
        using var tui = new Tui(options); using var form = new Form();
        using var large = new Font(form.Font.FontFamily, form.Font.SizeInPoints * 4);
        var label = new Label { Text = "Hello", AutoSize = true, Font = large };
        form.Controls.Add(label); tui.Session.Show(form); tui.Pump(); Assert.Contains("Hello", tui.Screen);
        options.UseBlockFonts = true; tui.Pump(); Assert.DoesNotContain("Hello", tui.Screen); Assert.Equal(4, tui.Session.GetScreenBounds(label)!.Value.Height);
        label.Font = form.Font; tui.Pump(); Assert.Contains("Hello", tui.Screen);
        Tui.AssertNoHandles(form);
    }

    [Fact]
    public void DemoShowsThreeBlockSizesAndItsLargeButtonWorks()
    {
        using var tui = new Tui(); tui.Terminal.Size = new Size(110, 40); using var form = new RetroForms.ControlsForm(); tui.Session.Show(form);
        tui.Terminal.Press(ConsoleKey.D5, ConsoleModifiers.Control); tui.Pump();
        Assert.Contains("Feste Blockschrift", tui.Screen);
        foreach (string name in new[] { "Font2", "Font3", "Font4" })
        {
            var label = Assert.IsType<Label>(Assert.Single(form.Controls.Find(name, true)));
            Assert.Contains(Enumerable.Range(tui.Session.GetScreenBounds(label)!.Value.Top, tui.Session.GetScreenBounds(label)!.Value.Height),
                y => tui.Session.Screen.GetLine(y).Any(IsBlock));
        }
        tui.Terminal.Press(ConsoleKey.L, ConsoleModifiers.Alt); tui.Pump(); Assert.Contains("Button: 1 Klicks", tui.Screen);
        Tui.AssertNoHandles(form);
    }

    private static bool IsBlock(char character) => character is '▀' or '▄' or '█';
    private static Point FindInk(ScreenBuffer screen, Rectangle bounds)
    {
        for (int y = bounds.Top; y < bounds.Bottom; y++) for (int x = bounds.Left; x < bounds.Right; x++) if (IsBlock(screen[x, y].Character)) return new Point(x, y);
        throw new InvalidOperationException("No block text rendered.");
    }
}
