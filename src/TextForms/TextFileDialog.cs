using System.ComponentModel;
using System.IO.Enumeration;
using System.Reflection;

namespace TextForms;

/// <summary>Filesystem dialogs built from the same handle-free controls as other terminal forms.</summary>
internal static class TextFileDialog
{
    internal static DialogResult Show(TerminalSession session, CommonDialog dialog)
    {
        using var form = new BrowserForm(dialog);
        return session.ShowDialog(form);
    }

    internal sealed class BrowserForm : Form
    {
        private sealed record Entry(string Path, bool Directory)
        {
            public override string ToString() => (Directory ? "[Ordner] " : "         ")
                + (System.IO.Path.GetFileName(Path) is { Length: > 0 } name ? name : Path);
        }

        private readonly FileDialog? _file;
        private readonly FolderBrowserDialog? _folder;
        private readonly TextBox _path;
        private readonly ListBox _entries;
        private readonly TextBox _name;
        private readonly ComboBox _filter;
        private readonly Label _status;
        private readonly string[] _patterns;
        private string _directory = Environment.CurrentDirectory;
        private bool _navigating;

        internal BrowserForm(CommonDialog dialog)
        {
            _file = dialog as FileDialog;
            _folder = dialog as FolderBrowserDialog;
            AutoScaleMode = AutoScaleMode.None;
            ClientSize = new Size(640, 420);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            StartPosition = FormStartPosition.CenterParent;
            MinimizeBox = MaximizeBox = false;
            Text = _file?.Title is { Length: > 0 } title ? title : _folder is not null ? "Ordner auswaehlen" : _file is SaveFileDialog ? "Speichern unter" : "Datei oeffnen";
            LabelAt(_folder?.Description is { Length: > 0 } description ? description : "Pfad eingeben oder Ordner aus der Liste oeffnen.", 12, 8, 612);
            _path = TextAt("Path", 12, 40, 456);
            ButtonAt("&Gehe zu", 480, 38, 144, () => Navigate(_path.Text));
            ButtonAt("&Aufwaerts", 12, 82, 128, () => Navigate(Directory.GetParent(_directory)?.FullName ?? _directory));
            ButtonAt("&Laufwerke", 156, 82, 128, ShowDrives);
            if (_folder?.ShowNewFolderButton == true)
                ButtonAt("&Neuer Ordner", 300, 82, 160, CreateFolder);
            _entries = new ListBox
            {
                Name = "Entries", Location = new Point(12, 126), Size = new Size(612, 156),
                SelectionMode = _file is OpenFileDialog { Multiselect: true } ? SelectionMode.MultiExtended : SelectionMode.One,
            };
            Controls.Add(_entries);
            LabelAt(_folder is null ? "Dateiname:" : "Neuer Ordnername:", 12, 292, 148);
            _name = TextAt("FileName", 168, 288, 456);
            _name.Enabled = _folder is null || _folder.ShowNewFolderButton;
            _filter = new ComboBox { Name = "Filter", DropDownStyle = ComboBoxStyle.DropDownList, Location = new Point(168, 324), Size = new Size(456, 28) };
            Controls.Add(_filter);
            string[] parts = (_file?.Filter is { Length: > 0 } filter ? filter : "Alle Dateien (*.*)|*.*").Split('|');
            _patterns = Enumerable.Range(0, parts.Length / 2).Select(i => parts[i * 2 + 1]).ToArray();
            _filter.Items.AddRange(Enumerable.Range(0, parts.Length / 2).Select(i => (object)parts[i * 2]).ToArray());
            _filter.SelectedIndex = Math.Clamp((_file?.FilterIndex ?? 1) - 1, 0, _patterns.Length - 1);
            _filter.Visible = _file is not null;
            _status = LabelAt("", 12, 360, 340, 48);
            Button accept = ButtonAt(_folder is not null ? "&Auswaehlen" : _file is SaveFileDialog ? "&Speichern" : "&Oeffnen", 360, 374, 128, Accept);
            Button cancel = ButtonAt("Abbrechen", 496, 374, 128, () => DialogResult = DialogResult.Cancel);
            CancelButton = cancel;
            AcceptButton = accept;
            _path.KeyDown += (_, e) => { if (e.KeyCode == Keys.Enter) { Navigate(_path.Text); e.SuppressKeyPress = true; } };
            _entries.DoubleClick += (_, _) => OpenEntry();
            _entries.KeyDown += (_, e) => { if (e.KeyCode == Keys.Enter) { OpenEntry(); e.SuppressKeyPress = true; } };
            // Enter in these controls must reach their handlers before the default button.
            _path.PreviewKeyDown += (_, e) => { if (e.KeyCode == Keys.Enter) e.IsInputKey = true; };
            _entries.PreviewKeyDown += (_, e) => { if (e.KeyCode == Keys.Enter) e.IsInputKey = true; };
            _entries.SelectedIndexChanged += (_, _) =>
            {
                if (!_navigating && _entries.SelectedItem is Entry { Directory: false } entry)
                    _name.Text = Path.GetFileName(entry.Path);
            };
            _filter.SelectedIndexChanged += (_, _) => Navigate(_directory);
            string initial = _folder?.SelectedPath ?? _file?.InitialDirectory ?? "";
            if (string.IsNullOrWhiteSpace(initial) && _folder is not null)
                initial = Environment.GetFolderPath(_folder.RootFolder);
            if (_file is not null && !string.IsNullOrWhiteSpace(_file.FileName))
            {
                _name.Text = Path.GetFileName(_file.FileName);
                if (Path.IsPathRooted(_file.FileName)) initial = Path.GetDirectoryName(_file.FileName) ?? initial;
            }
            Navigate(Directory.Exists(initial) ? initial : Environment.CurrentDirectory);
            ActiveControl = _file is null ? _entries : _name;
            _name.SelectAll();
        }

        private Label LabelAt(string text, int x, int y, int width, int height = 24)
        {
            var label = new Label { Text = text, UseMnemonic = false, Location = new Point(x, y), Size = new Size(width, height) };
            Controls.Add(label);
            return label;
        }

        private TextBox TextAt(string name, int x, int y, int width)
        {
            var box = new TextBox { Name = name, Location = new Point(x, y), Size = new Size(width, 28) };
            Controls.Add(box);
            return box;
        }

        private Button ButtonAt(string text, int x, int y, int width, Action action)
        {
            var button = new Button { Text = text, Location = new Point(x, y), Size = new Size(width, 28) };
            button.Click += (_, _) => Guard(action);
            Controls.Add(button);
            return button;
        }

        private void Guard(Action action)
        {
            try { action(); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
            { _status.Text = e.Message; }
        }

        private void Navigate(string path) => Guard(() =>
        {
            string full = Path.GetFullPath(path, _directory);
            Entry[] entries = Directory.EnumerateDirectories(full).Order(StringComparer.CurrentCultureIgnoreCase).Select(p => new Entry(p, true))
                .Concat(_file is null ? [] : Directory.EnumerateFiles(full).Where(MatchesFilter).Order(StringComparer.CurrentCultureIgnoreCase).Select(p => new Entry(p, false))).ToArray();
            _navigating = true;
            try
            {
                _directory = full;
                _path.Text = full;
                _entries.Items.Clear();
                _entries.Items.AddRange(entries);
                _status.Text = $"{entries.Length} Eintraege. Enter: oeffnen.";
            }
            finally { _navigating = false; }
        });

        private bool MatchesFilter(string path) => _patterns[Math.Max(0, _filter.SelectedIndex)].Split(';')
            .Any(pattern => FileSystemName.MatchesWin32Expression(pattern.Trim(), Path.GetFileName(path), ignoreCase: true));

        private void ShowDrives()
        {
            _entries.Items.Clear();
            _entries.Items.AddRange(Directory.GetLogicalDrives().Select(p => new Entry(p, true)).ToArray());
            _status.Text = "Laufwerk waehlen, dann Enter.";
            _entries.Focus();
        }

        private void OpenEntry()
        {
            if (_entries.SelectedItem is Entry { Directory: true } entry) Navigate(entry.Path);
            else if (_file is not null) Accept();
        }

        private void CreateFolder()
        {
            string name = _name.Text.Trim();
            if (name.Length == 0 || name is "." or ".." || name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
            { _status.Text = "Bitte einen gueltigen neuen Ordnernamen eingeben."; return; }
            string path = Path.Combine(_directory, name);
            Directory.CreateDirectory(path);
            Navigate(path);
            _name.Clear();
        }

        private void Accept() => Guard(() =>
        {
            if (_folder is not null)
            {
                string selected = _entries.SelectedItem is Entry { Directory: true } entry ? entry.Path : _directory;
                if (!Directory.Exists(selected)) { _status.Text = "Der Ordner existiert nicht."; return; }
                _folder.SelectedPath = selected;
                DialogResult = DialogResult.OK;
                return;
            }
            if (_file is null) return;
            string typed = _name.Text.Trim();
            if (typed.Length == 0) { _status.Text = "Bitte einen Dateinamen eingeben."; return; }
            string path = Path.GetFullPath(typed, _directory);
            if (Directory.Exists(path)) { Navigate(path); _name.Clear(); return; }
            string extension = _file.DefaultExt;
            if (extension.Length == 0)
                extension = _patterns[_filter.SelectedIndex].Split(';').FirstOrDefault(p => p.StartsWith("*.", StringComparison.Ordinal) && !p[2..].Contains('*') && !p[2..].Contains('?'))?[2..] ?? "";
            if (_file.AddExtension && !Path.HasExtension(path) && extension.Length > 0)
            {
                string extended = Path.ChangeExtension(path, extension);
                if (_file is SaveFileDialog || File.Exists(extended)) path = extended;
            }
            string[] paths = _file is OpenFileDialog { Multiselect: true } && _entries.SelectedItems.Count > 1
                ? _entries.SelectedItems.Cast<Entry>().Where(e => !e.Directory).Select(e => e.Path).ToArray() : [path];
            if (paths.Length == 0) { _status.Text = "Bitte Dateien auswaehlen."; return; }
            if (_file.ValidateNames && paths.Any(p => Path.GetFileName(p).Length == 0
                || p[(Path.GetPathRoot(p)?.Length ?? 0)..].Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
                    .Any(part => part.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)))
            { _status.Text = "Der Dateiname enthaelt ungueltige Zeichen."; return; }
            if (_file.CheckPathExists && paths.Any(p => !Directory.Exists(Path.GetDirectoryName(p))))
            { _status.Text = "Der Zielordner existiert nicht."; return; }
            if (_file.CheckFileExists && paths.Any(p => !File.Exists(p)))
            { _status.Text = "Die Datei existiert nicht."; return; }
            if (_file is SaveFileDialog { OverwritePrompt: true } && File.Exists(path)
                && MessageBox.Show(this, "Vorhandene Datei ersetzen?", Text, MessageBoxButtons.YesNo) != DialogResult.Yes) return;
            if (_file is SaveFileDialog { CreatePrompt: true } && !File.Exists(path)
                && MessageBox.Show(this, "Neue Datei anlegen?", Text, MessageBoxButtons.YesNo) != DialogResult.Yes) return;
            // FileNames has no public setter. Keep the native dialog's managed result model,
            // including multi-selection, and raise its cancellable FileOk event before closing.
            FieldInfo names = typeof(FileDialog).GetField("_fileNames", BindingFlags.Instance | BindingFlags.NonPublic)
                ?? throw new PlatformNotSupportedException("FileDialog._fileNames is unavailable on this runtime.");
            object? previous = names.GetValue(_file);
            int previousFilter = _file.FilterIndex;
            names.SetValue(_file, paths);
            _file.FilterIndex = _filter.SelectedIndex + 1;
            var args = new CancelEventArgs();
            try
            {
                typeof(FileDialog).GetMethod("OnFileOk", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(_file, [args]);
            }
            catch (TargetInvocationException e) when (e.InnerException is not null)
            {
                names.SetValue(_file, previous);
                _file.FilterIndex = previousFilter;
                System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(e.InnerException).Throw();
                throw;
            }
            if (args.Cancel)
            {
                names.SetValue(_file, previous);
                _file.FilterIndex = previousFilter;
                _status.Text = "Die Anwendung hat die Auswahl abgelehnt.";
                return;
            }
            DialogResult = DialogResult.OK;
        });

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData == Keys.Enter && (_path.Focused || _entries.Focused))
            {
                Guard(() => { if (_path.Focused) Navigate(_path.Text); else OpenEntry(); });
                return true;
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }
    }
}
