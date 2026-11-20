using System.Text.Json;

namespace RetroForms;

internal sealed class CardfileForm : SampleForm
{
    internal sealed record Card(string Title, string Notes)
    {
        public override string ToString() => Title;
    }

    private readonly ListBox _cards = new() { Location = new Point(16, 64), Size = new Size(224, 304) };
    private readonly TextBox _title;
    private readonly TextBox _notes;
    private readonly Label _status;
    private readonly List<Card> _data = [];
    private bool _loading;
    private bool _dirty;
    private int _current = -1;

    public CardfileForm() : base("Cardfile")
    {
        AddButton("&Neue Karte", 16, 12, 144, AddCard);
        AddButton("&Loeschen", 176, 12, 120, DeleteCard);
        AddButton("&Speichern", 312, 12, 128, Save);
        Controls.Add(_cards);
        _title = AddText(256, 64, 446);
        _notes = AddText(256, 108, 446, 260, multiline: true);
        _notes.MaxLength = int.MaxValue;
        _status = AddLabel("", 16, 388, 686, 44);
        _cards.SelectedIndexChanged += (_, _) => SelectCard();
        _title.TextChanged += (_, _) => Edit();
        _notes.TextChanged += (_, _) => Edit();
        Load += (_, _) => TryFile(() =>
        {
            if (File.Exists(DataPath("cards.json")))
            {
                var cards = JsonSerializer.Deserialize<List<Card>>(File.ReadAllText(DataPath("cards.json"))) ?? [];
                if (cards.Any(c => c is null || c.Title is null || c.Notes is null)) throw new JsonException("Ungueltige Kartendatei.");
                _data.AddRange(cards);
            }
            RefreshList();
        });
        FormClosing += (_, e) => e.Cancel = _dirty && !ConfirmDiscard();
        RefreshList();
        var cardsMenu = new ToolStripMenuItem("&Karte");
        cardsMenu.DropDownItems.AddRange([
            Command("&Neue Karte", AddCard, Keys.Control | Keys.N),
            Command("&Loeschen", DeleteCard, Keys.Control | Keys.D),
        ]);
        AddMenuBar(true, FileMenu(Command("&Speichern", Save, Keys.Control | Keys.S)), cardsMenu);
    }

    private void AddCard()
    {
        _data.Add(new Card("Neue Karte", ""));
        _dirty = true;
        RefreshList(_data.Count - 1);
        _title.Focus();
    }

    private void DeleteCard()
    {
        if (_current < 0) return;
        _data.RemoveAt(_current);
        _dirty = true;
        RefreshList(Math.Min(_current, _data.Count - 1));
    }

    private void Edit()
    {
        if (_loading || _current < 0) return;
        _data[_current] = new Card(_title.Text, _notes.Text);
        _dirty = true;
        _loading = true;
        try { _cards.Items[_current] = _data[_current]; }
        finally { _loading = false; }
        UpdateStatus();
    }

    private void RefreshList(int selection = 0)
    {
        _loading = true;
        _cards.Items.Clear();
        _cards.Items.AddRange(_data.Cast<object>().ToArray());
        _cards.SelectedIndex = _data.Count == 0 ? -1 : selection;
        _loading = false;
        SelectCard();
    }

    private void SelectCard()
    {
        if (_loading) return;
        _current = _cards.SelectedIndex;
        _loading = true;
        _title.Text = _current < 0 ? "" : _data[_current].Title;
        _notes.Text = _current < 0 ? "" : _data[_current].Notes;
        _title.Enabled = _notes.Enabled = _current >= 0;
        _loading = false;
        UpdateStatus();
    }

    private void UpdateStatus() => _status.Text = $"{_data.Count} Karten {(_dirty ? "*" : "")} | {DataPath("cards.json")}";
    private void Save() => TryFile(() => { WriteFile(DataPath("cards.json"), JsonSerializer.Serialize(_data)); _dirty = false; UpdateStatus(); });
}
