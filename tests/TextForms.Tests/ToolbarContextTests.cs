using Xunit;

namespace TextForms.Tests;

public sealed class ToolbarContextTests
{
    [Fact]
    public void ToolbarMnemonicsClickAndCheckOnClickUseActualItems()
    {
        using var tui = new Tui();
        using var form = new Form();
        var strip = new ToolStrip();
        var button = new ToolStripButton("&Fett") { CheckOnClick = true };
        strip.Items.Add(button);
        form.Controls.Add(strip);
        int clicks = 0;
        button.Click += (_, _) => clicks++;
        tui.Session.Show(form);
        tui.Terminal.Press(ConsoleKey.F, ConsoleModifiers.Alt);
        tui.Pump();
        Assert.True(button.Checked);
        Assert.Equal(1, clicks);
        Point caption = tui.Find("Fett");
        tui.Terminal.Click(caption.X + 1, caption.Y);
        tui.Pump();
        Assert.False(button.Checked);
        Assert.Equal(2, clicks);
        Tui.AssertNoHandles(form);
    }

    [Fact]
    public void ToolbarDropDownOpensExistingMenuAndInvokesCommand()
    {
        using var tui = new Tui();
        using var form = new Form();
        var strip = new ToolStrip();
        var drop = new ToolStripDropDownButton("&Aktionen");
        int invoked = 0;
        drop.DropDownItems.Add("&Start", null, (_, _) => invoked++);
        strip.Items.Add(drop);
        form.Controls.Add(strip);
        tui.Session.Show(form);
        tui.Terminal.Press(ConsoleKey.A, ConsoleModifiers.Alt).Type("s");
        tui.Pump();
        Assert.Equal(1, invoked);
        Tui.AssertNoHandles(form);
    }

    [Fact]
    public void ContextMenuRightClickRaisesLifecycleAndCommandEvents()
    {
        using var tui = new Tui();
        using var form = new Form();
        var text = new TextBox { Text = "Right click", Width = 180 };
        using var menu = new ContextMenuStrip();
        text.ContextMenuStrip = menu;
        form.Controls.Add(text);
        var events = new List<string>();
        menu.Items.Add("&Start", null, (_, _) => events.Add("click"));
        menu.Opening += (_, _) => { Assert.Same(text, menu.SourceControl); events.Add("opening"); };
        menu.Opened += (_, _) => events.Add("opened");
        menu.Closing += (_, e) => { Assert.Equal(ToolStripDropDownCloseReason.ItemClicked, e.CloseReason); events.Add("closing"); };
        menu.Closed += (_, _) => events.Add("closed");
        tui.Session.Show(form);
        tui.Pump();
        Point point = tui.Find("Right click");
        tui.Terminal.Enqueue(new TextForms.Terminal.MouseInputEvent(point, TextForms.Terminal.MouseAction.Down, TextForms.Terminal.MouseButton.Right))
            .Enqueue(new TextForms.Terminal.MouseInputEvent(point, TextForms.Terminal.MouseAction.Up, TextForms.Terminal.MouseButton.Right)).Type("s");
        tui.Pump();
        Assert.Equal(new[] { "opening", "opened", "closing", "closed", "click" }, events);
        Assert.False(menu.Visible);
        Assert.False(menu.IsHandleCreated);
        Tui.AssertNoHandles(form);
    }

    [Fact]
    public void ContextOpeningAndClosingCanBeCancelledAndShiftF10Works()
    {
        using var tui = new Tui();
        using var form = new Form();
        var input = new TextBox();
        using var menu = new ContextMenuStrip();
        menu.Items.Add("Action");
        input.ContextMenuStrip = menu;
        form.Controls.Add(input);
        tui.Session.Show(form);
        bool rejectOpen = true, rejectClose = true;
        menu.Opening += (_, e) => e.Cancel = rejectOpen;
        menu.Closing += (_, e) => e.Cancel = rejectClose;
        tui.Terminal.Press(ConsoleKey.F10, ConsoleModifiers.Shift);
        tui.Pump();
        Assert.False(menu.Visible);
        rejectOpen = false;
        tui.Terminal.Press(ConsoleKey.F10, ConsoleModifiers.Shift).Press(ConsoleKey.Escape);
        tui.Pump();
        Assert.True(menu.Visible);
        rejectClose = false;
        tui.Terminal.Press(ConsoleKey.Escape);
        tui.Pump();
        Assert.False(menu.Visible);
    }

    [Fact]
    public void ExplicitContextShowAndNestedMenuStayHandleFree()
    {
        using var tui = new Tui();
        using var form = new Form();
        var input = new TextBox();
        form.Controls.Add(input);
        tui.Session.Show(form);
        using var menu = new ContextMenuStrip();
        var child = new ToolStripMenuItem("&Mehr");
        int clicks = 0;
        child.DropDownItems.Add("&Start", null, (_, _) => clicks++);
        menu.Items.Add(child);
        menu.Show(input, new Point(10, 10));
        tui.Terminal.Type("ms");
        tui.Pump();
        Assert.Equal(1, clicks);
        Assert.False(menu.IsHandleCreated);
        menu.Show(input, new Point(10, 10));
        Assert.True(menu.Visible);
        menu.Hide();
        Assert.False(menu.Visible);
        Tui.AssertNoHandles(form);
    }

    [Fact]
    public void FocusedToolbarCanNavigateCommandsWithArrowKeys()
    {
        using var tui = new Tui();
        using var form = new Form();
        var tools = new ToolStrip { TabStop = true };
        tools.Items.Add("First");
        ToolStripItem second = tools.Items.Add("Second");
        int clicks = 0;
        second.Click += (_, _) => clicks++;
        form.Controls.Add(tools);
        tui.Session.Show(form);
        tools.Focus();
        tui.Terminal.Press(ConsoleKey.RightArrow).Press(ConsoleKey.Enter);
        tui.Pump();
        Assert.Equal(1, clicks);
    }
}
