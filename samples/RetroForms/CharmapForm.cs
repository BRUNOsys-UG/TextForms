namespace RetroForms;

internal sealed class CharmapForm : SampleForm
{
    private readonly ButtonGrid _grid;
    private readonly Label _description;
    private readonly Label _pageLabel;
    private readonly TextBox _selection;
    private readonly ComboBox _range;
    private int _page;
    private int _chosen;
    private int[] Characters => _range.SelectedIndex == 0 ? Enumerable.Range(32, 95).ToArray() : Enumerable.Range(160, 96).ToArray();

    public CharmapForm() : base("Character Map", 640, 381)
    {
        AddLabel("Zeichengruppe:", 16, 16, 128);
        _range = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Location = new Point(152, 12), Size = new Size(280, 28) };
        _range.Items.AddRange(["ASCII (U+0020 - U+007E)", "Latin-1 (U+00A0 - U+00FF)"]);
        _range.SelectedIndex = 0;
        Controls.Add(_range);
        AddButton("<", 16, 52, 64, () => ChangePage(-1));
        _pageLabel = AddLabel("", 96, 56, 280);
        AddButton(">", 384, 52, 64, () => ChangePage(1));
        _grid = new ButtonGrid(8, 4, new Size(76, 32)) { Location = new Point(16, 96), ActivateOnClick = false };
        Controls.Add(_grid);
        _description = AddLabel("", 16, 234, 608);
        AddButton("&Einfuegen", 16, 268, 144, AppendCharacter);
        AddLabel("Pfeile: Auswahl | Enter/Leertaste: einfuegen", 176, 272, 448);
        _selection = AddText(16, 310, 608);
        _selection.Name = "CollectedText";
        _selection.MaxLength = int.MaxValue;
        AddButton("&Leeren", 16, 342, 128, () => _selection.Clear());
        AddLabel("Tab verlaesst das Zeichenraster.", 160, 346, 448);
        _grid.SelectionChanged += index => { _chosen = _page * 32 + index; UpdateSelection(); };
        _grid.Activated += _ => AppendCharacter();
        _range.SelectedIndexChanged += (_, _) => { _page = 0; RefreshPage(); };
        RefreshPage();
        ActiveControl = _grid;
        var characters = new ToolStripMenuItem("&Zeichen");
        characters.DropDownItems.AddRange([
            Command("&Einfuegen", AppendCharacter, Keys.Control | Keys.I),
            Command("&Leeren", () => _selection.Clear(), Keys.Control | Keys.L),
            new ToolStripSeparator(),
            Command("&Vorige Seite", () => ChangePage(-1), Keys.Control | Keys.PageUp),
            Command("&Naechste Seite", () => ChangePage(1), Keys.Control | Keys.PageDown),
        ]);
        AddMenuBar(true, FileMenu(), characters);
    }

    private void ChangePage(int delta)
    {
        _page = Math.Clamp(_page + delta, 0, (Characters.Length - 1) / 32);
        RefreshPage();
        _grid.Select(0);
    }

    private void RefreshPage()
    {
        int[] chars = Characters;
        for (int i = 0; i < 32; i++)
        {
            int index = _page * 32 + i;
            _grid.SetCell(i, index < chars.Length ? chars[index] is 32 or 160 ? "Leer" : ((char)chars[index]).ToString() : "", Color.Navy, Color.White, index < chars.Length);
        }
        _chosen = _page * 32;
        _grid.Select(0, focus: false);
        _pageLabel.Text = $"Seite {_page + 1} von {(chars.Length + 31) / 32} | 32 Zeichen pro Seite";
        UpdateSelection();
    }

    private void UpdateSelection()
    {
        int character = Characters[_chosen];
        _description.Text = $"Auswahl: {(character is 32 or 160 ? "Leerzeichen" : ((char)character).ToString())}   U+{character:X4}   Dezimal: {character}";
    }

    private void AppendCharacter() => _selection.Text += ((char)Characters[_chosen]).ToString();
}


