using TextForms.Presenters;
using Xunit;

namespace TextForms.Tests;

public sealed class ScrollBarTests
{
    [Theory]
    [InlineData(false, LayoutDensity.Compact)]
    [InlineData(false, LayoutDensity.Roomy)]
    [InlineData(true, LayoutDensity.Compact)]
    [InlineData(true, LayoutDensity.Roomy)]
    public void ScrollbarArrowsAndTrackScrollWithoutChangingSelectionOrChecks(bool checkedList, LayoutDensity density)
    {
        using var tui = new Tui(new TextFormsOptions { Density = density });
        using var form = new Form { AutoScaleMode = AutoScaleMode.None, ClientSize = new Size(240, 180) };
        ListBox list = checkedList ? new CheckedListBox() : new ListBox();
        list.Bounds = new Rectangle(14, 15, 154, 120);
        list.Items.AddRange(Enumerable.Range(0, 40).Select(i => (object)$"Entry {i:00}").ToArray());
        list.SelectedIndex = 0;
        form.Controls.Add(list);
        tui.Session.Show(form);
        tui.Pump();
        Rectangle bounds = tui.Session.GetScreenBounds(list)!.Value;
        int rows = bounds.Height - 2;
        int changes = 0;
        int doubleClicks = 0;
        list.SelectedIndexChanged += (_, _) => changes++;
        list.DoubleClick += (_, _) => doubleClicks++;
        tui.Terminal.Click(bounds.Right - 2, bounds.Bottom - 2);
        tui.Pump();
        Assert.Equal(1, list.TopIndex);
        tui.Terminal.Click(bounds.Right - 2, bounds.Bottom - 2).Click(bounds.Right - 2, bounds.Bottom - 2);
        tui.Pump();
        Assert.Equal(3, list.TopIndex);
        tui.Terminal.Click(bounds.Right - 2, bounds.Bottom - 3);
        tui.Pump();
        Assert.Equal(Math.Min(rows + 3, 40 - rows), list.TopIndex);
        int beforeUp = list.TopIndex;
        tui.Terminal.Click(bounds.Right - 2, bounds.Top + 1);
        tui.Pump();
        Assert.Equal(beforeUp - 1, list.TopIndex);
        int beforeThumb = list.TopIndex;
        int thumb = 1 + (int)((long)beforeThumb * Math.Max(0, rows - 3) / (40 - rows));
        tui.Terminal.Click(bounds.Right - 2, bounds.Top + 1 + thumb);
        tui.Pump();
        Assert.Equal(beforeThumb, list.TopIndex);
        Assert.Equal(0, list.SelectedIndex);
        Assert.Equal(0, changes);
        Assert.Equal(0, doubleClicks);
        if (list is CheckedListBox checks) Assert.Empty(checks.CheckedIndices.Cast<int>());
    }

    [Fact]
    public void PopupScrollArrowsKeepPopupOpenAndKeyboardCanRevealSelectionAgain()
    {
        using var tui = new Tui();
        using var form = new Form();
        tui.Session.Show(form);
        var list = new PopupList(Enumerable.Range(0, 30).Select(i => new PopupItem($"Row {i:00}")).ToArray(), new Rectangle(10, 3, 12, 1), maxRows: 3);
        var popup = new TestPopup(list);
        tui.Session.OpenPopup(popup);
        tui.Pump();
        tui.Terminal.Click(list.Bounds.Right - 1, list.Bounds.Bottom - 2);
        tui.Pump();
        Assert.Contains("Row 03", tui.Screen);
        Assert.DoesNotContain("Row 00", tui.Screen);
        Assert.False(popup.Accepted);
        Assert.Equal(0, list.Selected);
        tui.Terminal.Click(list.Bounds.Right - 1, list.Bounds.Top + 1);
        tui.Pump();
        Assert.Contains("Row 00", tui.Screen);
        tui.Terminal.Press(ConsoleKey.End);
        tui.Pump();
        Assert.Contains("Row 29", tui.Screen);
        Assert.Equal(29, list.Selected);
    }

    private sealed class TestPopup(PopupList list) : Popup(list)
    {
        internal bool Accepted { get; private set; }
        public override void Accept(TerminalSession session, int index) => Accepted = true;
    }
}
