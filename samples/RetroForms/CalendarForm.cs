using System.Globalization;
using System.Text.Json;

namespace RetroForms;

internal sealed class CalendarForm : SampleForm
{
    private DateTime _month = new(DateTime.Today.Year, DateTime.Today.Month, 1);
    private DateTime _selected = DateTime.Today;
    private Dictionary<string, string> _notes = [];
    private readonly Button[] _days = new Button[42];
    private readonly Label _heading;
    private readonly Label _date;
    private readonly TextBox _editor;
    private bool _loading;
    private bool _dirty;

    public CalendarForm() : base("Calendar", 720, 530)
    {
        AddButton("<", 16, 12, 64, () => MoveMonth(-1));
        _heading = AddLabel("", 96, 16, 344);
        AddButton(">", 456, 12, 64, () => MoveMonth(1));
        AddButton("&Heute", 536, 12, 80, () => { _selected = DateTime.Today; _month = new DateTime(_selected.Year, _selected.Month, 1); RefreshMonth(); SelectDay(_selected); });
        AddButton("&Speichern", 536, 396, 160, Save);
        string[] names = ["Mo", "Di", "Mi", "Do", "Fr", "Sa", "So"];
        for (int col = 0; col < 7; col++) AddLabel(names[col], 16 + col * 98, 56, 90);
        for (int i = 0; i < 42; i++)
        {
            int index = i;
            _days[i] = AddButton("", 16 + i % 7 * 98, 88 + i / 7 * 48, 90, () => SelectDay(_month.AddDays(index - Offset)));
        }
        _date = AddLabel("", 16, 396, 500);
        _editor = AddText(16, 436, 680, 76, multiline: true);
        _editor.TextChanged += (_, _) =>
        {
            if (_loading) return;
            string key = _selected.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            if (_editor.Text.Length == 0) _notes.Remove(key); else _notes[key] = _editor.Text;
            _dirty = true;
            RefreshMonth();
        };
        Load += (_, _) => TryFile(() =>
        {
            if (File.Exists(DataPath("calendar.json")))
                _notes = JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(DataPath("calendar.json"))) ?? [];
            RefreshMonth();
            SelectDay(_selected);
        });
        FormClosing += (_, e) => e.Cancel = _dirty && !ConfirmDiscard();
        RefreshMonth();
        SelectDay(_selected);
        var dates = new ToolStripMenuItem("&Datum");
        dates.DropDownItems.AddRange([
            Command("&Voriger Monat", () => MoveMonth(-1), Keys.Control | Keys.Left),
            Command("&Naechster Monat", () => MoveMonth(1), Keys.Control | Keys.Right),
            Command("&Heute", () => { _month = new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1); SelectDay(DateTime.Today); }, Keys.Control | Keys.T),
        ]);
        AddMenuBar(true, FileMenu(Command("&Speichern", Save, Keys.Control | Keys.S)), dates);
    }

    private int Offset => ((int)_month.DayOfWeek + 6) % 7;
    private void MoveMonth(int delta)
    {
        if (delta < 0 && _month.Year == 1 && _month.Month == 1 || delta > 0 && _month.Year == 9999 && _month.Month == 12) return;
        _month = _month.AddMonths(delta);
        SelectDay(_month);
        RefreshMonth();
    }

    private void RefreshMonth()
    {
        _heading.Text = _month.ToString("MMMM yyyy", CultureInfo.CurrentCulture) + (_dirty ? " *" : "");
        int count = DateTime.DaysInMonth(_month.Year, _month.Month);
        for (int i = 0; i < _days.Length; i++)
        {
            int day = i - Offset + 1;
            bool valid = day >= 1 && day <= count;
            _days[i].Enabled = valid;
            _days[i].Text = !valid ? "" : (day == _selected.Day && _selected.Month == _month.Month && _selected.Year == _month.Year ? $"[{day}]" : day.ToString(CultureInfo.InvariantCulture))
                + (_notes.ContainsKey(_month.AddDays(day - 1).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)) ? " *" : "");
        }
    }

    private void SelectDay(DateTime date)
    {
        _selected = date;
        _date.Text = date.ToString("D", CultureInfo.CurrentCulture);
        _loading = true;
        _editor.Text = _notes.GetValueOrDefault(date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), "");
        _loading = false;
        RefreshMonth();
    }

    private void Save() => TryFile(() => { WriteFile(DataPath("calendar.json"), JsonSerializer.Serialize(_notes)); _dirty = false; RefreshMonth(); });
}
