using Xunit;

namespace TextForms.Tests;

public sealed class FileDialogTests : IDisposable
{
    private readonly string _directory = Path.Combine(Path.GetTempPath(), "TextForms-dialog-" + Guid.NewGuid().ToString("N"));

    public FileDialogTests()
    {
        Directory.CreateDirectory(_directory);
        File.WriteAllText(Path.Combine(_directory, "first.txt"), "first");
        File.WriteAllText(Path.Combine(_directory, "second.txt"), "second");
        File.WriteAllText(Path.Combine(_directory, "other.csv"), "other");
        Directory.CreateDirectory(Path.Combine(_directory, "child"));
    }

    [Fact]
    public void OpenFileDialogUsesTerminalAndRaisesFileOk()
    {
        using var tui = new Tui();
        using var owner = new Form();
        tui.Session.Show(owner);
        using var dialog = new OpenFileDialog { InitialDirectory = _directory, Filter = "Text|*.txt|All|*.*" };
        int accepted = 0;
        dialog.FileOk += (_, _) =>
        {
            accepted++;
            Tui.AssertNoHandles(tui.Session.ActiveForm!);
            Assert.Equal(Path.Combine(_directory, "first.txt"), dialog.FileName);
        };
        tui.Terminal.Type("first.txt").Press(ConsoleKey.Enter);
        Assert.Equal(DialogResult.OK, dialog.ShowDialog(owner));
        Assert.Equal(1, accepted);
        Assert.Same(owner, tui.Session.ActiveForm);
        Tui.AssertNoHandles(owner);
    }

    [Fact]
    public void CancelPreservesFileNameAndDoesNotRaiseFileOk()
    {
        using var tui = new Tui();
        using var dialog = new OpenFileDialog { InitialDirectory = _directory, FileName = "original.txt" };
        dialog.FileOk += (_, _) => throw new InvalidOperationException("Unexpected FileOk");
        tui.Terminal.Type("changed.txt").Press(ConsoleKey.Escape);
        Assert.Equal(DialogResult.Cancel, dialog.ShowDialog());
        Assert.Equal("original.txt", dialog.FileName);
    }

    [Fact]
    public void FileOkCanRejectSelectionWithoutClosing()
    {
        using var tui = new Tui();
        using var dialog = new OpenFileDialog { InitialDirectory = _directory };
        dialog.FileOk += (_, e) => e.Cancel = true;
        tui.Terminal.Type("first.txt").Press(ConsoleKey.Enter).Press(ConsoleKey.Escape);
        Assert.Equal(DialogResult.Cancel, dialog.ShowDialog());
        Assert.Equal("", dialog.FileName);
    }

    [Fact]
    public void MissingFileRemainsOpenUntilCancelled()
    {
        using var tui = new Tui();
        using var dialog = new OpenFileDialog { InitialDirectory = _directory };
        tui.Terminal.Type("missing.txt").Press(ConsoleKey.Enter).Press(ConsoleKey.Escape);
        Assert.Equal(DialogResult.Cancel, dialog.ShowDialog());
        Assert.Equal("", dialog.FileName);
    }

    [Fact]
    public void SaveAddsDefaultExtensionWithoutWritingFile()
    {
        using var tui = new Tui();
        using var dialog = new SaveFileDialog { InitialDirectory = _directory, DefaultExt = "txt", Filter = "Text|*.txt" };
        tui.Terminal.Type("new").Press(ConsoleKey.Enter);
        Assert.Equal(DialogResult.OK, dialog.ShowDialog());
        Assert.Equal(Path.Combine(_directory, "new.txt"), dialog.FileName);
        Assert.False(File.Exists(dialog.FileName));
    }

    [Fact]
    public void FolderBrowserCanSelectInitialDirectoryOrCancel()
    {
        using var tui = new Tui();
        using var dialog = new FolderBrowserDialog { SelectedPath = _directory };
        // Select the explicit accept button: Enter on the list opens a directory.
        Task<object?> accept = tui.Session.Post(() =>
        {
            Form form = tui.Session.ActiveForm!;
            Tui.AssertNoHandles(form);
            form.Controls.OfType<Button>().Single(b => b.Text == "&Auswaehlen").PerformClick();
            return null;
        }, rethrowOnUiThread: true);
        Assert.Equal(DialogResult.OK, dialog.ShowDialog());
        Assert.True(accept.IsCompletedSuccessfully);
        Assert.Equal(_directory, dialog.SelectedPath);
        tui.Terminal.Press(ConsoleKey.Escape);
        Assert.Equal(DialogResult.Cancel, dialog.ShowDialog());
        Assert.Equal(_directory, dialog.SelectedPath);
    }

    [Fact]
    public void FilterAndMultiselectReturnAllSelectedFiles()
    {
        using var tui = new Tui();
        using var dialog = new OpenFileDialog { InitialDirectory = _directory, Filter = "Text|*.txt", Multiselect = true };
        Task<object?> select = tui.Session.Post(() =>
        {
            Form form = tui.Session.ActiveForm!;
            var list = (ListBox)form.Controls.Find("Entries", false).Single();
            Assert.Equal(3, list.Items.Count); // child directory and two matching files
            list.SetSelected(1, true);
            list.SetSelected(2, true);
            form.Controls.OfType<Button>().Single(b => b.Text == "&Oeffnen").PerformClick();
            return null;
        }, rethrowOnUiThread: true);
        Assert.Equal(DialogResult.OK, dialog.ShowDialog());
        Assert.True(select.IsCompletedSuccessfully);
        Assert.Equal(new[] { Path.Combine(_directory, "first.txt"), Path.Combine(_directory, "second.txt") }, dialog.FileNames);
    }

    [Fact]
    public void PathEnterNavigatesAndFolderSelectionReturnsChild()
    {
        using var tui = new Tui();
        using var dialog = new FolderBrowserDialog { SelectedPath = Path.Combine(_directory, "child") };
        using var form = new TextFileDialog.BrowserForm(dialog);
        tui.Session.Show(form);
        var path = (TextBox)form.Controls.Find("Path", false).Single();
        path.Text = _directory;
        path.Focus();
        tui.Terminal.Press(ConsoleKey.Enter);
        tui.Pump();
        var list = (ListBox)form.Controls.Find("Entries", false).Single();
        Assert.Single(list.Items.Cast<object>());
        list.SelectedIndex = 0;
        form.Controls.OfType<Button>().Single(b => b.Text == "&Auswaehlen").PerformClick();
        Assert.Equal(DialogResult.OK, form.DialogResult);
        Assert.Equal(Path.Combine(_directory, "child"), dialog.SelectedPath);
    }
    public void Dispose()
    {
        // Remove only the exact files/directories this fixture created.
        foreach (string name in new[] { "first.txt", "second.txt", "other.csv" }) File.Delete(Path.Combine(_directory, name));
        Directory.Delete(Path.Combine(_directory, "child"));
        Directory.Delete(_directory);
    }
}

