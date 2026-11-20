using TextForms.Terminal;
using Xunit;

namespace TextForms.Tests;

public sealed class TerminalCapabilitiesTests
{
    [Theory]
    [InlineData("xterm-256color", null, TerminalColorDepth.Ansi256)]
    [InlineData("xterm", "truecolor", TerminalColorDepth.TrueColor)]
    [InlineData("xterm", null, TerminalColorDepth.Ansi8)]
    [InlineData("vt100", null, TerminalColorDepth.Monochrome)]
    [InlineData("dumb", "truecolor", TerminalColorDepth.Monochrome)]
    [InlineData("tmux-256color", "truecolor", TerminalColorDepth.Ansi256)]
    [InlineData("screen", "24bit", TerminalColorDepth.Ansi8)]
    public void EnvironmentHintsSelectAConservativePalette(string term, string? colorTerm, TerminalColorDepth expected)
    {
        var capabilities = TerminalCapabilities.Detect(name => name switch
        {
            "TERM" => term,
            "COLORTERM" => colorTerm,
            _ => null,
        }, isWindows: false);
        Assert.Equal(expected, capabilities.ColorDepth);
        Assert.Null(capabilities.Bell);
        Assert.Null(capabilities.Mouse);
    }

    [Theory]
    [InlineData("SSH_CONNECTION")]
    [InlineData("SSH_CLIENT")]
    [InlineData("SSH_TTY")]
    public void RemoteClientDoesNotInheritLocalWindowsTerminalFeatures(string remoteVariable)
    {
        var capabilities = TerminalCapabilities.Detect(name =>
            name == remoteVariable || name == "WT_SESSION" ? "present" : null, isWindows: true);
        Assert.True(capabilities.IsRemote);
        Assert.Null(capabilities.ColorDepth);
        Assert.Null(capabilities.VirtualTerminal);
        Assert.Null(capabilities.Bell);
    }

    [Theory]
    [InlineData(TerminalColorDepth.Ansi256, "38;5;196")]
    [InlineData(TerminalColorDepth.Ansi16, ";31;")]
    [InlineData(TerminalColorDepth.Ansi8, ";31;")]
    public void AutoRendererUsesClientProfile(TerminalColorDepth depth, string expected)
    {
        var terminal = new ScriptedTerminal(1, 1) { Capabilities = new() { ColorDepth = depth } };
        var screen = new ScreenBuffer(1, 1);
        new Canvas(screen).Set(0, 0, 'x', new CellStyle(TerminalColor.Rgb(255, 0, 0), TerminalColor.Black));
        new AnsiRenderer(terminal).Present(screen, Point.Empty, null);
        Assert.Contains(expected, terminal.Output.ToString());
    }

    [Fact]
    public void MonochromeOmitsPaletteAndRgbSequences()
    {
        var terminal = new ScriptedTerminal(1, 1)
        {
            Capabilities = new() { ColorDepth = TerminalColorDepth.Monochrome },
        };
        var screen = new ScreenBuffer(1, 1);
        new Canvas(screen).Set(0, 0, 'x', new CellStyle(TerminalColor.BrightRed, TerminalColor.Rgb(10, 20, 30)));
        new AnsiRenderer(terminal).Present(screen, Point.Empty, null);
        Assert.DoesNotContain(";91", terminal.Output.ToString());
        Assert.DoesNotContain(";48", terminal.Output.ToString());
    }

    [Fact]
    public void ExplicitPaletteOverridesUnknownClientAndUnknownDefaultsTo16()
    {
        var terminal = new ScriptedTerminal { Capabilities = new() };
        var renderer = new AnsiRenderer(terminal);
        Assert.Equal(TerminalColorDepth.Ansi16, renderer.EffectiveColorDepth);
        renderer.ColorDepth = TerminalColorDepth.TrueColor;
        Assert.Equal(TerminalColorDepth.TrueColor, renderer.EffectiveColorDepth);
    }

    [Theory]
    [InlineData(true, true)]
    [InlineData(null, true)]
    [InlineData(false, false)]
    public void BellIsSentToClientUnlessKnownUnsupported(bool? supported, bool sent)
    {
        var terminal = new ScriptedTerminal { Capabilities = new() { Bell = supported } };
        Assert.Equal(sent, ((ITerminal)terminal).RequestBell());
        Assert.Equal(sent ? "\a" : "", terminal.Output.ToString());
    }
}
