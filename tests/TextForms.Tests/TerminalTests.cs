using TextForms.Terminal;
using Xunit;

namespace TextForms.Tests;

public sealed class TerminalTests
{
    private static readonly CellStyle s_style = new(TerminalColor.BrightWhite, TerminalColor.Blue);

    [Fact]
    public void ViewportShowsCenteredCutOutWhenTerminalIsSmaller()
    {
        Size virtualSize = Viewport.GetVirtualSize(terminal: new Size(80, 24), minimum: new Size(100, 30));
        Assert.Equal(new Size(100, 30), virtualSize);
        Assert.Equal(new Rectangle(10, 3, 80, 24), Viewport.GetVisibleRegion(virtualSize, new Size(80, 24)));

        // A larger terminal is used completely.
        virtualSize = Viewport.GetVirtualSize(new Size(120, 40), new Size(100, 30));
        Assert.Equal(new Rectangle(0, 0, 120, 40), Viewport.GetVisibleRegion(virtualSize, new Size(120, 40)));
    }

    [Fact]
    public void SessionRendersCenteredCutOutOfVirtualScreen()
    {
        using var tui = new Tui();
        tui.Terminal.Size = new Size(80, 24);
        using var form = new HelloForms.MainForm();
        tui.Session.Show(form);
        tui.Pump();

        Assert.Equal(new Size(100, 30), tui.Session.Screen.Size);

        // Only the typed character changes, so the renderer has to address exactly that cell:
        // its position on the virtual screen minus the origin (10, 3) of the visible region.
        tui.Terminal.Output.Clear();
        tui.Terminal.Type("Z");
        tui.Pump();

        Point typed = tui.Session.Screen.Find("Z") ?? throw new InvalidOperationException();
        Assert.Contains($"\x1b[{typed.Y - 3 + 1};{typed.X - 10 + 1}HZ", StripStyles(tui.Terminal.Output.ToString()));
    }

    private static string StripStyles(string output) =>
        System.Text.RegularExpressions.Regex.Replace(output, @"\x1b\[[0-9;]*m", string.Empty);

    [Fact]
    public void TerminalResizeAdaptsVirtualScreenAndRepaintsEverything()
    {
        using var tui = new Tui();
        using var form = new HelloForms.MainForm();
        tui.Session.Show(form);
        tui.Pump();
        Assert.Equal(new Size(100, 30), tui.Session.Screen.Size);

        tui.Terminal.Output.Clear();
        tui.Terminal.Size = new Size(140, 45);
        tui.Pump();

        Assert.Equal(new Size(140, 45), tui.Session.Screen.Size);
        Assert.Contains("\x1b[2J", tui.Terminal.Output.ToString());
        Assert.Contains(" HelloForms ", tui.Terminal.Output.ToString());

        // The window stays centered on the larger screen.
        Assert.Equal(new Point((140 - 43) / 2, (45 - 18) / 2), tui.Find("╭│≡│"));
    }

    [Fact]
    public void CanvasClipsToItsSlice()
    {
        var buffer = new ScreenBuffer(10, 3);
        Canvas slice = new Canvas(buffer).Slice(new Rectangle(2, 1, 4, 1));

        slice.DrawText(-1, 0, "abcdefgh", s_style);
        slice.DrawText(0, 1, "outside", s_style);

        Assert.Equal("          ", buffer.GetLine(0));
        Assert.Equal("  bcde    ", buffer.GetLine(1));
        Assert.Equal("          ", buffer.GetLine(2));
    }

    [Fact]
    public void RendererOnlySendsChangedCells()
    {
        var terminal = new ScriptedTerminal(20, 4);
        var renderer = new AnsiRenderer(terminal);
        var buffer = new ScreenBuffer(20, 4);
        var canvas = new Canvas(buffer);
        canvas.DrawText(0, 0, "Hello", s_style);

        renderer.Present(buffer, Point.Empty, cursor: null);
        Assert.Contains("Hello", terminal.Output.ToString());

        terminal.Output.Clear();
        renderer.Present(buffer, Point.Empty, cursor: null);
        Assert.Equal(string.Empty, terminal.Output.ToString());

        canvas.Set(1, 0, 'a', s_style);
        renderer.Present(buffer, Point.Empty, cursor: new Point(2, 0));
        string update = terminal.Output.ToString();
        Assert.Contains("\x1b[1;2H", update);        // moves to the changed cell
        Assert.Contains("a", update);
        Assert.DoesNotContain("H\x1b[0;97;44mH", update); // unchanged neighbours are not resent
        Assert.DoesNotContain("llo", update);
        Assert.EndsWith("\x1b[1;3H\x1b[?25h\x1b[?2026l", update); // cursor placed and shown
    }

    [Theory]
    [InlineData(TerminalColorDepth.TrueColor, "38;2;255;0;0")]
    [InlineData(TerminalColorDepth.Ansi256, "38;5;196")]
    [InlineData(TerminalColorDepth.Ansi16, ";31;")]
    public void RendererDowngradesRgbColors(TerminalColorDepth depth, string expected)
    {
        var terminal = new ScriptedTerminal(4, 1);
        var renderer = new AnsiRenderer(terminal) { ColorDepth = depth };
        var buffer = new ScreenBuffer(4, 1);
        new Canvas(buffer).Set(0, 0, 'x', new CellStyle(TerminalColor.Rgb(255, 0, 0), TerminalColor.Black));

        renderer.Present(buffer, Point.Empty, cursor: null);

        Assert.Contains(expected, terminal.Output.ToString());
    }

    [Fact]
    public void ExplicitColorsAndFontStylesReachTheTerminal()
    {
        using var tui = new Tui();
        using var form = new Form();
        var label = new Label
        {
            Text = "Warnung",
            AutoSize = true,
            ForeColor = Color.FromArgb(200, 10, 20),
        };
        label.Font = new Font(label.Font, FontStyle.Bold | FontStyle.Underline);
        form.Controls.Add(label);
        tui.Session.Show(form);
        tui.Pump();

        Point position = tui.Session.Screen.Find("Warnung") ?? throw new InvalidOperationException();
        CellStyle style = tui.Session.Screen[position.X, position.Y].Style;
        Assert.Equal(TerminalColor.Rgb(200, 10, 20), style.Foreground);
        Assert.Equal(new Theme().ControlBackground, style.Background);
        Assert.Equal(TextAttributes.Bold | TextAttributes.Underline, style.Attributes);
    }

    [Theory]
    [InlineData(new[] { "--tui" }, null, true, TextFormsMode.Terminal)]
    [InlineData(new[] { "--gui" }, "tui", true, TextFormsMode.Native)]
    [InlineData(new string[0], "tui", true, TextFormsMode.Terminal)]
    [InlineData(new string[0], null, true, TextFormsMode.Native)]
    [InlineData(new string[0], null, false, TextFormsMode.Terminal)]
    public void ModeIsResolvedFromArgumentsAndEnvironment(string[] arguments, string? variable, bool interactive, TextFormsMode expected)
    {
        TextFormsMode mode = TextFormsApplication.ResolveMode(
            TextFormsMode.Auto,
            arguments,
            name => name == TextFormsApplication.ModeEnvironmentVariable ? variable : null,
            interactive);

        Assert.Equal(expected, mode);
    }

    [Fact]
    public void SshSessionSelectsTerminalMode()
    {
        TextFormsMode mode = TextFormsApplication.ResolveMode(
            TextFormsMode.Auto,
            [],
            name => name == "SSH_CONNECTION" ? "10.0.0.5 50000 10.0.0.1 22" : null,
            userInteractive: true);

        Assert.Equal(TextFormsMode.Terminal, mode);
        Assert.Equal(TextFormsMode.Native, TextFormsApplication.ResolveMode(TextFormsMode.Native, ["--tui"], _ => null, true));
    }
}
