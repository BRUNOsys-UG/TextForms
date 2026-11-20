namespace RetroForms;

/// <summary>Standard buttons with one Tab stop and directional navigation in GUI and TUI.</summary>
internal sealed class ButtonGrid : UserControl
{
    private readonly int _columns;
    private readonly Button[] _buttons;
    private readonly string[] _captions;
    internal int SelectedIndex { get; private set; }
    internal event Action<int>? SelectionChanged;
    internal event Action<int>? Activated;
    internal event Action<int>? FlagRequested;
    internal bool ActivateOnClick { get; set; } = true;

    internal ButtonGrid(int columns, int rows, Size cell)
    {
        _columns = columns;
        TabStop = false;
        AutoScaleMode = AutoScaleMode.Inherit;
        Size = new Size(columns * cell.Width, rows * cell.Height);
        _buttons = new Button[columns * rows];
        _captions = Enumerable.Repeat("", _buttons.Length).ToArray();
        for (int i = 0; i < _buttons.Length; i++)
        {
            int index = i;
            Button button = SampleButtons.CreateCell(
                new Point(i % columns * cell.Width, i / columns * cell.Height),
                new Size(cell.Width - 4, cell.Height - 4));
            button.TabStop = i == 0;
            button.Enter += (_, _) => Select(index, focus: false);
            button.Click += (_, _) => { Select(index, focus: false); if (ActivateOnClick) Activated?.Invoke(index); };
            button.MouseClick += (_, e) => { if (e.Button == MouseButtons.Right) { Select(index); FlagRequested?.Invoke(index); } };
            Controls.Add(button);
            _buttons[i] = button;
        }
    }

    internal void SetCell(int index, string text, Color foreground, Color background, bool visible = true)
    {
        Button button = _buttons[index];
        _captions[index] = text;
        button.Text = index == SelectedIndex ? $"[{text}]" : text;
        button.ForeColor = foreground;
        button.BackColor = background;
        button.Visible = visible;
        button.AccessibleName = $"Zeile {index / _columns + 1}, Spalte {index % _columns + 1}: {text}";
    }

    internal void Select(int index, bool focus = true)
    {
        if ((uint)index >= _buttons.Length || !_buttons[index].Visible) return;
        _buttons[SelectedIndex].TabStop = false;
        _buttons[SelectedIndex].Text = _captions[SelectedIndex];
        SelectedIndex = index;
        _buttons[index].TabStop = true;
        _buttons[index].Text = $"[{_captions[index]}]";
        if (focus) _buttons[index].Focus();
        SelectionChanged?.Invoke(index);
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        int x = SelectedIndex % _columns, y = SelectedIndex / _columns;
        int target = keyData switch
        {
            Keys.Left => y * _columns + Math.Max(0, x - 1),
            Keys.Right => y * _columns + Math.Min(_columns - 1, x + 1),
            Keys.Up => Math.Max(0, y - 1) * _columns + x,
            Keys.Down => Math.Min(_buttons.Length / _columns - 1, y + 1) * _columns + x,
            Keys.Home => y * _columns,
            Keys.End => Math.Min((y + 1) * _columns, _buttons.Length) - 1,
            _ => -1,
        };
        if (target >= 0) { Select(target); return true; }
        if (keyData is Keys.Enter or Keys.Space) { Activated?.Invoke(SelectedIndex); return true; }
        if (keyData == Keys.F) { FlagRequested?.Invoke(SelectedIndex); return true; }
        return base.ProcessCmdKey(ref msg, keyData);
    }
}
