using RetroForms;
using Xunit;

namespace TextForms.Tests;

public sealed class RetroFileManagerTests : IDisposable
{
    private readonly string _directory = Path.Combine(Path.GetTempPath(), "TextForms-manager-" + Guid.NewGuid().ToString("N"));

    public RetroFileManagerTests()
    {
        Directory.CreateDirectory(Path.Combine(_directory, "child"));
        File.WriteAllText(Path.Combine(_directory, "alpha.txt"), "Textvorschau aus der Datei");
        File.WriteAllText(Path.Combine(_directory, "zeta.txt"), "z");
        File.WriteAllText(Path.Combine(_directory, "child", "inside.txt"), "child");
    }

    [Fact]
    public void FileManagerShowsDirectoryTreeFilesAndStatusInStandardTerminal()
    {
        using var tui = new Tui();
        using var form = new FileManagerForm(_directory);
        tui.Session.Show(form);
        tui.Pump();
        Assert.Contains("Verzeichnisse", tui.Screen);
        Assert.Contains("alpha.txt", tui.Screen);
        Assert.Contains("zeta.txt", tui.Screen);
        Assert.Contains("2 Dateien", tui.Screen);
        Assert.Contains("Hilfe", tui.Screen);
        Assert.Equal(2, Files(form).Items.Count);
        Assert.Contains(Tree(form).SelectedNode!.Nodes.Cast<TreeNode>(), n => n.Text == "child");
        Assert.DoesNotContain(form.Controls.OfType<TextBox>(), b => b.Multiline);
        Tui.AssertNoHandles(form);
    }

    [Fact]
    public void DirectorySelectionAndBackspaceNavigateBothPanes()
    {
        using var tui = new Tui();
        using var form = new FileManagerForm(_directory);
        tui.Session.Show(form);
        TreeView tree = Tree(form);
        tree.Focus();
        tree.SelectedNode = tree.SelectedNode!.Nodes.Cast<TreeNode>().Single(n => n.Text == "child");
        tui.Pump();
        Assert.Equal(Path.Combine(_directory, "child"), DirectoryPath(form).Text, ignoreCase: true);
        Assert.Contains("inside.txt", tui.Screen);
        Assert.Single(Files(form).Items.Cast<object>());
        tui.Terminal.Press(ConsoleKey.Backspace);
        tui.Pump();
        Assert.Equal(_directory, DirectoryPath(form).Text, ignoreCase: true);
        Assert.Equal(2, Files(form).Items.Count);
    }

    [Fact]
    public void DirectoryTreeCollapsesAndExpandsWithArrowKeys()
    {
        using var tui = new Tui();
        using var form = new FileManagerForm(_directory);
        tui.Session.Show(form);
        TreeView tree = Tree(form);
        tree.Focus();
        Assert.True(tree.SelectedNode!.IsExpanded);
        tui.Terminal.Press(ConsoleKey.LeftArrow);
        tui.Pump();
        Assert.False(tree.SelectedNode!.IsExpanded);
        Assert.DoesNotContain(TextForms.Presenters.TreeViewPresenter.VisibleNodes(tree), n => n.Text == "child");
        tui.Terminal.Press(ConsoleKey.RightArrow);
        tui.Pump();
        Assert.True(tree.SelectedNode!.IsExpanded);
        Assert.Contains(TextForms.Presenters.TreeViewPresenter.VisibleNodes(tree), n => n.Text == "child");
    }

    [Fact]
    public void MenusSwitchDetailsAndSortThroughKeyboardIncludingSubmenu()
    {
        using var tui = new Tui();
        using var form = new FileManagerForm(_directory);
        tui.Session.Show(form);
        Files(form).Focus();
        tui.Terminal.Press(ConsoleKey.F10);
        tui.Pump();
        Assert.Contains("Ordner wechseln", tui.Screen);
        tui.Terminal.Press(ConsoleKey.Escape).Press(ConsoleKey.A, ConsoleModifiers.Alt).Type("n");
        tui.Pump();
        Assert.Equal("alpha.txt", Files(form).Items[0].Text);
        tui.Terminal.Press(ConsoleKey.A, ConsoleModifiers.Alt).Type("sg");
        tui.Pump();
        Assert.Equal("zeta.txt", Files(form).Items[0].Text);
        Tui.AssertNoHandles(form);
    }

    [Fact]
    public void F3OpensSeparateTextPreviewAndEscapeReturnsToFiles()
    {
        using var tui = new Tui();
        using var form = new FileManagerForm(_directory);
        tui.Session.Show(form);
        Files(form).Items[0].Selected = true;
        Files(form).Focus();
        bool previewShown = false;
        // The queued work runs inside the modal preview's loop, before Escape closes it.
        _ = tui.Session.Post(() =>
        {
            Form preview = tui.Session.ActiveForm!;
            previewShown = preview.Text == "Vorschau - alpha.txt";
            Assert.Equal("Textvorschau aus der Datei", preview.Controls.OfType<TextBox>().Single().Text);
            Tui.AssertNoHandles(preview);
            return null;
        }, rethrowOnUiThread: true);
        tui.Terminal.Press(ConsoleKey.Escape);
        // Open directly from the menu to enter the modal loop before pumping queued work.
        ToolStripMenuItem open = form.MainMenuStrip!.Items.OfType<ToolStripMenuItem>().First().DropDownItems.OfType<ToolStripMenuItem>().First();
        open.PerformClick();
        Assert.True(previewShown);
        Assert.Same(form, tui.Session.ActiveForm);
        int shortcutInvocations = 0;
        open.Click += (_, _) => shortcutInvocations++;
        tui.Terminal.Press(ConsoleKey.F3).Press(ConsoleKey.Escape);
        tui.Pump();
        Assert.Equal(1, shortcutInvocations);
        Assert.Same(Files(form), tui.Session.FocusedControl);
    }

    private static TreeView Tree(Form form) => (TreeView)form.Controls.Find("DirectoryTree", true).Single();

    [Fact]
    public void ResizeAndTerminalMaximizeResizePanesAndPreserveDirectory()
    {
        using var tui = new Tui(new TextFormsOptions { Density = LayoutDensity.Compact });
        tui.Terminal.Size = new Size(140, 50);
        using var form = new FileManagerForm(_directory);
        tui.Session.Show(form);
        Size initialClient = form.ClientSize;
        Size initialTree = Tree(form).Size;
        Size initialFiles = Files(form).Size;
        int initialPathWidth = DirectoryPath(form).Width;
        form.ClientSize = new Size(initialClient.Width + 140, initialClient.Height + 90);
        tui.Pump();
        Assert.Equal(new Size(initialTree.Width, initialTree.Height + 90), Tree(form).Size);
        Assert.Equal(new Size(initialFiles.Width + 140, initialFiles.Height + 90), Files(form).Size);
        Assert.Equal(initialPathWidth + 140, DirectoryPath(form).Width);
        Assert.Equal(_directory, DirectoryPath(form).Text);
        Size beforeMaximize = Files(form).Size;
        tui.Terminal.Press(ConsoleKey.F10, ConsoleModifiers.Control);
        tui.Pump();
        Assert.True(Files(form).Width > beforeMaximize.Width);
        Assert.True(Files(form).Height > beforeMaximize.Height);
        tui.Terminal.Press(ConsoleKey.F10, ConsoleModifiers.Control);
        tui.Pump();
        Assert.Equal(beforeMaximize, Files(form).Size);
        Tui.AssertNoHandles(form);
    }
    private static ListView Files(Form form) => (ListView)form.Controls.Find("Files", true).Single();
    private static TextBox DirectoryPath(Form form) => (TextBox)form.Controls.Find("DirectoryPath", true).Single();

    public void Dispose()
    {
        File.Delete(Path.Combine(_directory, "alpha.txt"));
        File.Delete(Path.Combine(_directory, "zeta.txt"));
        File.Delete(Path.Combine(_directory, "child", "inside.txt"));
        Directory.Delete(Path.Combine(_directory, "child"));
        Directory.Delete(_directory);
    }
}

