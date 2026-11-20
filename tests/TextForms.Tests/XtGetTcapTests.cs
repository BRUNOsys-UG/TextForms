using TextForms.Terminal;
using Xunit;

namespace TextForms.Tests;

public sealed class XtGetTcapTests
{
    private static void Feed(XtGetTcap parser, string text)
    {
        foreach (char c in text) parser.Push(new KeyInputEvent(0, c));
    }

    [Theory]
    [InlineData("30", TerminalColorDepth.Monochrome)]
    [InlineData("38", TerminalColorDepth.Ansi8)]
    [InlineData("3136", TerminalColorDepth.Ansi16)]
    [InlineData("323536", TerminalColorDepth.Ansi256)]
    [InlineData("3136373737323136", TerminalColorDepth.TrueColor)]
    public void DecodesColorCountFromClient(string value, TerminalColorDepth expected)
    {
        var parser = new XtGetTcap(new());
        Feed(parser, $"\x1bP1+r436f={value}\x1b\\");
        Assert.Equal(expected, parser.Capabilities.ColorDepth);
        Assert.True(parser.Capabilities.VirtualTerminal);
        Assert.Empty(parser.Input);
    }

    [Theory]
    [InlineData("\x1bP1+r524742\x1b\\")]
    [InlineData("\x1bP1+r524742=38\x1b\\")]
    [InlineData("\x1bP1+r524742=382f382f38\x1b\\")]
    [InlineData("\u00901+r524742=38\u009c")]
    public void RgbResponseTakesPrecedenceOverPaletteRegardlessOfReplyOrder(string rgb)
    {
        var parser = new XtGetTcap(new());
        Feed(parser, "\x1bP1+r436f=323536\x1b\\" + rgb + "\x1bP1+r436f=3136\x1b\\");
        Assert.Equal(TerminalColorDepth.TrueColor, parser.Capabilities.ColorDepth);
        Assert.Empty(parser.Input);
    }

    [Theory]
    [InlineData("\x1bP0+r\x1b\\")]
    [InlineData("\x1bP0+r524742\x1b\\")]
    [InlineData("\x1bP1+r436f=zz\x1b\\")]
    [InlineData("\x1bP1+r436f=3\x1b\\")]
    [InlineData("\x1bP1+r436f=2d31\x1b\\")]
    [InlineData("\x1bP1+r436f=393939393939393939393939\x1b\\")]
    public void UnsupportedAndInvalidRepliesPreserveFallback(string response)
    {
        var initial = new TerminalCapabilities { ColorDepth = TerminalColorDepth.Ansi256 };
        var parser = new XtGetTcap(initial);
        Feed(parser, response);
        Assert.Equal(initial, parser.Capabilities);
        Assert.Empty(parser.Input);
    }

    [Fact]
    public void CombinedRepliesDecodeBellWithoutPromisingAudibility()
    {
        var parser = new XtGetTcap(new());
        Feed(parser, "\x1bP1+r436f=323536;62656c=07\x1b\\");
        Assert.Equal(TerminalColorDepth.Ansi256, parser.Capabilities.ColorDepth);
        Assert.True(parser.Capabilities.Bell);
        Assert.Empty(parser.Input);
    }

    [Fact]
    public void FragmentedAndLateRepliesDoNotConsumeUserEvents()
    {
        var parser = new XtGetTcap(new());
        var key = new KeyInputEvent(ConsoleKey.A, 'a', ConsoleModifiers.Shift);
        var mouse = new MouseInputEvent(new Point(2, 3), MouseAction.Down, MouseButton.Left);
        parser.Push(key);
        Feed(parser, "\x1bP1+r436f=");
        parser.Push(mouse);
        Feed(parser, "323536\x1b");
        Assert.Null(parser.Capabilities.ColorDepth);
        Feed(parser, "\\z");
        Assert.Equal(TerminalColorDepth.Ansi256, parser.Capabilities.ColorDepth);
        Assert.Equal(new InputEvent[] { key, mouse, new KeyInputEvent(0, 'z') }, parser.Input.ToArray());
    }

    [Fact]
    public void EscapeAndUnrelatedSequencesAreReplayedExactly()
    {
        var time = new FakeTime();
        var parser = new XtGetTcap(new(), time);
        Feed(parser, "\x1b[A\x1bPhello\x1b\\\x1b");
        time.Milliseconds = 50;
        parser.Expire();
        Assert.Equal("\x1b[A\x1bPhello\x1b\\\x1b", string.Concat(parser.Input.Cast<KeyInputEvent>().Select(k => k.KeyChar)));
    }

    [Fact]
    public void PartialResponseSurvivesReadTimeoutButExpiresAfterOneSecond()
    {
        var time = new FakeTime();
        var parser = new XtGetTcap(new(), time);
        Feed(parser, "\x1bP1+r436f=");
        time.Milliseconds = 200;
        parser.Expire();
        Feed(parser, "323536\x1b\\");
        Assert.Equal(TerminalColorDepth.Ansi256, parser.Capabilities.ColorDepth);
        Feed(parser, "\x1bP1+r436f=");
        time.Milliseconds = 1200;
        parser.Expire();
        Feed(parser, "user");
        Assert.Equal("user", string.Concat(parser.Input.Cast<KeyInputEvent>().Select(k => k.KeyChar)));
    }

    [Fact]
    public void LateColorDepthChangeRepaintsUnchangedCells()
    {
        var terminal = new ScriptedTerminal(1, 1) { Capabilities = new() { ColorDepth = TerminalColorDepth.Ansi16 } };
        var renderer = new AnsiRenderer(terminal);
        var screen = new ScreenBuffer(1, 1);
        new Canvas(screen).Set(0, 0, 'x', new CellStyle(TerminalColor.Rgb(10, 20, 30), TerminalColor.Black));
        renderer.Present(screen, Point.Empty, null);
        terminal.Output.Clear();
        terminal.Capabilities = terminal.Capabilities with { ColorDepth = TerminalColorDepth.TrueColor };
        renderer.Present(screen, Point.Empty, null);
        Assert.Contains("38;2;10;20;30", terminal.Output.ToString());
    }

    private sealed class FakeTime : TimeProvider
    {
        public long Milliseconds { get; set; }
        public override long TimestampFrequency => 1000;
        public override long GetTimestamp() => Milliseconds;
    }
}
