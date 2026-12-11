using System.Runtime.InteropServices;
using System.Text;
using Xunit;

namespace TextForms.Tests;

public sealed class WindowTests
{
    [Fact]
    public void SessionThreadOwnsNoWinFormsWindows()
    {
        using var tui = new Tui();
        using var form = new HelloForms.MainForm();
        tui.Session.Show(form);
        tui.Terminal.Type("abc").Press(ConsoleKey.Tab).Press(ConsoleKey.Enter);
        tui.Pump();
        MessageBoxButtons buttons = MessageBoxButtons.OK;
        tui.Terminal.Press(ConsoleKey.Enter);
        MessageBox.Show("Hinweis", "Titel", buttons);

        // Every window that WinForms creates for a control has a class name starting with "WindowsForms10".
        var classNames = new List<string>();
        EnumThreadWindows(
            GetCurrentThreadId(),
            (window, _) =>
            {
                var name = new StringBuilder(256);
                GetClassNameW(window, name, name.Capacity);
                classNames.Add(name.ToString());
                return true;
            },
            IntPtr.Zero);

        Assert.DoesNotContain(classNames, name => name.StartsWith("WindowsForms10", StringComparison.Ordinal));
    }

    [Fact]
    public void FirstShowRaisesLifecycleEventsInWinFormsOrder()
    {
        using var tui = new Tui();
        using var form = new Form();
        form.Controls.Add(new TextBox());
        var log = new List<string>();
        form.Load += (_, _) => log.Add("Load");
        form.VisibleChanged += (_, _) => log.Add($"VisibleChanged {form.Visible}");
        form.Activated += (_, _) => log.Add("Activated");
        form.Shown += (_, _) => log.Add("Shown");
        form.Deactivate += (_, _) => log.Add("Deactivate");

        form.Show();
        Assert.Equal(["Load", "VisibleChanged True", "Activated", "Shown"], log);
        Assert.True(form.Visible);
        Assert.True(form.Controls[0].Visible);
        Assert.Contains(form, Application.OpenForms.Cast<Form>());

        form.Hide();
        form.Show();
        Assert.Equal(
            ["Load", "VisibleChanged True", "Activated", "Shown", "VisibleChanged False", "Deactivate", "VisibleChanged True", "Activated"],
            log);
        Tui.AssertNoHandles(form);
    }

    [Fact]
    public void CloseRaisesClosingEventsAndCanBeCancelled()
    {
        using var tui = new Tui();
        var form = new Form();
        var log = new List<string>();
        bool allowClose = false;
        form.FormClosing += (_, e) =>
        {
            log.Add($"FormClosing {e.CloseReason}");
            e.Cancel = !allowClose;
        };
        form.FormClosed += (_, _) => log.Add("FormClosed");
        tui.Session.Show(form);

        form.Close();
        Assert.False(form.IsDisposed);
        Assert.Same(form, tui.Session.ActiveForm);

        allowClose = true;
        tui.Terminal.Press(ConsoleKey.F4, ConsoleModifiers.Control);
        tui.Pump();

        Assert.Equal(["FormClosing UserClosing", "FormClosing UserClosing", "FormClosed"], log);
        Assert.True(form.IsDisposed);
        Assert.Null(tui.Session.ActiveForm);
    }

    [Fact]
    public void ShowDialogFromEventHandlerBlocksAndReturnsResult()
    {
        using var tui = new Tui();
        using var form = new Form { Text = "Main" };
        var open = new Button { Text = "Dialog" };
        form.Controls.Add(open);
        DialogResult result = DialogResult.None;
        bool wasModal = false;
        string enteredText = string.Empty;
        open.Click += (_, _) =>
        {
            using var dialog = new Form { Text = "Eingabe" };
            var input = new TextBox { TabIndex = 0 };
            var ok = new Button { Text = "OK", DialogResult = DialogResult.OK, TabIndex = 1, Top = 30 };
            dialog.Controls.AddRange([input, ok]);
            dialog.AcceptButton = ok;
            dialog.Shown += (_, _) => wasModal = dialog.Modal;
            result = dialog.ShowDialog(form);
            enteredText = input.Text;
        };
        tui.Session.Show(form);

        // Enter opens the dialog; the following keys are consumed by its modal loop.
        tui.Terminal.Press(ConsoleKey.Enter).Type("Wert").Press(ConsoleKey.Enter);
        tui.Pump();

        Assert.Equal(DialogResult.OK, result);
        Assert.Equal("Wert", enteredText);
        Assert.True(wasModal);
        Assert.Same(form, tui.Session.ActiveForm);
        Assert.Same(open, tui.Session.FocusedControl);
        Assert.DoesNotContain("Eingabe", tui.Screen);
    }

    [Fact]
    public void ClosingAModalDialogReturnsCancel()
    {
        using var tui = new Tui();
        using var dialog = new Form();
        dialog.Controls.Add(new TextBox());

        tui.Terminal.Type("a").Press(ConsoleKey.F4, ConsoleModifiers.Control);
        DialogResult result = dialog.ShowDialog();

        Assert.Equal(DialogResult.Cancel, result);
        Assert.False(dialog.IsDisposed);
        Assert.False(dialog.Visible);
    }

    [Fact]
    public void MessageBoxIsShownInTheTerminal()
    {
        using var tui = new Tui();
        using var form = new Form();
        var ask = new Button { Text = "Fragen" };
        form.Controls.Add(ask);
        var answers = new List<DialogResult>();
        ask.Click += (_, _) => answers.Add(MessageBox.Show(form, "Wirklich löschen?", "Bestätigung", MessageBoxButtons.YesNo));
        tui.Session.Show(form);

        tui.Terminal
            .Press(ConsoleKey.Enter).Press(ConsoleKey.Enter)                           // default button: Yes
            .Press(ConsoleKey.Enter).Press(ConsoleKey.Tab).Press(ConsoleKey.Enter)     // second button: No
            .Press(ConsoleKey.Enter).Press(ConsoleKey.Escape).Press(ConsoleKey.Enter); // Escape is ignored without Cancel
        tui.Pump();

        Assert.Equal([DialogResult.Yes, DialogResult.No, DialogResult.Yes], answers);
        Assert.Contains("Wirklich löschen?", tui.Terminal.Output.ToString());
        Assert.Contains(" Bestätigung ", tui.Terminal.Output.ToString());
        Assert.Same(form, tui.Session.ActiveForm);
    }

    [Fact]
    public void SecondFormIsShownOnTopAndWindowsCanBeSwitched()
    {
        using var tui = new Tui();
        using var first = new Form { Text = "Erstes" };
        using var second = new Form { Text = "Zweites" };
        tui.Session.Show(first);

        second.Show();
        Assert.Same(second, Form.ActiveForm);

        tui.Terminal.Press(ConsoleKey.F6, ConsoleModifiers.Control);
        tui.Pump();
        Assert.Same(first, Form.ActiveForm);

        second.Activate();
        Assert.Same(second, Form.ActiveForm);
    }

    [Fact]
    public void ChangingVisibilityAtRunTimeCreatesNoWindows()
    {
        using var tui = new Tui();
        using var form = new Form();
        var panel = new Panel { Width = 200, Height = 60 };
        var inner = new Label { Text = "Im Panel", AutoSize = true };
        panel.Controls.Add(inner);
        form.Controls.Add(panel);
        tui.Session.Show(form);
        tui.Pump();
        Assert.Contains("Im Panel", tui.Screen);

        panel.Visible = false;
        tui.Pump();
        Assert.DoesNotContain("Im Panel", tui.Screen);
        Assert.False(inner.Visible);

        panel.Visible = true;
        var added = new Button { Text = "Neu", Top = 30 };
        panel.Controls.Add(added);
        _ = added.Handle; // even asking for the handle does not create a window
        tui.Pump();

        Assert.Contains("Im Panel", tui.Screen);
        Assert.Contains("Neu", tui.Screen);
        Tui.AssertNoHandles(form);
    }

    [Fact]
    public void UnsupportedControlsAreShownAsPlaceholders()
    {
        using var tui = new Tui();
        using var form = new Form();
        form.Controls.Add(new PictureBox());
        tui.Session.Show(form);
        tui.Pump();

        Assert.Contains("PictureBox", tui.Screen);
        Tui.AssertNoHandles(form);
    }

    [Fact]
    public void WithoutSessionWinFormsBehavesNatively()
    {
        using (var tui = new Tui())
        {
            using var form = new Form();
            tui.Session.Show(form);
        }

        // The hooks are installed process-wide, but only act for terminal sessions.
        using var button = new Button();
        button.CreateControl();
        Assert.True(button.IsHandleCreated);
        Assert.Null(SynchronizationContext.Current as TextForms.Interop.TextFormsSynchronizationContext);
    }

    [Fact]
    public void PostsAfterDisposeCannotRunOrAccumulate()
    {
        using var tui = new Tui();
        var context = SynchronizationContext.Current!;
        tui.Session.Dispose();
        context.Post(_ => throw new InvalidOperationException("Disposed session ran a posted callback."), null);
        var queue = typeof(TerminalSession).GetField("_posted",
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!.GetValue(tui.Session)!;
        Assert.Equal(0, queue.GetType().GetProperty("Count")!.GetValue(queue));
    }

    private delegate bool EnumThreadWindowsCallback(IntPtr window, IntPtr parameter);

    [DllImport("user32.dll")]
    private static extern bool EnumThreadWindows(uint threadId, EnumThreadWindowsCallback callback, IntPtr parameter);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetClassNameW(IntPtr window, StringBuilder className, int maxCount);

    [DllImport("kernel32.dll")]
    private static extern uint GetCurrentThreadId();
}
