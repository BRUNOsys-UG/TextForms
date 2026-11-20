using Xunit;

namespace TextForms.Tests;

public sealed class InputAndFocusTests
{
    [Fact]
    public void TypingRaisesKeyEventsInWinFormsOrder()
    {
        using var tui = new Tui();
        using var form = new Form();
        var textBox = new TextBox();
        form.Controls.Add(textBox);
        var log = new List<string>();
        textBox.KeyDown += (_, e) => log.Add($"KeyDown {e.KeyData}");
        textBox.KeyPress += (_, e) => log.Add($"KeyPress {e.KeyChar}");
        textBox.TextChanged += (_, _) => log.Add($"TextChanged {textBox.Text}");
        textBox.KeyUp += (_, e) => log.Add($"KeyUp {e.KeyData}");
        tui.Session.Show(form);

        tui.Terminal.Type("aB");
        tui.Pump();

        Assert.Equal(
            [
                "KeyDown A", "KeyPress a", "TextChanged a", "KeyUp A",
                "KeyDown B, Shift", "KeyPress B", "TextChanged aB", "KeyUp B, Shift",
            ],
            log);
        Assert.True(textBox.Modified);
    }

    [Fact]
    public void KeyPressHandlerCanRejectAndReplaceCharacters()
    {
        using var tui = new Tui();
        using var form = new Form { KeyPreview = true };
        var textBox = new TextBox();
        form.Controls.Add(textBox);
        form.KeyPress += (_, e) => e.Handled = e.KeyChar == 'x';
        textBox.KeyPress += (_, e) => e.KeyChar = char.ToUpperInvariant(e.KeyChar);
        tui.Session.Show(form);

        tui.Terminal.Type("axb");
        tui.Pump();

        Assert.Equal("AB", textBox.Text);
    }

    [Fact]
    public void TextBoxEditingKeysWork()
    {
        using var tui = new Tui();
        using var form = new Form();
        var textBox = new TextBox { MaxLength = 6 };
        form.Controls.Add(textBox);
        tui.Session.Show(form);

        tui.Terminal.Type("abcdefgh")                       // limited to "abcdef"
            .Press(ConsoleKey.Home).Press(ConsoleKey.Delete)    // "bcdef"
            .Press(ConsoleKey.End).Press(ConsoleKey.Backspace)  // "bcde"
            .Press(ConsoleKey.LeftArrow).Type("X")              // "bcdXe"
            .Press(ConsoleKey.LeftArrow, ConsoleModifiers.Shift)
            .Press(ConsoleKey.LeftArrow, ConsoleModifiers.Shift)
            .Type("Y");                                         // "bcYe"
        tui.Pump();

        Assert.Equal("bcYe", textBox.Text);
        Assert.Equal(3, textBox.SelectionStart);
        Assert.Equal(0, textBox.SelectionLength);
    }

    [Fact]
    public void TabMovesFocusAndRaisesFocusEvents()
    {
        using var tui = new Tui();
        using var form = new Form();
        var first = new TextBox { Name = "first", TabIndex = 0 };
        var second = new TextBox { Name = "second", TabIndex = 1, Top = 30 };
        form.Controls.AddRange([first, second]);
        var log = new List<string>();
        foreach (TextBox box in new[] { first, second })
        {
            box.Enter += (s, _) => log.Add($"{((Control)s!).Name}.Enter");
            box.GotFocus += (s, _) => log.Add($"{((Control)s!).Name}.GotFocus");
            box.Leave += (s, _) => log.Add($"{((Control)s!).Name}.Leave");
            box.Validating += (s, _) => log.Add($"{((Control)s!).Name}.Validating");
            box.Validated += (s, _) => log.Add($"{((Control)s!).Name}.Validated");
            box.LostFocus += (s, _) => log.Add($"{((Control)s!).Name}.LostFocus");
        }

        tui.Session.Show(form);
        Assert.Same(first, form.ActiveControl);
        Assert.True(first.Focused);
        Assert.True(form.ContainsFocus);
        Assert.Same(form, Form.ActiveForm);
        log.Clear();

        tui.Terminal.Press(ConsoleKey.Tab);
        tui.Pump();

        Assert.Equal(
            ["first.Leave", "first.Validating", "first.Validated", "second.Enter", "first.LostFocus", "second.GotFocus"],
            log);
        Assert.Same(second, tui.Session.FocusedControl);
        Assert.True(second.Focused);
        Assert.False(first.Focused);

        tui.Terminal.Press(ConsoleKey.Tab, ConsoleModifiers.Shift);
        tui.Pump();
        Assert.Same(first, form.ActiveControl);

        // Focus() from application code works without a window.
        Assert.True(second.Focus());
        Assert.Same(second, tui.Session.FocusedControl);
    }

    [Fact]
    public void ValidatingCanKeepTheFocus()
    {
        using var tui = new Tui();
        using var form = new Form();
        var first = new TextBox { TabIndex = 0 };
        var second = new TextBox { TabIndex = 1, Top = 30 };
        form.Controls.AddRange([first, second]);
        first.Validating += (_, e) => e.Cancel = first.Text.Length == 0;
        tui.Session.Show(form);

        tui.Terminal.Press(ConsoleKey.Tab);
        tui.Pump();
        Assert.Same(first, tui.Session.FocusedControl);

        tui.Terminal.Type("ok").Press(ConsoleKey.Tab);
        tui.Pump();
        Assert.Same(second, tui.Session.FocusedControl);
    }

    [Fact]
    public void EnterAndEscapeActivateAcceptAndCancelButton()
    {
        using var tui = new Tui();
        using var form = new Form();
        var textBox = new TextBox { TabIndex = 0 };
        var ok = new Button { Text = "OK", TabIndex = 1, Top = 30 };
        var cancel = new Button { Text = "Abbrechen", TabIndex = 2, Top = 60 };
        form.Controls.AddRange([textBox, ok, cancel]);
        form.AcceptButton = ok;
        form.CancelButton = cancel;
        var log = new List<string>();
        ok.Click += (_, _) => log.Add("ok");
        cancel.Click += (_, _) => log.Add("cancel");
        tui.Session.Show(form);

        tui.Terminal.Press(ConsoleKey.Enter).Press(ConsoleKey.Escape);
        tui.Pump();

        Assert.Equal(["ok", "cancel"], log);
        Assert.Same(textBox, tui.Session.FocusedControl);
    }

    [Fact]
    public void MnemonicsWorkWithAltAndOnNonTextControls()
    {
        using var tui = new Tui();
        using var form = new Form();
        var textBox = new TextBox { TabIndex = 0 };
        var save = new Button { Text = "&Speichern", TabIndex = 1, Top = 30 };
        var other = new Button { Text = "&Weiter", TabIndex = 2, Top = 60 };
        form.Controls.AddRange([textBox, save, other]);
        int saved = 0;
        save.Click += (_, _) => saved++;
        tui.Session.Show(form);

        // In the text box a plain "s" is text, Alt+S is the mnemonic.
        tui.Terminal.Type("s").Press(ConsoleKey.S, ConsoleModifiers.Alt);
        tui.Pump();
        Assert.Equal("s", textBox.Text);
        Assert.Equal(1, saved);

        // On a button the plain letter is enough, as in a native dialog.
        other.Focus();
        tui.Terminal.Type("s");
        tui.Pump();
        Assert.Equal(2, saved);
    }

    [Fact]
    public void SpaceTogglesCheckBoxAndSelectsRadioButton()
    {
        using var tui = new Tui();
        using var form = new Form();
        var checkBox = new CheckBox { Text = "Aktiv", TabIndex = 0 };
        var radioA = new RadioButton { Text = "A", TabIndex = 1, Top = 30, Checked = true };
        var radioB = new RadioButton { Text = "B", TabIndex = 2, Top = 60 };
        form.Controls.AddRange([checkBox, radioA, radioB]);
        int changes = 0;
        checkBox.CheckedChanged += (_, _) => changes++;
        tui.Session.Show(form);

        tui.Terminal.Press(ConsoleKey.Spacebar);
        tui.Pump();
        Assert.True(checkBox.Checked);
        Assert.Equal(1, changes);
        Assert.Contains("[√] Aktiv", tui.Screen);
        Assert.Contains("(●) A", tui.Screen);

        radioB.Focus();
        tui.Terminal.Press(ConsoleKey.Spacebar);
        tui.Pump();
        Assert.True(radioB.Checked);
        Assert.False(radioA.Checked);
        Assert.Contains("( ) A", tui.Screen);
        Assert.Contains("(●) B", tui.Screen);
    }

    [Fact]
    public void ModifierKeysReflectTheTerminalKeyPress()
    {
        using var tui = new Tui();
        using var form = new Form();
        var textBox = new TextBox();
        form.Controls.Add(textBox);
        Keys seen = Keys.None;
        textBox.KeyDown += (_, _) => seen = Control.ModifierKeys;
        tui.Session.Show(form);

        tui.Terminal.Press(ConsoleKey.F2, ConsoleModifiers.Control | ConsoleModifiers.Shift);
        tui.Pump();

        Assert.Equal(Keys.Control | Keys.Shift, seen);
    }
}
