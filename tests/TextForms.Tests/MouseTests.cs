using TextForms.Terminal;
using Xunit;

namespace TextForms.Tests;

public sealed class MouseTests
{
    [Fact]
    public void WheelOverButtonScrollsItsContainer()
    {
        using var tui = new Tui();
        using var form = new Form();
        var viewport = new FlowLayoutPanel
        {
            Size = new Size(240, 115), FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoScroll = true
        };
        for (int index = 0; index < 8; index++)
            viewport.Controls.Add(new Button { Text = $"Tile {index}", Size = new Size(160, 33) });
        form.Controls.Add(viewport);
        tui.Session.Show(form);
        tui.Pump();

        var tile = tui.Find("Tile 1");
        Assert.DoesNotContain("Tile 3", tui.Screen);
        tui.Terminal.Enqueue(new MouseInputEvent(tile, MouseAction.Wheel, MouseButton.None, -120));
        tui.Pump();

        Assert.True(viewport.AutoScrollPosition.Y < 0);
        Assert.Contains("Tile 3", tui.Screen);
        Assert.True(viewport.Controls[7].Focus());
        tui.Pump();
        Assert.Contains("Tile 7", tui.Screen);
        Tui.AssertNoHandles(form);
    }

    [Fact]
    public void ClickOnButtonFocusesItAndRaisesClick()
    {
        using var tui = new Tui();
        using var form = new HelloForms.MainForm();
        tui.Session.Show(form);
        tui.Terminal.Type("Maus");
        tui.Pump();

        Point caption = tui.Find("Übernehmen");
        tui.Terminal.Click(caption.X + 2, caption.Y);
        tui.Pump();

        Assert.Equal("Maus", form.Controls["label1"]!.Text);
        Assert.Same(form.Controls["button1"], tui.Session.FocusedControl);
    }

    [Fact]
    public void ClickRaisesMouseEventsInWinFormsOrder()
    {
        using var tui = new Tui();
        using var form = new Form();
        var label = new Label { Text = "Klick mich", AutoSize = true, Location = new Point(14, 15) };
        form.Controls.Add(label);
        var log = new List<string>();
        label.MouseDown += (_, e) => log.Add($"MouseDown {e.Button}");
        label.Click += (_, _) => log.Add("Click");
        label.MouseClick += (_, _) => log.Add("MouseClick");
        label.MouseUp += (_, _) => log.Add("MouseUp");
        tui.Session.Show(form);
        tui.Pump();

        Point text = tui.Find("Klick mich");
        tui.Terminal.Click(text.X + 4, text.Y);
        tui.Pump();

        Assert.Equal(["MouseDown Left", "Click", "MouseClick", "MouseUp"], log);
    }

    [Fact]
    public void ReleasingOutsideTheControlIsNoClick()
    {
        using var tui = new Tui();
        using var form = new Form();
        var button = new Button { Text = "Start", Location = new Point(14, 15), Size = new Size(77, 23) };
        form.Controls.Add(button);
        int clicks = 0;
        button.Click += (_, _) => clicks++;
        tui.Session.Show(form);
        tui.Pump();

        Point caption = tui.Find("Start");
        tui.Terminal
            .Enqueue(new MouseInputEvent(caption, MouseAction.Down, MouseButton.Left))
            .Enqueue(new MouseInputEvent(new Point(caption.X, caption.Y + 5), MouseAction.Up, MouseButton.Left));
        tui.Pump();

        Assert.Equal(0, clicks);
    }

    [Fact]
    public void ClickTogglesCheckBoxAndPlacesTheCaretInTextBox()
    {
        using var tui = new Tui();
        using var form = new Form();
        var checkBox = new CheckBox { Text = "Aktiv", AutoSize = true, Location = new Point(14, 15), TabIndex = 0 };
        var textBox = new TextBox { Text = "abcdef", Location = new Point(14, 60), Size = new Size(140, 23), TabIndex = 1 };
        form.Controls.AddRange([checkBox, textBox]);
        tui.Session.Show(form);
        tui.Pump();

        Point box = tui.Find("[ ] Aktiv");
        tui.Terminal.Click(box.X + 1, box.Y);
        tui.Pump();
        Assert.True(checkBox.Checked);
        Assert.Contains("[√] Aktiv", tui.Screen);

        // Clicking between "c" and "d" puts the caret there.
        Point text = tui.Find("abcdef");
        tui.Terminal.Click(text.X + 3, text.Y).Type("X");
        tui.Pump();

        Assert.Same(textBox, tui.Session.FocusedControl);
        Assert.Equal("abcXdef", textBox.Text);
    }

    [Fact]
    public void ClickPositionsRespectTheVisibleRegion()
    {
        using var tui = new Tui();
        tui.Terminal.Size = new Size(80, 24);
        using var form = new HelloForms.MainForm();
        tui.Session.Show(form);
        tui.Terminal.Type("Ausschnitt");
        tui.Pump();

        // The terminal shows the virtual screen from (10, 3) on.
        Point caption = tui.Find("Übernehmen");
        tui.Terminal.Click(caption.X - 10, caption.Y - 3);
        tui.Pump();

        Assert.Equal("Ausschnitt", form.Controls["label1"]!.Text);
    }

    [Fact]
    public void DisabledControlsIgnoreClicks()
    {
        using var tui = new Tui();
        using var form = new Form();
        var button = new Button { Text = "Gesperrt", Location = new Point(14, 15), Size = new Size(98, 23), Enabled = false };
        form.Controls.Add(button);
        int clicks = 0;
        button.Click += (_, _) => clicks++;
        tui.Session.Show(form);
        tui.Pump();

        Point caption = tui.Find("Gesperrt");
        tui.Terminal.Click(caption.X, caption.Y);
        tui.Pump();

        Assert.Equal(0, clicks);
        Assert.Equal(TerminalColor.Vga(8), tui.Session.Screen[caption.X, caption.Y].Style.Foreground);
    }

    [Fact]
    public void AltGrCharactersAreTextNotShortcuts()
    {
        using var tui = new Tui();
        using var form = new Form();
        var textBox = new TextBox();
        form.Controls.Add(textBox);
        tui.Session.Show(form);

        // On a German keyboard "@" is AltGr+Q, which a console reports as Ctrl+Alt+Q.
        tui.Terminal
            .Type("a")
            .Enqueue(new KeyInputEvent(ConsoleKey.Q, '@', ConsoleModifiers.Control | ConsoleModifiers.Alt))
            .Type("b");
        tui.Pump();

        Assert.Equal("a@b", textBox.Text);
    }
}
