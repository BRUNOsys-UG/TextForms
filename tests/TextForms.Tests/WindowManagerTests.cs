using System.Globalization;
using TextForms.Terminal;
using Xunit;

namespace TextForms.Tests;

/// <summary>Closing, minimizing, maximizing and moving windows with keyboard and mouse.</summary>
public sealed class WindowManagerTests
{
    [Fact]
    public void ClickOnCloseButtonClosesTheWindow()
    {
        using var tui = new Tui();
        var form = new HelloForms.MainForm();
        bool closed = false;
        form.FormClosed += (_, _) => closed = true;
        tui.Session.Show(form);
        tui.Pump();

        Point close = tui.Find("×");
        tui.Terminal.Click(close.X, close.Y);
        tui.Pump();

        Assert.True(closed);
        Assert.True(form.IsDisposed);
    }

    [Fact]
    public void ControlMenuClosesTheWindowByKeyboard()
    {
        using var culture = new UiCulture("de-DE");
        using var tui = new Tui();
        var form = new HelloForms.MainForm();
        tui.Session.Show(form);

        tui.Terminal.Press(ConsoleKey.OemMinus, ConsoleModifiers.Alt);
        tui.Pump();
        Assert.Equal(
            [
                "╭────────────────────────────╮",
                "│ Wiederherstellen   Strg+F5 │",
                "│ Minimieren         Strg+F9 │",
                "│ Maximieren        Strg+F10 │",
                "│────────────────────────────│",
                "│ Schließen          Strg+F4 │",
                "│ Nächstes Fenster   Strg+F6 │",
                "╰────────────────────────────╯",
            ],
            tui.CutOut("╭────", 30, 8));

        // While the menu is open, keys go to the menu: the text box stays empty.
        tui.Terminal.Type("x").Press(ConsoleKey.DownArrow).Press(ConsoleKey.DownArrow).Press(ConsoleKey.Enter);
        tui.Pump();

        Assert.True(form.IsDisposed);
    }

    [Fact]
    public void ControlMenuOpensByClickAndClosesWithEscape()
    {
        using var culture = new UiCulture("en-US");
        using var tui = new Tui();
        using var form = new HelloForms.MainForm();
        tui.Session.Show(form);
        tui.Pump();

        Point box = tui.Find("≡");
        tui.Terminal.Click(box.X, box.Y);
        tui.Pump();
        Assert.Contains("Close", tui.Screen);

        tui.Terminal.Press(ConsoleKey.Escape).Type("a");
        tui.Pump();
        Assert.DoesNotContain("Close", tui.Screen);
        Assert.Equal("a", form.Controls["textBox1"]!.Text);

        // Choosing an item with the mouse.
        tui.Terminal.Click(box.X, box.Y);
        tui.Pump();
        Point maximize = tui.Find("Maximize");
        tui.Terminal.Click(maximize.X, maximize.Y);
        tui.Pump();
        Assert.Equal(FormWindowState.Maximized, form.WindowState);
    }

    [Fact]
    public void MaximizingFillsTheScreenAndRunsTheFormsLayout()
    {
        using var tui = new Tui();
        using var form = new Form { Text = "Haupt", ClientSize = new Size(280, 120) };
        var corner = new Button
        {
            Text = "OK",
            Location = new Point(189, 85),
            Size = new Size(77, 23),
            Anchor = AnchorStyles.Bottom | AnchorStyles.Right,
        };
        form.Controls.Add(corner);
        int resized = 0;
        form.Resize += (_, _) => resized++;
        tui.Session.Show(form);
        tui.Pump();

        tui.Terminal.Press(ConsoleKey.F10, ConsoleModifiers.Control);
        tui.Pump();

        // 100 x 30 screen, minus the frame: 98 x 28 cells of 7 x 7.5 px.
        Assert.Equal(FormWindowState.Maximized, form.WindowState);
        Assert.Equal(new Size(686, 210), form.ClientSize);
        Assert.True(resized > 0);
        Assert.Equal(new Point(686 - 14 - 77, 210 - 12 - 23), corner.Location);
        Assert.Equal(new Point(0, 0), tui.Find("╭│≡│"));
        Assert.Equal('╯', tui.Session.Screen[99, 29].Character);
        Assert.Contains("│▁│▫│×│", tui.Screen);

        tui.Terminal.Press(ConsoleKey.F10, ConsoleModifiers.Control);
        tui.Pump();

        Assert.Equal(FormWindowState.Normal, form.WindowState);
        Assert.Equal(new Size(280, 120), form.ClientSize);
        Assert.Equal(new Point(189, 85), corner.Location);
        Tui.AssertNoHandles(form);
    }

    [Fact]
    public void FormThatStartsMaximizedFillsTheScreen()
    {
        using var tui = new Tui();
        using var form = new Form { WindowState = FormWindowState.Maximized };
        tui.Session.Show(form);
        tui.Pump();

        Assert.Equal(new Point(0, 0), tui.Find("╭│≡│"));
        Assert.Equal('╯', tui.Session.Screen[99, 29].Character);
    }

    [Fact]
    public void MinimizedWindowBecomesAnIconAndIsRestoredByClick()
    {
        using var tui = new Tui();
        using var first = new Form { Text = "Erstes" };
        using var second = new Form { Text = "Zweites" };
        second.Controls.Add(new TextBox());
        tui.Session.Show(first);
        tui.Session.Show(second);

        tui.Terminal.Press(ConsoleKey.F9, ConsoleModifiers.Control);
        tui.Pump();

        // The other window takes over; the minimized one sits in the bottom row.
        Assert.Equal(FormWindowState.Minimized, second.WindowState);
        Assert.Same(first, Form.ActiveForm);
        Point icon = tui.Find(" ≡ Zweites ");
        Assert.Equal(29, icon.Y);
        Assert.DoesNotContain("│          Zweites", tui.Screen);

        tui.Terminal.Click(icon.X + 3, icon.Y);
        tui.Pump();

        Assert.Equal(FormWindowState.Normal, second.WindowState);
        Assert.Same(second, Form.ActiveForm);
        tui.Terminal.Type("da");
        tui.Pump();
        Assert.Equal("da", second.Controls[0].Text);
    }

    [Fact]
    public void ModalDialogCannotBeMinimizedOrBypassed()
    {
        using var tui = new Tui();
        using var main = new Form { Text = "Haupt", ClientSize = new Size(500, 200) };
        tui.Session.Show(main);
        tui.Pump();
        Point mainClose = tui.Find("×");

        using var dialog = new Form { Text = "Dialog", ClientSize = new Size(150, 60) };
        dialog.Controls.Add(new Button { Text = "OK", DialogResult = DialogResult.OK });

        // Ctrl+F9 and a click on the main window behind the dialog have no effect.
        tui.Terminal.Press(ConsoleKey.F9, ConsoleModifiers.Control).Click(mainClose.X, mainClose.Y).Press(ConsoleKey.Enter);
        DialogResult result = dialog.ShowDialog(main);

        Assert.Equal(DialogResult.OK, result);
        Assert.Equal(FormWindowState.Normal, dialog.WindowState);
        Assert.False(main.IsDisposed);
    }

    [Fact]
    public void DraggingTheTitleBarMovesTheWindow()
    {
        using var tui = new Tui();
        using var form = new HelloForms.MainForm();
        tui.Session.Show(form);
        tui.Pump();
        Point before = tui.Find("╭│≡│");
        Point grip = tui.Find("HelloForms");

        tui.Terminal
            .Enqueue(new MouseInputEvent(grip, MouseAction.Down, MouseButton.Left))
            .Enqueue(new MouseInputEvent(new Point(grip.X - 10, grip.Y - 4), MouseAction.Move, MouseButton.Left))
            .Enqueue(new MouseInputEvent(new Point(grip.X - 10, grip.Y - 4), MouseAction.Up, MouseButton.Left));
        tui.Pump();

        Assert.Equal(new Point(before.X - 10, before.Y - 4), tui.Find("╭│≡│"));
    }

    [Fact]
    public void ClickActivatesTheWindowUnderThePointer()
    {
        using var tui = new Tui();
        using var back = new Form { Text = "Hinten", ClientSize = new Size(500, 200) };
        using var front = new Form { Text = "Vorn", ClientSize = new Size(150, 60) };
        tui.Session.Show(back);
        tui.Session.Show(front);
        tui.Pump();
        Assert.Same(front, Form.ActiveForm);

        Point title = tui.Find("Hinten");
        tui.Terminal.Click(title.X, title.Y);
        tui.Pump();

        Assert.Same(back, Form.ActiveForm);
    }

    /// <summary>Sets the UI culture of the test thread and restores it afterwards.</summary>
    private sealed class UiCulture : IDisposable
    {
        private readonly CultureInfo _previous = CultureInfo.CurrentUICulture;

        public UiCulture(string name) => CultureInfo.CurrentUICulture = new CultureInfo(name);

        public void Dispose() => CultureInfo.CurrentUICulture = _previous;
    }
}
