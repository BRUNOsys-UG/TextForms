namespace RetroForms;

internal sealed class SolitaireForm : SampleForm
{
    private readonly SolitaireGame _game;
    private readonly Panel _board = new() { Dock = DockStyle.Fill, BackColor = Color.FromArgb(0, 100, 48) };
    private readonly Panel _cards;
    private readonly Button _stock;
    private readonly Button _waste;
    private readonly Button[] _foundations = new Button[4];
    private readonly Dictionary<CardPosition, Button> _cardButtons = new();
    private readonly ToolStripStatusLabel _status = new() { Spring = true, TextAlign = ContentAlignment.MiddleLeft };
    private readonly ToolStripMenuItem _undo;
    private CardPosition? _selected;
    private CardPosition? _cursor;
    private bool _rendering;
    private string _message = "Klick: Quelle, dann Ziel | F5: ziehen | F: Ablage | Strg+Z: zurueck";

    public SolitaireForm(SolitaireGame? gameModel = null) : base("Solitaer - Klondike", 672, 420)
    {
        _game = gameModel ?? new SolitaireGame();
        MinimumSize = new Size(600, 380);
        Controls.Add(_board);
        void Label(string text, int x, int y, int width)
            => _board.Controls.Add(new Label { Text = text, ForeColor = Color.White, BackColor = _board.BackColor, UseMnemonic = false, Location = new Point(x, y), Size = new Size(width, 20) });
        Label("Stapel", 8, 2, 84);
        Label("Offen", 100, 2, 84);
        _stock = SampleButtons.Create("", new Point(8, 24), 80);
        _stock.Name = "Stock";
        _stock.Click += (_, _) => Draw();
        _board.Controls.Add(_stock);
        _waste = SampleButtons.Create("", new Point(100, 24), 80);
        _waste.Name = "Waste";
        _waste.Click += (_, _) => Choose(new CardPosition(SolitairePile.Waste, 0));
        _board.Controls.Add(_waste);
        for (int i = 0; i < 4; i++)
        {
            int suit = i;
            Label("Ablage " + SuitText((CardSuit)i), 284 + i * 92, 2, 88);
            _foundations[i] = SampleButtons.Create("", new Point(284 + i * 92, 24), 80);
            _foundations[i].Name = "Foundation" + i;
            _foundations[i].Click += (_, _) => Choose(new CardPosition(SolitairePile.Foundation, suit));
            _board.Controls.Add(_foundations[i]);
        }
        for (int i = 0; i < 7; i++) Label((i + 1).ToString(), 8 + i * 92, 56, 80);
        _cards = new Panel { Name = "Tableau", Location = new Point(8, 76), Size = new Size(652, 298), Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right, BackColor = _board.BackColor };
        _board.Controls.Add(_cards);
        _cards.Resize += (_, _) => { if (!_rendering && _undo is not null) RenderCards(); };
        var strip = new StatusStrip { SizingGrip = true };
        strip.Items.Add(_status);
        Controls.Add(strip);
        var game = new ToolStripMenuItem("&Spiel");
        _undo = Command("&Rueckgaengig", Undo, Keys.Control | Keys.Z);
        game.DropDownItems.AddRange([
            Command("&Neu", () => { _game.NewGame(); _selected = null; _cursor = null; _message = "Neues Spiel: Asse zur Ablage, Spalten absteigend in wechselnden Farben."; RefreshBoard(); }, Keys.F2),
            Command("Karte &ziehen", Draw, Keys.F5), _undo,
            Command("Zur &Ablage", ToFoundation),
            Command("&Regeln...", () => MessageBox.Show(this,
                "Klondike: Spalten absteigend und abwechselnd rot/schwarz.\r\nLeere Spalten nehmen nur Koenige auf.\r\nAblagen: je eine Farbe, vom Ass bis zum Koenig.\r\n\r\nQuelle anklicken, dann Ziel. Enter waehlt die Karte.\r\n1-7: Spalte waehlen oder dorthin bewegen.\r\nF: gewaehlte Karte zur Ablage. F5: ziehen/recyceln.\r\nStrg+Z: rueckgaengig. Esc: Auswahl aufheben.", "Klondike - Regeln")),
            new ToolStripSeparator(), Command("&Beenden", Close, Keys.Alt | Keys.F4),
        ]);
        AddMenuBar(false, game);
        _board.BringToFront();
        ActiveControl = _stock;
        Shown += (_, _) => RefreshBoard();
        RefreshBoard();
    }

    private static string SuitText(CardSuit suit) => suit switch { CardSuit.Clubs => "♣", CardSuit.Diamonds => "♦", CardSuit.Hearts => "♥", _ => "♠" };
    private void Draw()
    {
        _selected = null;
        _message = _game.Draw() ? "Offene Karte waehlen, dann Zielspalte oder Ablage anklicken." : "Keine Karten mehr im Stapel.";
        RefreshBoard();
    }
    private void Undo()
    {
        _selected = null;
        _message = _game.Undo() ? "Letzter Zug zurueckgenommen." : "Kein Zug zum Zuruecknehmen.";
        RefreshBoard();
    }
    private void Choose(CardPosition position)
    {
        if (_selected is { } source)
        {
            if (source == position) { _selected = null; _message = "Auswahl aufgehoben."; }
            else if (_game.Move(source, position)) { _selected = null; _message = "Zug ausgefuehrt."; }
            else _message = "Ungueltiges Ziel: Farbe wechseln und eine Rangstufe absteigen; leere Spalte nur Koenig.";
        }
        else if (_game.CanSelect(position))
        {
            _selected = position;
            _message = "Quelle gewaehlt: Ziel anklicken oder 1-7 druecken; F fuer Ablage, Esc abbrechen.";
        }
        else _message = "Eine offene Karte oder eine gueltige offene Kartenfolge waehlen.";
        RefreshBoard();
    }
    private void ToFoundation()
    {
        if (_selected is not { } source) { _message = "Zuerst eine Karte waehlen."; RefreshBoard(); return; }
        if (_game.MoveToFoundation(source)) { _selected = null; _message = "Karte abgelegt."; }
        else _message = "Ablage: Ass zuerst, dann aufsteigend in derselben Farbe; nur einzelne Karten.";
        RefreshBoard();
    }
    private void StyleCard(Button button, PlayingCard? card, bool selected)
    {
        button.UseMnemonic = false;
        button.UseVisualStyleBackColor = false;
        button.Text = card is { } c ? c.FaceUp ? c.Caption : "##" : "leer";
        if (selected) button.Text = "[" + button.Text + "]";
        button.BackColor = selected ? Color.LightYellow : card is { FaceUp: false } ? Color.SteelBlue : card is null ? Color.SeaGreen : Color.White;
        button.ForeColor = card is { FaceUp: true, Red: true } ? Color.DarkRed : card is { FaceUp: false } || card is null ? Color.White : Color.Black;
    }
    private void RefreshBoard()
    {
        _stock.Text = _game.Stock.Count > 0 ? "## " + _game.Stock.Count : _game.Waste.Count > 0 ? "Neu ziehen" : "leer";
        _stock.UseMnemonic = false;
        _stock.BackColor = _game.Stock.Count > 0 ? Color.SteelBlue : SystemColors.Control;
        _stock.ForeColor = _game.Stock.Count > 0 ? Color.White : SystemColors.ControlText;
        StyleCard(_waste, _game.Waste.Count == 0 ? null : _game.Waste[^1], _selected?.Pile == SolitairePile.Waste);
        for (int i = 0; i < 4; i++)
        {
            StyleCard(_foundations[i], _game.Foundations[i].Count == 0 ? null : _game.Foundations[i][^1], _selected is { Pile: SolitairePile.Foundation } p && p.Index == i);
            if (_game.Foundations[i].Count == 0) _foundations[i].Text = "A" + SuitText((CardSuit)i);
        }
        _undo.Enabled = _game.CanUndo;
        _status.Text = _game.Won ? "Gewonnen! Alle 52 Karten liegen auf den Ablagen. F2: neues Spiel"
            : $"Zuege: {_game.Moves} | Ablage: {_game.Foundations.Sum(p => p.Count)}/52 | {_message}";
        RenderCards();
    }
    private void RenderCards()
    {
        if (_rendering) return;
        _rendering = true;
        bool restoreFocus = _cards.ContainsFocus;
        _cards.SuspendLayout();
        try
        {
            foreach (Control old in _cards.Controls.Cast<Control>().ToArray()) old.Dispose();
            _cardButtons.Clear();
            float scale = DeviceDpi / 96f;
            int pitch = Math.Max(1, _cards.ClientSize.Width / 7);
            int height = (int)Math.Round(28 * scale);
            for (int column = 0; column < 7; column++)
            {
                List<PlayingCard> pile = _game.Tableau[column];
                int step = Math.Min((int)Math.Round(15 * scale), Math.Max(1, (_cards.Height - height) / Math.Max(1, pile.Count - 1)));
                for (int row = 0; row < Math.Max(1, pile.Count); row++)
                {
                    var position = new CardPosition(SolitairePile.Tableau, column, pile.Count == 0 ? -1 : row);
                    PlayingCard? card = pile.Count == 0 ? null : pile[row];
                    Button button = SampleButtons.CreateCell(new Point(column * pitch, row * step), new Size(Math.Max(1, pitch - (int)Math.Round(10 * scale)), height));
                    button.Name = $"Card{column}_{row}";
                    button.Tag = position;
                    button.TabStop = row == pile.Count - 1 || pile.Count == 0;
                    button.TextAlign = ContentAlignment.TopLeft;
                    button.Click += (_, _) => Choose(position);
                    button.Enter += (_, _) => _cursor = position;
                    StyleCard(button, card, _selected == position);
                    button.AccessibleName = $"Spalte {column + 1}, Karte {row + 1}: {(card is { FaceUp: true } visible ? visible.Caption : card is null ? "leer" : "verdeckt")}";
                    _cards.Controls.Add(button);
                    button.BringToFront();
                    _cardButtons[position] = button;
                }
            }
            if (restoreFocus && _cursor is { } cursor && _cardButtons.TryGetValue(cursor, out Button? focused)) focused.Focus();
        }
        finally { _cards.ResumeLayout(); _rendering = false; }
    }
    private void FocusColumn(int column, int? row = null)
    {
        List<PlayingCard> pile = _game.Tableau[column];
        int first = pile.FindIndex(c => c.FaceUp);
        int target = pile.Count == 0 ? -1 : Math.Clamp(row ?? pile.Count - 1, Math.Max(0, first), pile.Count - 1);
        var position = new CardPosition(SolitairePile.Tableau, column, target);
        if (_cardButtons.TryGetValue(position, out Button? button)) button.Focus();
    }
    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (keyData == Keys.Escape) { _selected = null; _message = "Auswahl aufgehoben."; RefreshBoard(); return true; }
        if (keyData == Keys.F) { ToFoundation(); return true; }
        if (keyData >= Keys.D1 && keyData <= Keys.D7)
        {
            int column = keyData - Keys.D1;
            if (_selected is not null) Choose(new CardPosition(SolitairePile.Tableau, column, _game.Tableau[column].Count - 1));
            else FocusColumn(column);
            return true;
        }
        if (ActiveControl is Button { Tag: CardPosition { Pile: SolitairePile.Tableau } current })
        {
            if (keyData is Keys.Enter or Keys.Space) { Choose(current); return true; }
            if (keyData == Keys.Left) { FocusColumn(Math.Max(0, current.Index - 1), current.Card); return true; }
            if (keyData == Keys.Right) { FocusColumn(Math.Min(6, current.Index + 1), current.Card); return true; }
            if (keyData == Keys.Up) { FocusColumn(current.Index, current.Card - 1); return true; }
            if (keyData == Keys.Down) { FocusColumn(current.Index, current.Card + 1); return true; }
        }
        return base.ProcessCmdKey(ref msg, keyData);
    }
}
