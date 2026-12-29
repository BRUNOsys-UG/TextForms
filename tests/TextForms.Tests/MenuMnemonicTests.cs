using TextForms.Presenters;
using TextForms.Terminal;
using Xunit;

namespace TextForms.Tests;

public sealed class MenuMnemonicTests
{
    [Theory]
    [InlineData(false, true)]
    [InlineData(true, true)]
    [InlineData(false, false)]
    public void PopupUsesMenuAccentAndKeepsSelectedAndDisabledCaptionsReadable(bool selected, bool enabled)
    {
        var theme = new Theme();
        // A general caption color may be unreadable on the popup background.
        theme.MnemonicText = theme.ControlBackground;
        var screen = new ScreenBuffer(70, 15);
        var popup = new PopupList(
            [new PopupItem("Help Contents", "F1"), new PopupItem("&Donate...", Enabled: enabled), new PopupItem("Check for &Updates")],
            new Rectangle(2, 2, 10, 1), selected: selected ? 1 : 0, useMnemonics: true);
        popup.Paint(new Canvas(screen), theme);
        Point donate = screen.Find("Donate...")!.Value;
        Cell mnemonic = screen[donate.X, donate.Y];
        Assert.Equal('D', mnemonic.Character);
        Assert.Equal(!enabled ? theme.DisabledText : selected ? theme.ControlBackground : theme.MenuMnemonicText,
            mnemonic.Style.Foreground);
        Assert.NotEqual(mnemonic.Style.Background, mnemonic.Style.Foreground);
        Point updates = screen.Find("Updates")!.Value;
        Assert.Equal(theme.MenuMnemonicText, screen[updates.X, updates.Y].Style.Foreground);
        if (enabled && !selected)
        {
            var terminal = new ScriptedTerminal(70, 15);
            new AnsiRenderer(terminal) { ColorDepth = TerminalColorDepth.Ansi16 }.Present(screen, Point.Empty, null);
            Assert.Contains(";31;", terminal.Output.ToString());
        }
    }

    [Fact]
    public void DropdownShowsMnemonicAndStillDispatchesItsLetter()
    {
        using var tui = new Tui();
        using var form = new Form();
        var menu = new MenuStrip();
        var help = new ToolStripMenuItem("&Help");
        help.DropDownItems.Add("Help Contents");
        int donations = 0;
        help.DropDownItems.Add("&Donate...", null, (_, _) => donations++);
        help.DropDownItems.Add("&About This App");
        menu.Items.Add(help);
        form.Controls.Add(menu);
        form.MainMenuStrip = menu;
        tui.Session.Show(form);
        tui.Terminal.Press(ConsoleKey.H, ConsoleModifiers.Alt);
        tui.Pump();
        Point donate = tui.Find("Donate...");
        Point about = tui.Find("About This App");
        Assert.Equal(tui.Session.Options.Theme.MenuMnemonicText, tui.Session.Screen[donate.X, donate.Y].Style.Foreground);
        Assert.Equal(tui.Session.Options.Theme.MenuMnemonicText, tui.Session.Screen[about.X, about.Y].Style.Foreground);
        tui.Terminal.Type("d");
        tui.Pump();
        Assert.Equal(1, donations);
        Tui.AssertNoHandles(form);
    }
}
