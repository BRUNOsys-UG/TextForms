using Xunit;

namespace TextForms.Tests;

public sealed class ContainerAndTextTests
{
    [Fact]
    public void MultilineTextBoxSupportsLineBreaksAndVerticalMovement()
    {
        using var tui = new Tui();
        using var form = new Form();
        var textBox = new TextBox { Multiline = true, AcceptsReturn = true, Width = 200, Height = 60 };
        form.Controls.Add(textBox);
        tui.Session.Show(form);

        tui.Terminal.Type("eins").Press(ConsoleKey.Enter).Type("zwei")
            .Press(ConsoleKey.UpArrow).Press(ConsoleKey.Home).Type("X");
        tui.Pump();

        Assert.Equal($"Xeins{Environment.NewLine}zwei", textBox.Text);
        Point first = tui.Session.Screen.Find("Xeins") ?? throw new InvalidOperationException();
        Point second = tui.Session.Screen.Find("zwei") ?? throw new InvalidOperationException();
        Assert.Equal(new Point(first.X, first.Y + 1), second);
    }

    [Fact]
    public void EnterInMultilineTextBoxWithoutAcceptsReturnGoesToAcceptButton()
    {
        using var tui = new Tui();
        using var form = new Form();
        var textBox = new TextBox { Multiline = true, Height = 60, TabIndex = 0 };
        var ok = new Button { Text = "OK", Top = 80, TabIndex = 1 };
        form.Controls.AddRange([textBox, ok]);
        form.AcceptButton = ok;
        int clicks = 0;
        ok.Click += (_, _) => clicks++;
        tui.Session.Show(form);

        tui.Terminal.Type("a").Press(ConsoleKey.Enter);
        tui.Pump();

        Assert.Equal(1, clicks);
        Assert.Equal("a", textBox.Text);
    }

    [Fact]
    public void PasswordAndReadOnlyAreRespected()
    {
        using var tui = new Tui();
        using var form = new Form();
        var password = new TextBox { PasswordChar = '*', TabIndex = 0 };
        var readOnly = new TextBox { ReadOnly = true, Text = "fest", Top = 30, TabIndex = 1 };
        form.Controls.AddRange([password, readOnly]);
        tui.Session.Show(form);

        tui.Terminal.Type("geheim").Press(ConsoleKey.Tab).Type("x").Press(ConsoleKey.Backspace);
        tui.Pump();

        Assert.Equal("geheim", password.Text);
        Assert.Equal('*', password.PasswordChar);
        Assert.Contains("******", tui.Screen);
        Assert.DoesNotContain("geheim", tui.Screen);
        Assert.Equal("fest", readOnly.Text);
    }

    [Fact]
    public void UserControlIsLoadedAndItsChildrenTakeFocus()
    {
        using var tui = new Tui();
        using var form = new Form();
        var userControl = new UserControl { Width = 250, Height = 60, TabIndex = 0 };
        var inner = new TextBox { Left = 14, Top = 15 };
        userControl.Controls.Add(inner);
        form.Controls.Add(userControl);
        bool loaded = false;
        userControl.Load += (_, _) => loaded = true;
        tui.Session.Show(form);

        tui.Terminal.Type("innen");
        tui.Pump();

        Assert.True(loaded);
        Assert.Same(inner, tui.Session.FocusedControl);
        Assert.Equal("innen", inner.Text);
        Assert.Contains("innen", tui.Screen);
        Tui.AssertNoHandles(form);
    }

    [Fact]
    public void NestedPanelClipsChildrenAndMouseCoordinatesRemainRelativeToEditor()
    {
        using var tui = new Tui();
        using var form = new Form { AutoScaleMode = AutoScaleMode.None, ClientSize = new Size(420, 210) };
        var user = new UserControl { Bounds = new Rectangle(28, 30, 280, 120) };
        var panel = new Panel { Bounds = new Rectangle(14, 15, 154, 75) };
        var editor = new TextBox { Bounds = new Rectangle(14, 15, 98, 24), Text = "abcdef" };
        var clipped = new Label { Bounds = new Rectangle(140, 45, 140, 24), Text = "UNIQUEOUTSIDE" };
        panel.Controls.AddRange([editor, clipped]); user.Controls.Add(panel); form.Controls.Add(user);
        tui.Session.Show(form); tui.Pump();
        Assert.Contains("abcdef", tui.Screen); Assert.DoesNotContain("UNIQUEOUTSIDE", tui.Screen);
        Point start = tui.Find("abcdef");
        tui.Terminal.Click(start.X + 2, start.Y).Type("X"); tui.Pump();
        Assert.Same(editor, tui.Session.FocusedControl); Assert.Equal("abXcdef", editor.Text);
        user.Location = new Point(42, 45); tui.Pump();
        Point moved = tui.Find("abXcdef"); Assert.True(moved.X > start.X); Assert.True(moved.Y > start.Y);
        Tui.AssertNoHandles(form);
    }

    [Fact]
    public void LayoutEnginesArrangeControlsWithoutHandles()
    {
        using var tui = new Tui();
        using var form = new Form { ClientSize = new Size(420, 150) };
        var flow = new FlowLayoutPanel { Dock = DockStyle.Fill };
        var first = new Button { Text = "Eins", Width = 84 };
        var second = new Button { Text = "Zwei", Width = 84 };
        flow.Controls.AddRange([first, second]);
        form.Controls.Add(flow);
        tui.Session.Show(form);
        tui.Pump();

        // The flow layout placed the second button to the right of the first one ...
        Assert.True(second.Left >= first.Right);
        Assert.Equal(form.ClientSize, flow.Size);

        // ... and the terminal shows them in that arrangement.
        Point eins = tui.Session.Screen.Find("Eins") ?? throw new InvalidOperationException();
        Point zwei = tui.Session.Screen.Find("Zwei") ?? throw new InvalidOperationException();
        Assert.Equal(eins.Y, zwei.Y);
        Assert.True(zwei.X > eins.X);
    }

    [Fact]
    public void DisablingTheFocusedControlMovesTheFocusOn()
    {
        using var tui = new Tui();
        using var form = new Form();
        var first = new TextBox { TabIndex = 0 };
        var second = new TextBox { TabIndex = 1, Top = 30 };
        form.Controls.AddRange([first, second]);
        tui.Session.Show(form);
        Assert.Same(first, tui.Session.FocusedControl);

        first.Visible = false;
        tui.Pump();

        Assert.Same(second, tui.Session.FocusedControl);
        tui.Terminal.Type("weiter");
        tui.Pump();
        Assert.Equal("weiter", second.Text);
        Assert.Equal(string.Empty, first.Text);
    }
}
