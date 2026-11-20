namespace RetroForms;

internal sealed class FileManagerForm : SampleForm
{
    private sealed record DirectoryEntry(string Path, bool Loaded = false);
    private sealed record FileEntry(string Path, long Length, DateTime Modified);
    private enum FileSort { Name, Size, Date }
    private readonly ComboBox _drives;
    private readonly TextBox _path;
    private readonly TreeView _tree;
    private readonly ListView _files;
    private readonly SplitContainer _split;
    private readonly ToolStripStatusLabel _status = new() { Spring = true, TextAlign = ContentAlignment.MiddleLeft };
    private readonly ToolStripMenuItem _details;
    private readonly ToolStripMenuItem _names;
    private readonly ToolStripMenuItem[] _sortItems;
    private string _directory;
    private bool _updating;
    private FileSort _sort;

    public FileManagerForm(string? initialDirectory = null) : base("File Manager", 672, 420)
    {
        SuspendLayout();
        MinimumSize = new Size(500, 320);
        _directory = initialDirectory ?? Environment.CurrentDirectory;
        var header = new TableLayoutPanel
        {
            Dock = DockStyle.Top, Height = 88, Padding = new Padding(8, 4, 8, 4),
            ColumnCount = 3, RowCount = 2, TabIndex = 0,
        };
        header.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 80));
        header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        header.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 100));
        header.RowStyles.Add(new RowStyle(SizeType.Percent, 50));
        header.RowStyles.Add(new RowStyle(SizeType.Percent, 50));
        header.Controls.Add(new Label { Text = "Laufwerk:", AutoSize = true, Anchor = AnchorStyles.Left }, 0, 0);
        _drives = new ComboBox { Name = "Drives", DropDownStyle = ComboBoxStyle.DropDownList, Width = 128, MinimumSize = new Size(128, 0), Anchor = AnchorStyles.Left, TabIndex = 0 };
        _drives.Items.AddRange(Directory.GetLogicalDrives());
        header.Controls.Add(_drives, 1, 0);
        header.Controls.Add(new Label { Text = "Pfad:", AutoSize = true, Anchor = AnchorStyles.Left }, 0, 1);
        _path = new TextBox { Name = "DirectoryPath", Anchor = AnchorStyles.Left | AnchorStyles.Right, TabIndex = 1 };
        header.Controls.Add(_path, 1, 1);
        Button go = SampleButtons.Create("&Gehe zu", Point.Empty, 92);
        go.Anchor = AnchorStyles.Left;
        go.Click += (_, _) => Navigate(_path.Text);
        header.Controls.Add(go, 2, 1);
        Controls.Add(header);

        _split = new SplitContainer
        {
            Name = "BrowserPanes", Size = new Size(672, 300), Dock = DockStyle.Fill,
            SplitterWidth = 6, SplitterDistance = 220, FixedPanel = FixedPanel.Panel1,
            Panel1MinSize = 140, Panel2MinSize = 220, TabIndex = 1,
        };
        var directories = new GroupBox { Text = "Verzeichnisse", Dock = DockStyle.Fill, Padding = new Padding(6, 8, 6, 6) };
        var files = new GroupBox { Text = "Dateien", Dock = DockStyle.Fill, Padding = new Padding(6, 8, 6, 6) };
        _tree = new TreeView
        {
            Name = "DirectoryTree", Dock = DockStyle.Fill, HideSelection = false,
            ShowLines = true, ShowRootLines = true, ShowPlusMinus = true,
        };
        _files = new ListView
        {
            Name = "Files", Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true,
            HideSelection = false, MultiSelect = false, HeaderStyle = ColumnHeaderStyle.Clickable,
        };
        _files.Columns.Add("Name", 180);
        _files.Columns.Add("Bytes", 90, HorizontalAlignment.Right);
        _files.Columns.Add("Geaendert", 106);
        directories.Controls.Add(_tree);
        files.Controls.Add(_files);
        _split.Panel1.Controls.Add(directories);
        _split.Panel2.Controls.Add(files);
        Controls.Add(_split);
        var status = new StatusStrip { SizingGrip = true };
        status.Items.Add(_status);
        Controls.Add(status);

        _details = Command("&Details", () => SetDetails(true));
        _names = Command("Nur &Namen", () => SetDetails(false));
        var sort = new ToolStripMenuItem("&Sortieren nach");
        _sortItems = [Command("&Name", () => SetSort(FileSort.Name)), Command("&Groesse", () => SetSort(FileSort.Size)), Command("&Datum", () => SetSort(FileSort.Date))];
        sort.DropDownItems.AddRange(_sortItems);
        var view = new ToolStripMenuItem("&Ansicht");
        view.DropDownItems.AddRange([_details, _names, sort, new ToolStripSeparator(), Command("&Aktualisieren", RefreshDirectory, Keys.F5)]);
        var directory = new ToolStripMenuItem("&Verzeichnis");
        directory.DropDownItems.AddRange([
            Command("&Aufwaerts", ParentDirectory, Keys.Alt | Keys.Up),
            Command("&Erweitern", () => _tree.SelectedNode?.Expand()),
            Command("&Reduzieren", () => _tree.SelectedNode?.Collapse(true)),
        ]);
        AddMenuBar(false, FileMenu(Command("&Oeffnen / Vorschau", OpenSelection, Keys.F3), Command("&Ordner wechseln...", BrowseFolder, Keys.Control | Keys.O)), directory, view);
        // Dock Fill is processed after the menu, header and status strip.
        header.BringToFront();
        _split.BringToFront();
        _drives.SelectedIndexChanged += (_, _) => { if (!_updating && _drives.SelectedItem is string drive) Navigate(drive); };
        _tree.BeforeExpand += (_, e) => { if (e.Node is { } node) LoadChildren(node); };
        _tree.AfterSelect += (_, e) => { if (!_updating && e.Node?.Tag is DirectoryEntry entry) Navigate(entry.Path, expandCurrent: false); };
        _files.SelectedIndexChanged += (_, _) => { if (!_updating) UpdateStatus(); };
        _files.ItemActivate += (_, _) => OpenSelection();
        _files.ColumnClick += (_, e) => SetSort((FileSort)e.Column);
        _files.Resize += (_, _) => ResizeColumns();
        Load += (_, _) => Navigate(_directory);
        ActiveControl = _tree;
        ResumeLayout(true);
        ResizeColumns();
    }

    private void ResizeColumns()
    {
        if (_files.Columns.Count != 3) return;
        _files.Columns[1].Width = (int)Math.Round(90 * DeviceDpi / 96f);
        _files.Columns[2].Width = (int)Math.Round(106 * DeviceDpi / 96f);
        _files.Columns[0].Width = Math.Max(100, _files.ClientSize.Width - _files.Columns[1].Width - _files.Columns[2].Width - SystemInformation.VerticalScrollBarWidth - 6);
    }
    private void BrowseFolder()
    {
        using var dialog = new FolderBrowserDialog { Description = "Verzeichnis auswaehlen", SelectedPath = _directory };
        if (dialog.ShowDialog(this) == DialogResult.OK) Navigate(dialog.SelectedPath);
    }
    private void ParentDirectory() => Navigate(Directory.GetParent(_directory)?.FullName ?? _directory);
    private static TreeNode DirectoryNode(string path)
    {
        var node = new TreeNode(Path.GetFileName(Path.TrimEndingDirectorySeparator(path)) is { Length: > 0 } name ? name : path) { Tag = new DirectoryEntry(path) };
        node.Nodes.Add(new TreeNode()); // Lazy-load marker; a real TreeNode, never a displayed fake path.
        return node;
    }
    private void LoadChildren(TreeNode node)
    {
        if (node.Tag is not DirectoryEntry { Loaded: false } entry) return;
        try
        {
            string[] paths = Directory.GetDirectories(entry.Path).Order(StringComparer.CurrentCultureIgnoreCase).ToArray();
            node.Nodes.Clear();
            node.Nodes.AddRange(paths.Select(DirectoryNode).ToArray());
            node.Tag = entry with { Loaded = true };
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            node.Nodes.Clear();
            node.Tag = entry with { Loaded = true };
            _status.Text = ex.Message;
        }
    }
    private TreeNode EnsureDirectoryNode(string full)
    {
        string root = Path.GetPathRoot(full)!;
        if (_tree.Nodes.Count == 0 || _tree.Nodes[0].Tag is not DirectoryEntry entry || !StringComparer.OrdinalIgnoreCase.Equals(entry.Path, root))
        { _tree.Nodes.Clear(); _tree.Nodes.Add(DirectoryNode(root)); }
        TreeNode node = _tree.Nodes[0];
        string relative = Path.GetRelativePath(root, full);
        if (relative == ".") return node;
        foreach (string part in relative.Split(Path.DirectorySeparatorChar, StringSplitOptions.RemoveEmptyEntries))
        {
            LoadChildren(node);
            node.Expand();
            node = node.Nodes.Cast<TreeNode>().FirstOrDefault(n => string.Equals(n.Text, part, StringComparison.OrdinalIgnoreCase))
                ?? throw new DirectoryNotFoundException(full);
        }
        return node;
    }
    private void Navigate(string path, bool expandCurrent = true) => TryFile(() =>
    {
        string full = Path.TrimEndingDirectorySeparator(Path.GetFullPath(path, _directory));
        FileInfo[] infos = new DirectoryInfo(full).GetFiles();
        string? selectedPath = _files.SelectedItems.Count > 0 ? (_files.SelectedItems[0].Tag as FileEntry)?.Path : null;
        IEnumerable<FileInfo> sorted = _sort switch
        {
            FileSort.Size => infos.OrderBy(f => f.Length).ThenBy(f => f.Name, StringComparer.CurrentCultureIgnoreCase),
            FileSort.Date => infos.OrderByDescending(f => f.LastWriteTime).ThenBy(f => f.Name, StringComparer.CurrentCultureIgnoreCase),
            _ => infos.OrderBy(f => f.Name, StringComparer.CurrentCultureIgnoreCase),
        };
        var items = sorted.Select(f => new ListViewItem([f.Name, f.Length.ToString("N0"), f.LastWriteTime.ToString("dd.MM.yy")])
            { Tag = new FileEntry(f.FullName, f.Length, f.LastWriteTime) }).ToArray();
        _updating = true;
        try
        {
            TreeNode node = EnsureDirectoryNode(full);
            if (expandCurrent) node.Expand();
            _tree.SelectedNode = node;
            _directory = full;
            _path.Text = full;
            string root = Path.GetPathRoot(full)!;
            if (!_drives.Items.Contains(root)) _drives.Items.Add(root);
            _drives.SelectedItem = root;
            _files.BeginUpdate();
            try
            {
                _files.Items.Clear();
                _files.Items.AddRange(items);
                ListViewItem? selected = items.FirstOrDefault(i => i.Tag is FileEntry f && string.Equals(f.Path, selectedPath, StringComparison.OrdinalIgnoreCase));
                if (selected is not null) { selected.Selected = true; selected.Focused = true; }
            }
            finally { _files.EndUpdate(); }
            _details.Checked = _files.View == View.Details;
            _names.Checked = _files.View == View.List;
            for (int i = 0; i < _sortItems.Length; i++) _sortItems[i].Checked = i == (int)_sort;
        }
        finally { _updating = false; }
        UpdateStatus();
    });
    private void RefreshDirectory()
    {
        if (_tree.SelectedNode is { Tag: DirectoryEntry entry } node) { node.Tag = entry with { Loaded = false }; LoadChildren(node); }
        Navigate(_directory);
    }
    private void SetDetails(bool details) { _files.View = details ? View.Details : View.List; Navigate(_directory); }
    private void SetSort(FileSort sort) { _sort = sort; Navigate(_directory, expandCurrent: false); }
    private void UpdateStatus()
    {
        FileEntry[] files = _files.Items.Cast<ListViewItem>().Select(i => (FileEntry)i.Tag!).ToArray();
        _status.Text = _files.SelectedItems.Count > 0 && _files.SelectedItems[0].Tag is FileEntry entry
            ? $"{Path.GetFileName(entry.Path)} | {entry.Length:N0} Bytes | F3: Textvorschau"
            : $"{files.Length} Dateien | {files.Sum(f => (decimal)f.Length):N0} Bytes | F10: Menue | Tab: Bereich wechseln";
    }
    private void OpenSelection()
    {
        if (_tree.ContainsFocus) { if (_tree.SelectedNode?.Tag is DirectoryEntry directory) Navigate(directory.Path); return; }
        if (_files.SelectedItems.Count == 0 || _files.SelectedItems[0].Tag is not FileEntry entry) { _files.Focus(); return; }
        TryFile(() =>
        {
            using var reader = new StreamReader(entry.Path, detectEncodingFromByteOrderMarks: true);
            char[] buffer = new char[8192];
            int count = reader.ReadBlock(buffer, 0, buffer.Length);
            string text = buffer.AsSpan(0, count).Contains('\0') ? "Binaerdatei (keine Textvorschau)." : new string(buffer, 0, count);
            using var preview = new Form { Text = "Vorschau - " + Path.GetFileName(entry.Path), AutoScaleMode = AutoScaleMode.Dpi, AutoScaleDimensions = new SizeF(96, 96), ClientSize = new Size(600, 360), StartPosition = FormStartPosition.CenterParent };
            preview.Controls.Add(new TextBox { Name = "Preview", Text = text, ReadOnly = true, Multiline = true, ScrollBars = ScrollBars.Vertical, Dock = DockStyle.Fill });
            preview.KeyPreview = true;
            preview.KeyDown += (_, e) => { if (e.KeyCode == Keys.Escape) { preview.Close(); e.SuppressKeyPress = true; } };
            preview.ShowDialog(this);
        });
    }
    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (keyData == Keys.Enter && _path.Focused) { Navigate(_path.Text); return true; }
        if (keyData == Keys.Enter && _tree.ContainsFocus) { if (_tree.SelectedNode?.Tag is DirectoryEntry entry) Navigate(entry.Path); return true; }
        if (keyData == Keys.Back && (_tree.ContainsFocus || _files.ContainsFocus)) { ParentDirectory(); return true; }
        return base.ProcessCmdKey(ref msg, keyData);
    }
}
