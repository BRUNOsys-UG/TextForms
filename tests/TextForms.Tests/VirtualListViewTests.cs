using TextForms.Terminal;
using Xunit;

namespace TextForms.Tests;

public sealed class VirtualListViewTests
{
    private static ListView CreateList(int count = 100_000)
    {
        var list = new ListView
        {
            View = View.Details, Bounds = new Rectangle(14, 15, 350, 150),
            VirtualMode = true, VirtualListSize = count, MultiSelect = false,
        };
        list.Columns.Add("Name", 140); list.Columns.Add("Number", 140);
        return list;
    }

    [Theory]
    [InlineData(LayoutDensity.Compact)]
    [InlineData(LayoutDensity.Roomy)]
    public void RenderingAndNavigationRetrieveOnlyVisibleVirtualRows(LayoutDensity density)
    {
        using var tui = new Tui(new TextFormsOptions { Density = density }); tui.Terminal.Size = new Size(110, 50);
        using var form = new Form { AutoScaleMode = AutoScaleMode.None, ClientSize = new Size(420, 240) };
        var list = CreateList();
        var requested = new List<int>();
        list.RetrieveVirtualItem += (_, e) => { requested.Add(e.ItemIndex); e.Item = new ListViewItem([$"Item {e.ItemIndex:000000}", e.ItemIndex.ToString()]); };
        form.Controls.Add(list); tui.Session.Show(form); list.Focus(); tui.Pump();
        Assert.Contains("Item 000000", tui.Screen);
        Assert.InRange(requested.Count, 1, 50);
        requested.Clear();
        tui.Terminal.Press(ConsoleKey.End); tui.Pump();
        Assert.Equal(99_999, Assert.Single(list.SelectedIndices.Cast<int>()));
        Assert.Equal(99_999, list.FocusedItem!.Index);
        Assert.True(list.Items[99_999].Selected); Assert.True(list.Items[99_999].Focused);
        Assert.Contains("Item 099999", tui.Screen);
        Assert.InRange(requested.Count, 1, 60);
        requested.Clear();
        tui.Terminal.Press(ConsoleKey.UpArrow); tui.Pump();
        Assert.Equal(99_998, Assert.Single(list.SelectedIndices.Cast<int>()));
        Assert.False(list.Items[99_999].Selected); Assert.False(list.Items[99_999].Focused);
        Assert.True(list.Items[99_998].Selected);
        Assert.InRange(requested.Count, 1, 60);
        Tui.AssertNoHandles(form);
    }

    [Fact]
    public void VirtualSelectionCollectionSupportsAddRemoveClearAndFreshItems()
    {
        using var tui = new Tui(); using var form = new Form();
        var list = CreateList(1000); list.MultiSelect = true;
        list.RetrieveVirtualItem += (_, e) => e.Item = new ListViewItem($"Item {e.ItemIndex}");
        form.Controls.Add(list); tui.Session.Show(form);
        var changed = new List<(int Index, bool Selected)>();
        list.ItemSelectionChanged += (_, e) => changed.Add((e.ItemIndex, e.IsSelected));
        list.SelectedIndices.Add(900); list.SelectedIndices.Add(3);
        Assert.Equal(new[] { 3, 900 }, list.SelectedIndices.Cast<int>());
        Assert.True(list.Items[900].Selected); Assert.True(list.SelectedIndices.Contains(3));
        list.Items[3].Selected = true; // repeated assignment must not raise a duplicate event
        Assert.Equal(new[] { (900, true), (3, true) }, changed);
        list.SelectedIndices.Remove(3);
        Assert.False(list.Items[3].Selected); Assert.Equal(900, Assert.Single(list.SelectedIndices.Cast<int>()));
        list.SelectedIndices.Clear(); Assert.Empty(list.SelectedIndices.Cast<int>()); Assert.False(list.Items[900].Selected);
        Assert.Equal(new[] { (900, true), (3, true), (3, false), (900, false) }, changed);
        Tui.AssertNoHandles(form);
    }

    [Fact]
    public void MouseSelectsVirtualRowsAndEnterActivatesWithoutScanningItems()
    {
        using var tui = new Tui(); using var form = new Form(); var list = CreateList();
        list.RetrieveVirtualItem += (_, e) => e.Item = new ListViewItem($"Item {e.ItemIndex:000000}");
        form.Controls.Add(list); tui.Session.Show(form); tui.Pump();
        int activated = 0; list.ItemActivate += (_, _) => activated++;
        Point row = tui.Find("Item 000002"); tui.Terminal.Click(row.X + 2, row.Y); tui.Pump();
        Assert.Equal(2, Assert.Single(list.SelectedIndices.Cast<int>()));
        tui.Terminal.Press(ConsoleKey.Enter); tui.Pump(); Assert.Equal(1, activated);
        Tui.AssertNoHandles(form);
    }

    [Fact]
    public void VirtualTypeSearchUsesNativeSearchEventInsteadOfScanning()
    {
        using var tui = new Tui(); using var form = new Form(); var list = CreateList();
        int requests = 0; SearchForVirtualItemEventArgs? search = null;
        list.RetrieveVirtualItem += (_, e) => { requests++; e.Item = new ListViewItem($"Item {e.ItemIndex:000000}"); };
        list.SearchForVirtualItem += (_, e) => { search = e; e.Index = 75_000; };
        form.Controls.Add(list); tui.Session.Show(form); list.Focus(); tui.Pump(); requests = 0;
        tui.Terminal.Type("i"); tui.Pump();
        Assert.NotNull(search); Assert.True(search.IsTextSearch); Assert.True(search.IsPrefixSearch); Assert.Equal("i", search.Text);
        Assert.Equal(75_000, Assert.Single(list.SelectedIndices.Cast<int>()));
        Assert.InRange(requests, 1, 50); Tui.AssertNoHandles(form);
    }

    [Fact]
    public void ShrinkingVirtualListDropsOutOfRangeFocusSelectionAndTopItem()
    {
        using var tui = new Tui(); using var form = new Form(); var list = CreateList(1000);
        list.RetrieveVirtualItem += (_, e) => e.Item = new ListViewItem($"Item {e.ItemIndex:000000}");
        form.Controls.Add(list); tui.Session.Show(form); list.Focus();
        tui.Terminal.Press(ConsoleKey.End); tui.Pump();
        list.VirtualListSize = 3; tui.Pump();
        Assert.Empty(list.SelectedIndices.Cast<int>()); Assert.Null(list.FocusedItem);
        Assert.Contains("Item 000000", tui.Screen);
        list.VirtualListSize = 0; tui.Terminal.Press(ConsoleKey.Home).Type("a"); tui.Pump();
        Assert.Null(list.TopItem); Assert.Empty(list.SelectedIndices.Cast<int>()); Tui.AssertNoHandles(form);
    }
}
