namespace RetroForms;

internal sealed class Minefield
{
    internal const int Size = 9;
    internal const int MineCount = 10;
    private readonly bool[,] _mines = new bool[Size, Size];
    internal bool[,] Revealed { get; } = new bool[Size, Size];
    internal bool[,] Flags { get; } = new bool[Size, Size];
    private bool _started;
    internal bool Lost { get; private set; }
    internal bool Won => Revealed.Cast<bool>().Count(v => v) == Size * Size - MineCount && !Lost;
    internal int FlagCount => Flags.Cast<bool>().Count(v => v);

    internal IEnumerable<(int X, int Y)> Neighbors(int x, int y)
    {
        for (int yy = Math.Max(0, y - 1); yy <= Math.Min(Size - 1, y + 1); yy++)
            for (int xx = Math.Max(0, x - 1); xx <= Math.Min(Size - 1, x + 1); xx++)
                if (xx != x || yy != y) yield return (xx, yy);
    }

    internal bool IsMine(int x, int y) => _mines[x, y];
    internal int Adjacent(int x, int y) => Neighbors(x, y).Count(p => _mines[p.X, p.Y]);

    internal void ToggleFlag(int x, int y)
    {
        if (!Lost && !Won && !Revealed[x, y]) Flags[x, y] = !Flags[x, y];
    }

    internal void Reveal(int x, int y)
    {
        if (Lost || Won || Flags[x, y] || Revealed[x, y]) return;
        if (!_started)
        {
            // First click and its neighbors are always safe.
            var candidates = (from yy in Enumerable.Range(0, Size)
                              from xx in Enumerable.Range(0, Size)
                              where Math.Abs(xx - x) > 1 || Math.Abs(yy - y) > 1
                              select (X: xx, Y: yy)).ToArray();
            Random.Shared.Shuffle(candidates);
            foreach (var p in candidates.Take(MineCount)) _mines[p.X, p.Y] = true;
            _started = true;
        }
        if (_mines[x, y]) { Revealed[x, y] = true; Lost = true; return; }
        var pending = new Queue<(int X, int Y)>();
        pending.Enqueue((x, y));
        while (pending.TryDequeue(out var p))
        {
            if (Revealed[p.X, p.Y] || Flags[p.X, p.Y]) continue;
            Revealed[p.X, p.Y] = true;
            if (Adjacent(p.X, p.Y) == 0)
                foreach (var neighbor in Neighbors(p.X, p.Y)) pending.Enqueue(neighbor);
        }
    }
}

internal sealed class MinesweeperForm : SampleForm
{
    private Minefield _field = new();
    private readonly ButtonGrid _grid;
    private readonly Label _status;
    private readonly Label _position;

    public MinesweeperForm() : base("Minesweeper", 560, 396)
    {
        AddButton("&Neues Spiel", 16, 12, 160, () => { _field = new Minefield(); RefreshBoard(); _grid!.Select(0); });
        _status = AddLabel("", 192, 16, 352, 44);
        AddLabel("Pfeile: bewegen | Enter/Leertaste: aufdecken", 16, 48, 528);
        AddLabel("F oder Rechtsklick: Flagge setzen / entfernen", 16, 72, 528);
        for (int i = 0; i < 9; i++)
        {
            AddLabel(((char)('A' + i)).ToString(), 52 + i * 52, 96, 44);
            AddLabel((i + 1).ToString(), 16, 126 + i * 24, 24);
        }
        _grid = new ButtonGrid(9, 9, new Size(52, 24)) { Location = new Point(44, 120) };
        Controls.Add(_grid);
        _grid.Activated += index => { _field.Reveal(index % 9, index / 9); RefreshBoard(); };
        _grid.FlagRequested += index => { _field.ToggleFlag(index % 9, index / 9); RefreshBoard(); };
        _grid.SelectionChanged += _ => UpdatePosition();
        _position = AddLabel("", 16, 338, 528);
        AddLabel("? verdeckt | F Flagge | . frei | 1-8 Nachbarminen | * Mine", 16, 366, 528);
        RefreshBoard();
        ActiveControl = _grid;
        var game = new ToolStripMenuItem("&Spiel");
        game.DropDownItems.AddRange([
            Command("&Neu", () => { _field = new Minefield(); RefreshBoard(); _grid.Select(0); }, Keys.F2),
            new ToolStripSeparator(),
            Command("&Beenden", Close, Keys.Alt | Keys.F4),
        ]);
        AddMenuBar(true, game);
    }

    private void UpdatePosition()
    {
        int index = _grid.SelectedIndex, x = index % 9, y = index / 9;
        string state = _field.Lost && _field.IsMine(x, y) ? "Mine" : _field.Flags[x, y] ? "Flagge" : !_field.Revealed[x, y] ? "verdeckt" : _field.Adjacent(x, y) == 0 ? "frei" : $"{_field.Adjacent(x, y)} Nachbarminen";
        _position.Text = $"Auswahl: {(char)('A' + x)}{y + 1} - {state}";
    }

    private void RefreshBoard()
    {
        _status.Text = _field.Lost ? "Mine getroffen. Neues Spiel starten." : _field.Won ? "Gewonnen! Alle sicheren Felder offen." : $"10 Minen | {_field.FlagCount} Flaggen | erster Zug sicher";
        _status.ForeColor = _field.Lost ? Color.DarkRed : _field.Won ? Color.DarkGreen : Color.Navy;
        for (int y = 0; y < 9; y++)
            for (int x = 0; x < 9; x++)
            {
                bool mine = _field.Lost && _field.IsMine(x, y);
                bool flag = _field.Flags[x, y];
                bool open = _field.Revealed[x, y];
                int count = _field.Adjacent(x, y);
                string text = mine ? "*" : flag ? "F" : !open ? "?" : count == 0 ? "." : count.ToString();
                Color foreground = mine ? Color.White : flag ? Color.Black : !open ? Color.White : count switch
                {
                    1 => Color.Blue, 2 => Color.DarkGreen, 3 => Color.DarkRed,
                    4 => Color.Navy, 5 => Color.Maroon, 6 => Color.Teal, _ => Color.Black,
                };
                Color background = mine ? Color.DarkRed : flag ? Color.Gold : !open ? Color.SteelBlue : Color.WhiteSmoke;
                _grid.SetCell(y * 9 + x, text, foreground, background);
            }
        UpdatePosition();
    }
}


