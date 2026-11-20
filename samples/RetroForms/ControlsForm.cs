using System.Data;

namespace RetroForms;

/// <summary>Ordinary WinForms controls, with one model and identical handlers in both modes.</summary>
internal sealed class ControlsForm : SampleForm
{
    private readonly DataTable _data = new("Artikel");
    private readonly ContextMenuStrip _context = new();
    private readonly DataGridView _grid;
    private readonly Bitmap _gridPreview = BitmapDemo.CreateTestImage();

    public ControlsForm() : base("Standardcontrols", 672, 420)
    {
        var tabs = new TabControl { Name = "ControlTabs", Dock = DockStyle.Fill };
        var values = new TabPage("Werte");
        var table = new TabPage("Tabelle");
        var nested = new TabPage("Verschachtelt");
        nested.Controls.Add(new NestedControlsDemo { Dock = DockStyle.Fill });
        var images = new TabPage("Bilder");
        images.Controls.Add(new BitmapDemo { Dock = DockStyle.Fill });
        var fonts = new TabPage("Schrift");
        fonts.Controls.Add(new FontDemo { Dock = DockStyle.Fill });
        tabs.TabPages.AddRange([values, table, nested, images, fonts]);
        Controls.Add(tabs);
        values.Controls.Add(new Label { Text = "Anzahl (0 - 1000)", Bounds = new Rectangle(16, 12, 240, 24) });
        var number = new NumericUpDown { Name = "Quantity", Minimum = 0, Maximum = 1000, DecimalPlaces = 0, Value = 5, Location = new Point(16, 40), Width = 220 };
        values.Controls.Add(number);
        values.Controls.Add(new Label { Text = "Datum (F4: Kalender)", Bounds = new Rectangle(16, 84, 260, 24) });
        var picker = new DateTimePicker { Name = "Date", Format = DateTimePickerFormat.Short, ShowCheckBox = true, Location = new Point(16, 112), Width = 240, Value = DateTime.Today };
        values.Controls.Add(picker);
        var calendar = new MonthCalendar { Name = "Calendar", Location = new Point(310, 12), MaxSelectionCount = 1, ShowWeekNumbers = true };
        calendar.SetDate(picker.Value);
        values.Controls.Add(calendar);
        values.Controls.Add(new Label { Text = "Regler (0 - 100)", Bounds = new Rectangle(16, 156, 240, 24) });
        var level = new TrackBar { Name = "Level", Location = new Point(16, 184), Width = 240, Minimum = 0, Maximum = 100, Value = 50, SmallChange = 1, LargeChange = 10, TickFrequency = 10 };
        values.Controls.Add(level);
        var summary = new Label { Name = "Summary", Bounds = new Rectangle(16, 244, 280, 80) };
        values.Controls.Add(summary);
        void UpdateSummary() => summary.Text = $"Anzahl: {number.Value:N0}\r\nDatum: {picker.Value:d}\r\nCheckbox: {(picker.Checked ? "aktiv" : "inaktiv")}\r\nRegler: {level.Value}";
        level.ValueChanged += (_, _) => UpdateSummary();
        number.ValueChanged += (_, _) => UpdateSummary();
        picker.ValueChanged += (_, _) => { calendar.SetDate(picker.Value); UpdateSummary(); };
        calendar.DateChanged += (_, _) => { picker.Value = calendar.SelectionStart; UpdateSummary(); };

        _data.Columns.Add("Artikel", typeof(string));
        _data.Columns.Add("Anzahl", typeof(int));
        _data.Columns.Add("Aktiv", typeof(bool));
        _data.Rows.Add("Notizbuecher", 12, true);
        _data.Rows.Add("Bleistifte", 24, true);
        _data.Rows.Add("Radiergummis", 8, false);
        _grid = new DataGridView
        {
            Name = "Articles", Dock = DockStyle.Fill, DataSource = _data,
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
            AllowUserToAddRows = false, MultiSelect = false,
        };
        _grid.Columns.Add(new DataGridViewImageColumn
        {
            Name = "Bild", HeaderText = "Bild", Image = _gridPreview,
            ImageLayout = DataGridViewImageCellLayout.Zoom,
            DefaultCellStyle = new DataGridViewCellStyle { NullValue = _gridPreview },
        });
        table.Controls.Add(_grid);
        void AddRow() { if (!_grid.EndEdit()) return; _data.Rows.Add("Neuer Artikel", (int)number.Value, true); tabs.SelectedTab = table; }
        void CopyRow()
        {
            if (!_grid.EndEdit() || _grid.CurrentRow?.DataBoundItem is not DataRowView row) return;
            _data.Rows.Add((object[])row.Row.ItemArray.Clone());
        }
        void DeleteRow() { if (_grid.EndEdit() && _grid.CurrentRow?.DataBoundItem is DataRowView row) row.Row.Delete(); }
        var copy = Command("Zeile &kopieren", CopyRow);
        var delete = Command("Zeile &entfernen", DeleteRow);
        _context.Items.AddRange([Command("&Bearbeiten", () => _grid.BeginEdit(true)), copy, delete]);
        _context.Opening += (_, _) => { copy.Enabled = delete.Enabled = _grid.CurrentRow is not null && !_grid.ReadOnly; };
        _grid.ContextMenuStrip = _context;
        var tools = new ToolStrip { Name = "Tools", Dock = DockStyle.Top, GripStyle = ToolStripGripStyle.Hidden, TabStop = true };
        tools.Items.Add(new ToolStripButton("&Neue Zeile", null, (_, _) => AddRow()));
        tools.Items.Add(new ToolStripButton("&Kopieren", null, (_, _) => CopyRow()));
        tools.Items.Add(new ToolStripSeparator());
        var readOnly = new ToolStripButton("&Schreibschutz") { CheckOnClick = true };
        readOnly.CheckedChanged += (_, _) => _grid.ReadOnly = readOnly.Checked;
        tools.Items.Add(readOnly);
        var view = new ToolStripDropDownButton("&Bereich");
        view.DropDownItems.Add("&Werte", null, (_, _) => tabs.SelectedTab = values);
        view.DropDownItems.Add("&Tabelle", null, (_, _) => tabs.SelectedTab = table);
        view.DropDownItems.Add("&Verschachtelt", null, (_, _) => tabs.SelectedTab = nested);
        view.DropDownItems.Add("&Bilder", null, (_, _) => tabs.SelectedTab = images);
        view.DropDownItems.Add("&Schrift", null, (_, _) => tabs.SelectedTab = fonts);
        tools.Items.Add(view);
        Controls.Add(tools);
        var status = new StatusStrip();
        status.Items.Add(new ToolStripStatusLabel("F2: Zelle bearbeiten | Enter: uebernehmen | Esc: abbrechen | Shift+F10: Kontextmenue"));
        Controls.Add(status);
        var menuView = new ToolStripMenuItem("&Ansicht");
        menuView.DropDownItems.AddRange([
            Command("&Werte", () => tabs.SelectedTab = values, Keys.Control | Keys.D1),
            Command("&Tabelle", () => tabs.SelectedTab = table, Keys.Control | Keys.D2),
            Command("&Verschachtelt", () => tabs.SelectedTab = nested, Keys.Control | Keys.D3),
            Command("&Bilder", () => tabs.SelectedTab = images, Keys.Control | Keys.D4),
            Command("&Schrift", () => tabs.SelectedTab = fonts, Keys.Control | Keys.D5),
        ]);
        AddMenuBar(false, FileMenu(Command("&Neue Zeile", AddRow, Keys.Control | Keys.N)), menuView);
        // Rows can be created by binding after the form has already been DPI-scaled.
        int previewHeight = (int)Math.Round(84 * DeviceDpi / 96f);
        _grid.RowTemplate.Height = previewHeight;
        foreach (DataGridViewRow row in _grid.Rows) row.Height = previewHeight;
        tools.BringToFront(); tabs.BringToFront();
        calendar.CalendarDimensions = new Size(1, 1);
        ActiveControl = tabs;
        UpdateSummary();
    }
    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing) { _context.Dispose(); _data.Dispose(); _gridPreview.Dispose(); }
    }
}
