using TextForms.Terminal;
using Xunit;

namespace TextForms.Tests;

public sealed class ControlMnemonicTests
{
    [Theory]
    [InlineData("label", true)]
    [InlineData("button", true)]
    [InlineData("check", true)]
    [InlineData("radio", true)]
    [InlineData("group", true)]
    [InlineData("label", false)]
    [InlineData("button", false)]
    [InlineData("check", false)]
    [InlineData("radio", false)]
    [InlineData("group", false)]
    public void CaptionMnemonicsRemainVisibleWithLimitedColorPalettes(string kind, bool enabled)
    {
        using var tui = new Tui();
        using var form = new Form { AutoScaleMode = AutoScaleMode.None, ClientSize = new Size(350, 180) };
        Control caption = kind switch
        {
            "label" => new Label(),
            "button" => new Button(),
            "check" => new CheckBox(),
            "radio" => new RadioButton(),
            _ => new GroupBox(),
        };
        caption.Text = "Vi&sible";
        caption.Bounds = new Rectangle(14, 15, 210, 60);
        caption.Enabled = enabled;
        var input = new TextBox { Bounds = new Rectangle(14, 110, 210, 25) };
        form.Controls.Add(caption);
        form.Controls.Add(input);
        form.ActiveControl = input;
        tui.Session.Show(form);
        tui.Pump();
        Point text = tui.Find("Visible");
        Cell mnemonic = tui.Session.Screen[text.X + 2, text.Y];
        Assert.Equal('s', mnemonic.Character);
        Assert.Equal(enabled ? tui.Session.Options.Theme.MnemonicText : tui.Session.Options.Theme.DisabledText, mnemonic.Style.Foreground);
        Assert.NotEqual(AnsiRenderer.ToAnsi16(mnemonic.Style.Background.R, mnemonic.Style.Background.G, mnemonic.Style.Background.B),
            AnsiRenderer.ToAnsi16(mnemonic.Style.Foreground.R, mnemonic.Style.Foreground.G, mnemonic.Style.Foreground.B));
        Assert.NotEqual(AnsiRenderer.ToAnsi256(mnemonic.Style.Background.R, mnemonic.Style.Background.G, mnemonic.Style.Background.B),
            AnsiRenderer.ToAnsi256(mnemonic.Style.Foreground.R, mnemonic.Style.Foreground.G, mnemonic.Style.Foreground.B));
        Tui.AssertNoHandles(form);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void FocusedCheckableCaptionKeepsReadableMnemonicAndRespondsToAccessKey(bool radio)
    {
        using var tui = new Tui();
        using var form = new Form();
        ButtonBase button = radio ? new RadioButton() : new CheckBox();
        button.Text = "&Upper-case";
        button.AutoSize = true;
        form.Controls.Add(button);
        tui.Session.Show(form);
        button.Focus();
        tui.Pump();
        Point text = tui.Find("Upper-case");
        Cell mnemonic = tui.Session.Screen[text.X, text.Y];
        Assert.NotEqual(mnemonic.Style.Background, mnemonic.Style.Foreground);
        tui.Terminal.Press(ConsoleKey.U, ConsoleModifiers.Alt);
        tui.Pump();
        Assert.True(button is RadioButton rb ? rb.Checked : ((CheckBox)button).Checked);
        Tui.AssertNoHandles(form);
    }
}
