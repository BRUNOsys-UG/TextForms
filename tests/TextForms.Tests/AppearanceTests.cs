using HelloForms;
using TextForms.Terminal;
using Xunit;

namespace TextForms.Tests;

/// <summary>
/// The look follows forms of Visual Basic for MS-DOS: control-menu box, caption bar and window
/// buttons in the title row, a shadow, and controls with a light and a dark edge.
/// </summary>
public sealed class AppearanceTests
{
    [Fact]
    public void SmallFormIsRoomyWithBorderedControls()
    {
        using var tui = new Tui();
        using var form = new MainForm();
        tui.Session.Show(form);
        tui.Terminal.Type("abc");
        tui.Pump();

        // 284 x 121 px client area. Roomy: 7 x 7.5 px per cell, so 41 x 16 cells plus the frame.
        Assert.Equal(
            [
                "╭│≡│          HelloForms           │▁│□│×│╮",
                "│                                         │",
                "│                                         │",
                "│                                         │",
                "│  label1                                 │",
                "│                                         │",
                "│                                         │",
                "│  ┌───────────────────────────────────┐  │",
                "│  │abc                                │  │",
                "│  └───────────────────────────────────┘  │",
                "│                                         │",
                "│                                         │",
                "│  ╭──────────────╮                       │",
                "│  │  Übernehmen  │                       │",
                "│  ╰──────────────╯                       │",
                "│                                         │",
                "│                                         │",
                "╰─────────────────────────────────────────╯",
            ],
            tui.CutOut("╭│≡│", 43, 18));
    }

    [Fact]
    public void CompactDensityWithClassicGlyphsUsesOneRowPerControl()
    {
        var options = new TextFormsOptions { Density = LayoutDensity.Compact };
        options.Theme.Glyphs = GlyphSet.Classic;
        using var tui = new Tui(options);
        using var form = new MainForm();
        tui.Session.Show(form);
        tui.Terminal.Type("abc");
        tui.Pump();

        // 15 px per row: 8 rows. Only characters of code page 437, no close button.
        Assert.Equal(
            [
                "┌│■│           HelloForms            │▼│▲│┐",
                "│                                         │",
                "│  label1                                 │",
                "│                                         │",
                "│  [abc                                ]  │",
                "│                                         │",
                "│                                         │",
                "│  [  Übernehmen  ]                       │",
                "│                                         │",
                "└─────────────────────────────────────────┘",
            ],
            tui.CutOut("┌│■│", 43, 10));
    }

    [Fact]
    public void LargeFormFallsBackToCompactDensity()
    {
        using var tui = new Tui();
        using var form = new Form { ClientSize = new Size(600, 400) };
        form.Controls.Add(new Button { Text = "OK", Location = new Point(12, 12), Size = new Size(75, 23) });
        tui.Session.Show(form);
        tui.Pump();

        // Roomy it would need 53 rows; the screen has 30.
        Assert.Contains("[   OK   ]", tui.Screen);
    }

    [Fact]
    public void TitleBarShadowAndBordersUseTheVbDosColors()
    {
        using var tui = new Tui();
        using var form = new MainForm();
        tui.Session.Show(form);
        tui.Pump();
        ScreenBuffer screen = tui.Session.Screen;
        Point window = tui.Find("╭│≡│");

        // Bright caption on a black bar; the frame and the title buttons in window colors.
        Point caption = tui.Find("HelloForms");
        Assert.Equal(new CellStyle(TerminalColor.Vga(15), TerminalColor.Vga(0)), screen[caption.X, caption.Y].Style);
        Assert.Equal(new CellStyle(TerminalColor.Vga(0), TerminalColor.Vga(7)), screen[window.X + 2, window.Y].Style);

        // The shadow keeps the desktop pattern and darkens it: two columns right, one row below.
        var shadow = new CellStyle(TerminalColor.Vga(8), TerminalColor.Vga(0));
        Assert.Equal(new Cell('░', shadow), screen[window.X + 43, window.Y + 1]);
        Assert.Equal(new Cell('░', shadow), screen[window.X + 44, window.Y + 17]);
        Assert.Equal(new Cell('░', shadow), screen[window.X + 2, window.Y + 18]);
        Assert.NotEqual(shadow, screen[window.X + 43, window.Y].Style);
        Assert.NotEqual(shadow, screen[window.X + 1, window.Y + 18].Style);

        // Text box: sunken, dark at the top left, light at the bottom right, same gray as the form.
        Point field = tui.Find("┌──");
        Assert.Equal(new CellStyle(TerminalColor.Vga(0), TerminalColor.Vga(7)), screen[field.X, field.Y].Style);
        Assert.Equal(new CellStyle(TerminalColor.Vga(15), TerminalColor.Vga(7)), screen[field.X + 36, field.Y + 2].Style);

        // Button: raised, the other way round.
        Point button = tui.Find("╭───");
        Assert.Equal(TerminalColor.Vga(15), screen[button.X, button.Y].Style.Foreground);
        Assert.Equal(TerminalColor.Vga(0), screen[button.X + 15, button.Y + 2].Style.Foreground);
    }

    [Fact]
    public void FocusedButtonUnderlinesCaptionWithoutRecoloringAndDefaultButtonHasStrongerBorder()
    {
        using var tui = new Tui();
        using var form = new MainForm();
        tui.Session.Show(form);
        tui.Terminal.Press(ConsoleKey.Tab);
        tui.Pump();

        // The focused button is also the one Enter activates.
        Assert.Contains("┏━━━━━━━━━━━━━━┓", tui.Screen);
        Point caption = tui.Find("Übernehmen");
        CellStyle style = tui.Session.Screen[caption.X + 1, caption.Y].Style;
        Assert.Equal(new CellStyle(TerminalColor.Vga(0), TerminalColor.Vga(7), TextAttributes.Underline), style);
    }

    [Theory]
    [InlineData(LayoutDensity.Compact)]
    [InlineData(LayoutDensity.Roomy)]
    public void ButtonFocusPreservesNormalAndStateColorsInBothDensities(LayoutDensity density)
    {
        using var tui = new Tui(new TextFormsOptions { Density = density });
        using var form = new Form { AutoScaleMode = AutoScaleMode.None, ClientSize = new Size(280, 120) };
        Button normal = RetroForms.SampleButtons.Create("Normal", new Point(14, 15), 112);
        Button state = RetroForms.SampleButtons.CreateCell(new Point(140, 15), new Size(112, 28));
        state.Text = "Zustand";
        state.BackColor = Color.DarkRed;
        state.ForeColor = Color.White;
        form.Controls.AddRange([normal, state]);
        tui.Session.Show(form);
        normal.Focus();
        tui.Pump();
        Point normalCaption = tui.Find("Normal");
        Point stateCaption = tui.Find("Zustand");
        CellStyle normalBefore = tui.Session.Screen[normalCaption.X, normalCaption.Y].Style;
        Assert.Equal(TerminalColor.Vga(7), normalBefore.Background);
        Assert.True(normalBefore.Attributes.HasFlag(TextAttributes.Underline));
        state.Focus();
        tui.Pump();
        CellStyle normalAfter = tui.Session.Screen[normalCaption.X, normalCaption.Y].Style;
        CellStyle stateAfter = tui.Session.Screen[stateCaption.X, stateCaption.Y].Style;
        Assert.Equal(normalBefore.Background, normalAfter.Background);
        Assert.False(normalAfter.Attributes.HasFlag(TextAttributes.Underline));
        Assert.Equal(TerminalColor.Rgb(139, 0, 0), stateAfter.Background);
        Assert.Equal(TerminalColor.Rgb(255, 255, 255), stateAfter.Foreground);
        Assert.True(stateAfter.Attributes.HasFlag(TextAttributes.Underline));
    }

    [Fact]
    public void DialogsAndGroupBoxesAreFramed()
    {
        var options = new TextFormsOptions();
        options.Theme.Glyphs = GlyphSet.Classic;
        using var tui = new Tui(options);
        using var form = new Form
        {
            Text = "Optionen",
            FormBorderStyle = FormBorderStyle.FixedDialog,
            MinimizeBox = false,
            MaximizeBox = false,
            ClientSize = new Size(210, 90),
        };
        var group = new GroupBox { Text = "Modus", Location = new Point(7, 8), Size = new Size(196, 75) };
        group.Controls.Add(new RadioButton { Text = "Schnell", Location = new Point(14, 22), AutoSize = true, Checked = true });
        group.Controls.Add(new RadioButton { Text = "Genau", Location = new Point(14, 45), AutoSize = true });
        form.Controls.Add(group);
        tui.Session.Show(form);
        tui.Pump();

        Assert.Equal(
            [
                "╔│■│         Optionen          ╗",
                "║                              ║",
                "║ ┌─ Modus ──────────────────┐ ║",
                "║ │                          │ ║",
                "║ │                          │ ║",
                "║ │                          │ ║",
                "║ │ (•) Schnell              │ ║",
                "║ │                          │ ║",
                "║ │                          │ ║",
                "║ │ ( ) Genau                │ ║",
                "║ │                          │ ║",
                "║ └──────────────────────────┘ ║",
                "║                              ║",
                "╚══════════════════════════════╝",
            ],
            tui.CutOut("╔│■│", 32, 14));
    }
}
