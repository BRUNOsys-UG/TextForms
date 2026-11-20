using TextForms.Presenters;
using Xunit;

namespace TextForms.Tests;

public sealed class ItemControlTests
{
    [Fact]
    public void TreeSelectionAndExpansionRaiseCancellableNativeEvents()
    {
        using var tui = new Tui();
        using var form = new Form();
        var tree = new TreeView { Size = new Size(280, 180) };
        TreeNode root = tree.Nodes.Add("Root");
        TreeNode child = root.Nodes.Add("Child");
        form.Controls.Add(tree);
        tui.Session.Show(form);
        var events = new List<string>();
        bool reject = true;
        tree.BeforeSelect += (_, e) => { events.Add("BeforeSelect"); e.Cancel = reject; };
        tree.AfterSelect += (_, _) => events.Add("AfterSelect");
        tree.SelectedNode = root;
        Assert.Null(tree.SelectedNode);
        reject = false;
        tree.SelectedNode = root;
        Assert.Same(root, tree.SelectedNode);
        Assert.Equal(new[] { "BeforeSelect", "BeforeSelect", "AfterSelect" }, events);
        tree.BeforeExpand += (_, e) => { events.Add("BeforeExpand"); e.Cancel = reject; };
        tree.AfterExpand += (_, _) => events.Add("AfterExpand");
        reject = true;
        root.Expand();
        Assert.False(root.IsExpanded);
        reject = false;
        root.Expand();
        Assert.True(root.IsExpanded);
        tree.Focus();
        tui.Terminal.Press(ConsoleKey.RightArrow);
        tui.Pump();
        Assert.Same(child, tree.SelectedNode);
        root.Collapse(true);
        Assert.Same(root, tree.SelectedNode);
        Assert.DoesNotContain(child, TreeViewPresenter.VisibleNodes(tree));
        Tui.AssertNoHandles(form);
    }

    [Fact]
    public void ListViewSelectionCollectionsEventsAndActivationUseActualItems()
    {
        using var tui = new Tui();
        using var form = new Form();
        var list = new ListView { View = View.Details, MultiSelect = false, Size = new Size(280, 180) };
        list.Columns.Add("Name", 140);
        list.Columns.Add("Size", 70);
        ListViewItem first = list.Items.Add(new ListViewItem(["First", "10"]));
        ListViewItem second = list.Items.Add(new ListViewItem(["Second", "20"]));
        form.Controls.Add(list);
        tui.Session.Show(form);
        int changes = 0, activated = 0;
        list.SelectedIndexChanged += (_, _) => changes++;
        list.ItemActivate += (_, _) => activated++;
        first.Selected = true;
        Assert.Same(first, Assert.Single(list.SelectedItems.Cast<ListViewItem>()));
        second.Selected = true;
        Assert.False(first.Selected);
        Assert.Equal(1, Assert.Single(list.SelectedIndices.Cast<int>()));
        Assert.Equal(3, changes);
        list.FocusedItem = second;
        list.Focus();
        tui.Terminal.Press(ConsoleKey.Enter);
        tui.Pump();
        Assert.Equal(1, activated);
        Assert.Contains("Second", tui.Screen);
        Assert.Contains("20", tui.Screen);
        Tui.AssertNoHandles(form);
    }

    [Fact]
    public void FileManagerUsesNativeControlsAndDpiAwareResizableLayout()
    {
        using var tui = new Tui();
        using var form = new RetroForms.FileManagerForm();
        tui.Session.Show(form);
        Assert.IsType<TreeView>(form.Controls.Find("DirectoryTree", true).Single());
        var list = Assert.IsType<ListView>(form.Controls.Find("Files", true).Single());
        Assert.Equal(View.Details, list.View);
        Assert.Equal(3, list.Columns.Count);
        Assert.Equal(AutoScaleMode.Dpi, form.AutoScaleMode);
        var split = Assert.IsType<SplitContainer>(form.Controls.Find("BrowserPanes", true).Single());
        Assert.True(split.Panel1.ClientSize.Width > 0);
        Assert.True(split.Panel2.ClientSize.Width > 0);
        Assert.True(form.Controls.Find("Drives", true).Single().Width > 0);
        Tui.AssertNoHandles(form);
    }
}
