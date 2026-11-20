namespace RetroForms;

internal sealed class NotepadForm : SampleForm
{
    private string? _fileName;
    private readonly TextBox _editor;
    private readonly ToolStripStatusLabel _status = new() { Spring = true, TextAlign = ContentAlignment.MiddleLeft };
    private bool _dirty;

    public NotepadForm() : base("Notepad", 672, 420)
    {
        _editor = new TextBox
        {
            Name = "Editor", Multiline = true, AcceptsReturn = true, AcceptsTab = true,
            ScrollBars = ScrollBars.Vertical, MaxLength = int.MaxValue, Dock = DockStyle.Fill,
            BackColor = Color.White, ForeColor = Color.Black, BorderStyle = BorderStyle.None,
        };
        Controls.Add(_editor);
        var status = new StatusStrip { SizingGrip = false };
        status.Items.Add(_status);
        Controls.Add(status);
        _editor.TextChanged += (_, _) => { _dirty = true; UpdateStatus(); };
        FormClosing += (_, e) => e.Cancel = !CanDiscard();
        var edit = new ToolStripMenuItem("&Bearbeiten");
        edit.DropDownItems.Add(Command("&Alles markieren", () => { _editor.Focus(); _editor.SelectAll(); }, Keys.Control | Keys.A));
        AddMenuBar(false, FileMenu(
            Command("&Neu", NewDocument, Keys.Control | Keys.N),
            Command("&Oeffnen...", Open, Keys.Control | Keys.O),
            Command("&Speichern", Save, Keys.Control | Keys.S),
            Command("Speichern &unter...", SaveAs, Keys.Control | Keys.Shift | Keys.S)), edit);
        // Fill is laid out after the docked menu and status bar.
        _editor.BringToFront();
        ActiveControl = _editor;
        UpdateStatus();
    }

    private void NewDocument()
    {
        if (!CanDiscard()) return;
        _editor.Clear();
        _fileName = null;
        _dirty = false;
        UpdateStatus();
    }

    private bool CanDiscard() => !_dirty || ConfirmDiscard();
    private void Open()
    {
        if (!CanDiscard()) return;
        using var dialog = new OpenFileDialog { Title = "Textdatei oeffnen", FileName = _fileName ?? "", Filter = "Textdateien (*.txt)|*.txt|Alle Dateien (*.*)|*.*" };
        if (dialog.ShowDialog(this) != DialogResult.OK) return;
        TryFile(() =>
        {
            string content = File.ReadAllText(dialog.FileName);
            _fileName = dialog.FileName;
            _editor.Text = content;
            _dirty = false;
            UpdateStatus();
        });
    }

    private void SaveAs()
    {
        using var dialog = new SaveFileDialog { Title = "Textdatei speichern", FileName = _fileName ?? "Unbenannt.txt", DefaultExt = "txt", Filter = "Textdateien (*.txt)|*.txt|Alle Dateien (*.*)|*.*" };
        if (dialog.ShowDialog(this) != DialogResult.OK) return;
        SaveTo(dialog.FileName);
    }

    private void Save()
    {
        if (_fileName is null) SaveAs();
        else SaveTo(_fileName);
    }

    private void SaveTo(string path) => TryFile(() =>
    {
        WriteFile(path, _editor.Text);
        _fileName = path;
        _dirty = false;
        UpdateStatus();
    });

    private void UpdateStatus()
    {
        Text = $"{(_dirty ? "* " : "")}{(_fileName is null ? "Unbenannt" : Path.GetFileName(_fileName))} - Notepad";
        _status.Text = $"{(_dirty ? "Geaendert | " : "")}{_editor.TextLength} Zeichen | {_editor.Lines.Length} Zeilen | Strg+S: speichern";
    }
}
