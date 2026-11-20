using TextForms.Terminal;

namespace TextForms.Presenters;

/// <summary>One row of a <see cref="PopupList"/>.</summary>
internal sealed record PopupItem(
    string Text,
    string Shortcut = "",
    bool Enabled = true,
    bool Checked = false,
    bool HasSubmenu = false,
    object? Tag = null)
{
    public static PopupItem Separator { get; } = new(string.Empty, Enabled: false) { IsSeparator = true };

    public bool IsSeparator { get; private init; }
}

internal enum PopupPlacement
{
    /// <summary>Below the anchor, or above it if there is no room.</summary>
    Below,

    /// <summary>To the right of the anchor, as a submenu opens.</summary>
    Right,
}

/// <summary>
/// A bordered list that floats above the windows: the drop-down of a combo box, a menu,
/// the control menu of a window. It only knows how to show items and move the selection;
/// what choosing an item means is up to the <see cref="Popup"/> that owns it.
/// </summary>
internal sealed class PopupList
{
    private readonly Rectangle _anchor;
    private readonly PopupPlacement _placement;
    private readonly int _minWidth;
    private readonly int _maxRows;
    private readonly bool _useMnemonics;
    private readonly bool _checkColumn;
    private int _top;
    private int _rows = 1;
    private bool _revealSelection = true;

    public PopupList(
        IReadOnlyList<PopupItem> items,
        Rectangle anchor,
        int selected = -1,
        PopupPlacement placement = PopupPlacement.Below,
        int minWidth = 0,
        int maxRows = 0,
        bool useMnemonics = false,
        bool checkColumn = false)
    {
        Items = items;
        _anchor = anchor;
        _placement = placement;
        _minWidth = minWidth;
        _maxRows = maxRows;
        _useMnemonics = useMnemonics;
        _checkColumn = checkColumn;
        Selected = selected >= 0 && selected < items.Count && items[selected].Enabled
            ? selected
            : FindEnabled(0, 1);
    }

    public IReadOnlyList<PopupItem> Items { get; }

    public int Selected { get; private set; }

    /// <summary>Position and size on the virtual screen, as of the last paint.</summary>
    public Rectangle Bounds { get; private set; }

    public void Move(int direction)
    {
        if (Items.Count == 0)
        {
            return;
        }

        int start = Selected < 0 ? (direction > 0 ? -1 : 0) : Selected;
        for (int step = 1; step <= Items.Count; step++)
        {
            int index = ((start + direction * step) % Items.Count + Items.Count) % Items.Count;
            if (Items[index].Enabled)
            {
                Selected = index;
                _revealSelection = true;
                return;
            }
        }
    }

    public void MoveToEdge(bool last)
    {
        int index = last ? FindEnabled(Items.Count - 1, -1) : FindEnabled(0, 1);
        if (index >= 0)
        {
            Selected = index;
            _revealSelection = true;
        }
    }

    public void MovePage(int direction)
    {
        int target = Math.Clamp((Selected < 0 ? 0 : Selected) + direction * Math.Max(1, _rows - 1), 0, Items.Count - 1);
        int index = FindEnabled(target, direction);
        if (index < 0)
        {
            index = FindEnabled(target, -direction);
        }

        if (index >= 0)
        {
            Selected = index;
            _revealSelection = true;
        }
    }

    public bool Select(int index)
    {
        if (index < 0 || index >= Items.Count || !Items[index].Enabled)
        {
            return false;
        }

        Selected = index;
        _revealSelection = true;
        return true;
    }

    public void Scroll(int rows)
    {
        _top = Math.Clamp(_top + rows, 0, Math.Max(0, Items.Count - _rows));
        _revealSelection = false;
    }

    public bool HandleScrollClick(Point position)
    {
        if (position.X != Bounds.Right - 1) return false;
        if (_top > 0 && position.Y == Bounds.Top + 1) { Scroll(-1); return true; }
        if (_top + _rows < Items.Count && position.Y == Bounds.Bottom - 2) { Scroll(1); return true; }
        return false;
    }

    /// <summary>The enabled item whose access key is <paramref name="character"/>, or -1.</summary>
    public int FindMnemonic(char character)
    {
        for (int i = 0; i < Items.Count; i++)
        {
            if (Items[i].Enabled && Control.IsMnemonic(character, Items[i].Text))
            {
                return i;
            }
        }

        return -1;
    }

    /// <summary>The next enabled item after the selection that starts with <paramref name="character"/>, or -1.</summary>
    public int FindPrefix(char character)
    {
        for (int step = 1; step <= Items.Count; step++)
        {
            int index = (Math.Max(Selected, -1) + step) % Items.Count;
            if (Items[index].Enabled && Items[index].Text.StartsWith(character.ToString(), StringComparison.CurrentCultureIgnoreCase))
            {
                return index;
            }
        }

        return -1;
    }

    /// <summary>The enabled item at a screen position, or -1.</summary>
    public int IndexAt(Point position)
    {
        int index = position.Y - Bounds.Y - 1 + _top;
        bool inside = position.X > Bounds.Left && position.X < Bounds.Right - 1
            && position.Y > Bounds.Top && position.Y < Bounds.Bottom - 1;
        return inside && index < Items.Count && Items[index].Enabled ? index : -1;
    }

    /// <summary>The screen cells of one item's row, including the border.</summary>
    public Rectangle GetRowBounds(int index) => new(Bounds.X, Bounds.Y + 1 + index - _top, Bounds.Width, 1);

    public void Paint(Canvas screen, Theme theme)
    {
        MnemonicText[] texts = Items.Select(item => MnemonicText.Parse(item.Text, _useMnemonics)).ToArray();
        int textWidth = texts.Length == 0 ? 0 : texts.Max(text => text.Text.Length);
        int shortcutWidth = Items.Count == 0 ? 0 : Items.Max(item => item.Shortcut.Length);
        bool submenus = Items.Any(item => item.HasSubmenu);
        int checkWidth = _checkColumn ? 2 : 0;
        int inner = 2 + checkWidth + textWidth + (shortcutWidth > 0 ? 2 + shortcutWidth : 0) + (submenus ? 2 : 0);
        inner = Math.Max(inner, _minWidth - 2);

        _rows = Math.Max(1, Math.Min(Items.Count, _maxRows > 0 ? _maxRows : screen.Size.Height - 2));
        if (_revealSelection && Selected >= 0)
        {
            _top = Math.Clamp(_top, Math.Max(0, Selected - _rows + 1), Selected);
        }

        _top = Math.Clamp(_top, 0, Math.Max(0, Items.Count - _rows));
        _revealSelection = false;

        var size = new Size(inner + 2, _rows + 2);
        Bounds = new Rectangle(Place(size, screen.Size), size);

        Canvas canvas = screen.Slice(Bounds);
        var style = new CellStyle(theme.ControlText, theme.ControlBackground);
        canvas.Fill(' ', style);
        canvas.DrawBox(canvas.Bounds, theme.Glyphs.WindowBorder, style);
        for (int row = 0; row < _rows && _top + row < Items.Count; row++)
        {
            int index = _top + row;
            PopupItem item = Items[index];
            int y = row + 1;
            if (item.IsSeparator)
            {
                canvas.Fill(new Rectangle(1, y, inner, 1), '─', style);
                continue;
            }

            bool selected = index == Selected;
            CellStyle itemStyle = !item.Enabled
                ? style with { Foreground = theme.DisabledText }
                : selected
                    ? new CellStyle(theme.FocusText, theme.FocusBackground)
                    : style;
            canvas.Fill(new Rectangle(1, y, inner, 1), ' ', itemStyle);
            if (item.Checked)
            {
                canvas.Set(2, y, theme.Glyphs.CheckMark, itemStyle);
            }

            TerminalColor mnemonic = !item.Enabled ? itemStyle.Foreground : selected ? theme.ControlBackground : theme.MenuMnemonicText;
            texts[index].Draw(canvas, 2 + checkWidth, y, inner - 2 - checkWidth, itemStyle, mnemonic);
            int right = inner - (submenus ? 2 : 0);
            canvas.DrawText(right - item.Shortcut.Length, y, item.Shortcut, itemStyle);
            if (item.HasSubmenu)
            {
                canvas.Set(inner - 1, y, theme.Glyphs.SubmenuArrow, itemStyle);
            }
        }

        // Hints on the border that there is more above or below.
        if (_top > 0)
        {
            canvas.Set(size.Width - 1, 1, theme.Glyphs.ScrollUp, style);
        }

        if (_top + _rows < Items.Count)
        {
            canvas.Set(size.Width - 1, size.Height - 2, theme.Glyphs.ScrollDown, style);
        }

        if (theme.Shadow)
        {
            screen.Shade(new Rectangle(Bounds.Right, Bounds.Top + 1, 2, size.Height), theme.ShadowStyle);
            screen.Shade(new Rectangle(Bounds.Left + 2, Bounds.Bottom, size.Width - 2, 1), theme.ShadowStyle);
        }
    }

    private Point Place(Size size, Size screen)
    {
        int x;
        int y;
        if (_placement == PopupPlacement.Right)
        {
            x = _anchor.Right + size.Width <= screen.Width ? _anchor.Right : _anchor.Left - size.Width;
            y = _anchor.Top - 1;
        }
        else
        {
            x = _anchor.Left;
            y = _anchor.Bottom + size.Height <= screen.Height ? _anchor.Bottom : _anchor.Top - size.Height;
        }

        return new Point(
            Math.Clamp(x, 0, Math.Max(0, screen.Width - size.Width - 2)),
            Math.Clamp(y, 0, Math.Max(0, screen.Height - size.Height)));
    }

    private int FindEnabled(int start, int direction)
    {
        for (int index = start; index >= 0 && index < Items.Count; index += direction)
        {
            if (Items[index].Enabled)
            {
                return index;
            }
        }

        return -1;
    }
}

/// <summary>
/// An open <see cref="PopupList"/> together with its meaning. While popups are open, the
/// session sends all keys to the topmost one.
/// </summary>
internal abstract class Popup(PopupList list)
{
    public PopupList List { get; } = list;

    /// <summary>The user chose an item with Enter or a click.</summary>
    public abstract void Accept(TerminalSession session, int index);

    public virtual bool CanClose(ToolStripDropDownCloseReason reason) => true;

    /// <summary>
    /// A key other than the ones that move the selection, accept or cancel.
    /// Returns true if the popup used it; other keys are swallowed anyway.
    /// </summary>
    public virtual bool HandleKey(TerminalSession session, Keys keyData, char character) => false;

    /// <summary>The popup was removed from the screen, for whatever reason.</summary>
    public virtual void OnClosed()
    {
    }
}
