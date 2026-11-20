using TextForms.Terminal;
using Xunit;

namespace TextForms.Tests;

public sealed class TextSelectionTests
{
    [Theory]
    [InlineData(LayoutDensity.Compact, false)]
    [InlineData(LayoutDensity.Roomy, false)]
    [InlineData(LayoutDensity.Compact, true)]
    [InlineData(LayoutDensity.Roomy, true)]
    public void DragSelectsAcrossLinesInNestedEditorAndTypingReplacesSelection(LayoutDensity density, bool reverse)
    {
        using var tui = new Tui(new TextFormsOptions { Density = density }); tui.Terminal.Size = new Size(110, 55);
        using var form = new Form { AutoScaleMode = AutoScaleMode.None, ClientSize = new Size(350, 240) };
        var user = new UserControl { Bounds = new Rectangle(14, 15, 300, 210) };
        var panel = new Panel { Dock = DockStyle.Fill };
        var box = new TextBox { Multiline = true, AcceptsReturn = true, Bounds = new Rectangle(14, 15, 252, 150), Text = "Alpha beta\r\nGamma delta\r\nOmega" };
        panel.Controls.Add(box); user.Controls.Add(panel); form.Controls.Add(user); tui.Session.Show(form); tui.Pump();
        Point first = tui.Find("Alpha beta"), second = tui.Find("Gamma delta");
        Point start = new(first.X + 6, first.Y), end = new(second.X + 5, second.Y);
        if (reverse) (start, end) = (end, start);
        tui.Terminal.Enqueue(new MouseInputEvent(start, MouseAction.Down, MouseButton.Left))
            .Enqueue(new MouseInputEvent(end, MouseAction.Move, MouseButton.Left))
            .Enqueue(new MouseInputEvent(end, MouseAction.Up, MouseButton.Left)); tui.Pump();
        Assert.Equal(6, box.SelectionStart); Assert.Equal("beta\r\nGamma", box.SelectedText);
        Assert.Equal(tui.Session.Options.Theme.SelectionBackground, tui.Session.Screen[first.X + 6, first.Y].Style.Background);
        tui.Terminal.Type("X"); tui.Pump(); Assert.Equal("Alpha X delta\r\nOmega", box.Text);
        Assert.Equal(0, box.SelectionLength); Tui.AssertNoHandles(form);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void DoubleClickSelectsWordAndReadonlyTextCanBeSelected(bool readOnly)
    {
        using var tui = new Tui(); using var form = new Form();
        var box = new TextBox { Width = 252, Text = "Alpha beta gamma", ReadOnly = readOnly }; form.Controls.Add(box);
        tui.Session.Show(form); tui.Pump(); Point word = tui.Find("beta");
        tui.Terminal.Click(word.X + 1, word.Y).Click(word.X + 1, word.Y); tui.Pump();
        Assert.Equal("beta", box.SelectedText);
        tui.Terminal.Type("X"); tui.Pump(); Assert.Equal(readOnly ? "Alpha beta gamma" : "Alpha X gamma", box.Text);
        Tui.AssertNoHandles(form);
    }

    [Fact]
    public void KeyboardSelectsWordsLinesAndWholeDocument()
    {
        using var tui = new Tui(); using var form = new Form();
        var box = new TextBox { Multiline = true, Size = new Size(280, 150), Text = "Alpha beta\r\nGamma delta" }; form.Controls.Add(box);
        tui.Session.Show(form); box.Select(0, 0);
        tui.Terminal.Press(ConsoleKey.RightArrow, ConsoleModifiers.Control | ConsoleModifiers.Shift); tui.Pump(); Assert.Equal("Alpha ", box.SelectedText);
        tui.Terminal.Press(ConsoleKey.RightArrow).Press(ConsoleKey.End, ConsoleModifiers.Shift); tui.Pump(); Assert.Equal("beta", box.SelectedText);
        tui.Terminal.Press(ConsoleKey.A, ConsoleModifiers.Control); tui.Pump(); Assert.Equal(box.Text, box.SelectedText);
        tui.Terminal.Press(ConsoleKey.LeftArrow).Press(ConsoleKey.End, ConsoleModifiers.Control)
            .Press(ConsoleKey.LeftArrow, ConsoleModifiers.Control | ConsoleModifiers.Shift); tui.Pump(); Assert.Equal("delta", box.SelectedText);
        Tui.AssertNoHandles(form);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void HideSelectionControlsHighlightWhenFocusLeaves(bool hideSelection)
    {
        using var tui = new Tui(); using var form = new Form();
        var box = new TextBox { Width = 252, Text = "Alpha beta", HideSelection = hideSelection };
        var other = new TextBox { Top = 60 }; form.Controls.AddRange([box, other]);
        tui.Session.Show(form); box.Select(6, 4); tui.Pump(); Point beta = tui.Find("beta");
        other.Focus(); tui.Pump();
        Assert.Equal("beta", box.SelectedText);
        Assert.Equal(!hideSelection, tui.Session.Screen[beta.X, beta.Y].Style.Background == tui.Session.Options.Theme.SelectionBackground);
    }

    [Fact]
    public void ViewportScrollPreservesDocumentAndSelectionAndTypingRevealsCaret()
    {
        using var tui = new Tui(); using var form = new Form();
        var box = new TextBox { Multiline = true, WordWrap = false, HideSelection = false, Size = new Size(252, 90), Text = string.Join("\r\n", Enumerable.Range(1, 30).Select(i => $"Row {i:00}: abcdefghijklmnopqrstuvwxyz")) };
        form.Controls.Add(box); tui.Session.Show(form); box.Select(0, 3); tui.Pump();
        string original = box.Text; int changes = 0; box.TextChanged += (_, _) => changes++;
        TextBoxViewport.ScrollTo(box, 9, 8); tui.Pump();
        Assert.DoesNotContain("Row 01", tui.Screen); Assert.Contains("bcdefghijklmnopqrstuvwxyz", tui.Screen);
        Assert.Equal("Row", box.SelectedText); Assert.Equal(original, box.Text); Assert.Equal(0, changes);
        tui.Terminal.Type("X"); tui.Pump(); Assert.StartsWith("X 01:", box.Text); Assert.Contains("X 01:", tui.Screen);
        Assert.Equal(1, changes); Tui.AssertNoHandles(form);
    }

    [Fact]
    public void NestedDemoEditsSurviveScrollAwayAndBack()
    {
        using var tui = new Tui(); tui.Terminal.Size = new Size(110, 40);
        using var form = new RetroForms.ControlsForm(); tui.Session.Show(form);
        tui.Terminal.Press(ConsoleKey.D3, ConsoleModifiers.Control); tui.Pump();
        var box = Assert.IsType<TextBox>(Assert.Single(form.Controls.Find("ScrollPreview", true)));
        Assert.True(box.Multiline); Assert.False(box.ReadOnly); box.Focus(); box.Select(0, 0);
        tui.Terminal.Type("EDIT "); tui.Pump(); Assert.StartsWith("EDIT Zeile 001:", box.Text);
        var vertical = Assert.IsType<VScrollBar>(Assert.Single(form.Controls.Find("VerticalScroll", true)));
        vertical.Value = 20; tui.Pump(); Assert.Contains("Zeile 021", tui.Screen);
        vertical.Value = 0; tui.Pump(); Assert.Contains("EDIT Zeile 001", tui.Screen);
        Assert.Equal(100, box.Lines.Length); Tui.AssertNoHandles(form);
    }
}
