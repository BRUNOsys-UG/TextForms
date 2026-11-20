using System.Runtime.CompilerServices;
using TextForms.Interop;
using TextForms.Terminal;

namespace TextForms.Presenters;

/// <summary>
/// A list of items in a sunken box with a scroll bar. Items and selection live in the
/// <see cref="ListBox"/>; setting <see cref="ListBox.SelectedIndex"/> raises
/// SelectedIndexChanged just as the native control does.
/// </summary>
internal class ListBoxPresenter : ControlPresenter
{
    protected sealed class ListState
    {
        /// <summary>The item the keyboard is on; differs from the selection in multi-select lists.</summary>
        public int Caret;

        public int LastSelected = -2;

        public int Rows = 1;
    }

    private readonly ConditionalWeakTable<ListBox, ListState> _states = new();

    public override void Paint(Control control, Canvas canvas, PaintContext context)
    {
        var list = (ListBox)control;
        CellStyle style = context.StyleOf(list);
        canvas.Fill(' ', style);

        Rectangle area = GetItemArea(list, canvas.Size);
        if (area.Y > 0)
        {
            context.DrawFrame(canvas, canvas.Bounds, context.Glyphs.FieldBorder, style, raised: false);
        }

        Canvas inner = canvas.Slice(area);
        ListState state = _states.GetOrCreateValue(list);
        state.Rows = Math.Max(1, area.Height);
        int count = list.Items.Count;

        // If the application moved the selection, bring it into view once.
        int selectedIndex = list.SelectedIndex;
        if (selectedIndex != state.LastSelected)
        {
            state.LastSelected = selectedIndex;
            if (selectedIndex >= 0)
            {
                state.Caret = selectedIndex;
                EnsureVisible(list, state, selectedIndex);
            }
        }

        int top = Math.Clamp(list.TopIndex, 0, Math.Max(0, count - state.Rows));
        bool focused = context.IsFocused(list);
        bool scrollBar = context.DrawScrollBar(inner, area.Width - 1, 0, area.Height, top, state.Rows, count, style);
        int textWidth = area.Width - (scrollBar ? 1 : 0);

        CellStyle selectedStyle = focused
            ? style with { Foreground = context.Theme.SelectionText, Background = context.Theme.SelectionBackground }
            : style with { Foreground = context.Theme.InactiveSelectionText, Background = context.Theme.InactiveSelectionBackground };
        for (int row = 0; row < state.Rows && top + row < count; row++)
        {
            int index = top + row;
            CellStyle rowStyle = list.GetSelected(index) ? selectedStyle : style;
            inner.Fill(new Rectangle(0, row, textWidth, 1), ' ', rowStyle);

            string text = GetPrefix(list, index, context.Glyphs) + list.GetItemText(list.Items[index]);
            inner.DrawText(0, row, text.AsSpan(0, Math.Min(text.Length, textWidth)), rowStyle);
        }

        int caret = Math.Clamp(state.Caret, 0, Math.Max(0, count - 1));
        if (focused && caret >= top && caret < top + state.Rows)
        {
            context.SetCursor(inner, new Point(GetCursorColumn(list), caret - top));
        }
    }

    public override bool WantsKey(Control control, Keys keyData) =>
        (keyData & Keys.KeyCode) is Keys.Up or Keys.Down or Keys.Left or Keys.Right
            or Keys.Home or Keys.End or Keys.PageUp or Keys.PageDown;

    public override bool WantsChar(Control control, char character) => true;

    public override void HandleKey(Control control, Keys keyData)
    {
        var list = (ListBox)control;
        int count = list.Items.Count;
        if (count == 0 || (keyData & Keys.Alt) != 0)
        {
            return;
        }

        ListState state = _states.GetOrCreateValue(list);
        int caret = Math.Clamp(state.Caret, 0, count - 1);
        int? target = (keyData & Keys.KeyCode) switch
        {
            Keys.Up or Keys.Left => caret - 1,
            Keys.Down or Keys.Right => caret + 1,
            Keys.PageUp => caret - Math.Max(1, state.Rows - 1),
            Keys.PageDown => caret + Math.Max(1, state.Rows - 1),
            Keys.Home => 0,
            Keys.End => count - 1,
            _ => null,
        };
        if (target is { } index)
        {
            MoveTo(list, state, Math.Clamp(index, 0, count - 1));
        }
        else if ((keyData & Keys.KeyCode) == Keys.Space)
        {
            Toggle(list, caret);
        }
    }

    public override void HandleChar(Control control, char character)
    {
        var list = (ListBox)control;
        int count = list.Items.Count;
        if (count == 0 || char.IsControl(character) || character == ' ')
        {
            return;
        }

        // Typing a letter jumps to the next item that starts with it.
        ListState state = _states.GetOrCreateValue(list);
        for (int step = 1; step <= count; step++)
        {
            int index = (Math.Clamp(state.Caret, 0, count - 1) + step) % count;
            if (list.GetItemText(list.Items[index])?.StartsWith(character.ToString(), StringComparison.CurrentCultureIgnoreCase) == true)
            {
                MoveTo(list, state, index);
                return;
            }
        }
    }

    public override void HandleClick(Control control, Size size, Point cell, MouseEventArgs e)
    {
        var list = (ListBox)control;
        Rectangle area = GetItemArea(list, size);
        ListState state = _states.GetOrCreateValue(list);
        if (HandleScrollBar(control, size, cell)) return;
        int index = Math.Clamp(list.TopIndex, 0, Math.Max(0, list.Items.Count - state.Rows)) + cell.Y - area.Y;
        if (area.Contains(cell) && index >= 0 && index < list.Items.Count)
        {
            ClickItem(list, state, index, cell.X - area.X);
        }

        if (!list.IsDisposed)
        {
            base.HandleClick(control, size, cell, e);
        }
    }

    public override void HandleWheel(Control control, int delta)
    {
        var list = (ListBox)control;
        ListState state = _states.GetOrCreateValue(list);
        int top = list.TopIndex + (delta > 0 ? -3 : 3);
        list.TopIndex = Math.Clamp(top, 0, Math.Max(0, list.Items.Count - state.Rows));
    }

    public override bool HandleScrollBar(Control control, Size size, Point cell)
    {
        var list = (ListBox)control;
        ListState state = _states.GetOrCreateValue(list);
        if (!ScrollBar.TryScroll(cell, GetItemArea(list, size), list.TopIndex, state.Rows, list.Items.Count, out int top))
            return false;
        list.TopIndex = top;
        return true;
    }

    /// <summary>Text in front of an item, such as the box of a checked list.</summary>
    protected virtual string GetPrefix(ListBox list, int index, GlyphSet glyphs) => string.Empty;

    protected virtual int GetCursorColumn(ListBox list) => 0;

    /// <summary>What the space bar does to the item the keyboard is on.</summary>
    protected virtual void Toggle(ListBox list, int index)
    {
        if (list.SelectionMode is SelectionMode.MultiSimple or SelectionMode.MultiExtended)
        {
            list.SetSelected(index, !list.GetSelected(index));
        }
    }

    protected virtual void ClickItem(ListBox list, ListState state, int index, int column)
    {
        state.Caret = index;
        if (list.SelectionMode == SelectionMode.One)
        {
            list.SelectedIndex = index;
        }
        else
        {
            Toggle(list, index);
        }
    }

    private static void MoveTo(ListBox list, ListState state, int index)
    {
        state.Caret = index;
        EnsureVisible(list, state, index);

        // In a single-select list the selection follows the keyboard; in a multi-select
        // list the keyboard moves on its own and the space bar selects.
        if (list.SelectionMode == SelectionMode.One)
        {
            list.SelectedIndex = index;
        }
    }

    private static void EnsureVisible(ListBox list, ListState state, int index)
    {
        int top = list.TopIndex;
        if (index < top)
        {
            list.TopIndex = index;
        }
        else if (index >= top + state.Rows)
        {
            list.TopIndex = index - state.Rows + 1;
        }
    }

    private static Rectangle GetItemArea(ListBox list, Size size) =>
        list.BorderStyle == BorderStyle.None || size.Width < 3 || size.Height < 3
            ? new Rectangle(Point.Empty, size)
            : new Rectangle(1, 1, size.Width - 2, size.Height - 2);
}

/// <summary>A list whose items carry a check box. Space or a click on the box toggles it.</summary>
internal sealed class CheckedListBoxPresenter : ListBoxPresenter
{
    protected override string GetPrefix(ListBox list, int index, GlyphSet glyphs) =>
        ((CheckedListBox)list).GetItemCheckState(index) switch
        {
            CheckState.Checked => $"[{glyphs.CheckMark}] ",
            CheckState.Indeterminate => "[-] ",
            _ => "[ ] ",
        };

    protected override int GetCursorColumn(ListBox list) => 1;

    protected override void Toggle(ListBox list, int index)
    {
        var checkedList = (CheckedListBox)list;
        checkedList.SetItemChecked(index, !checkedList.GetItemChecked(index));
    }

    protected override void ClickItem(ListBox list, ListState state, int index, int column)
    {
        var checkedList = (CheckedListBox)list;
        bool wasSelected = list.SelectedIndex == index;
        base.ClickItem(list, state, index, column);

        // As in Windows: the box toggles on the first click only with CheckOnClick,
        // otherwise the first click selects and the second one toggles.
        if (!list.IsDisposed && (checkedList.CheckOnClick || wasSelected || column < 3))
        {
            Toggle(list, index);
        }
    }
}

/// <summary>
/// A field with a button that opens a list. The list is a popup of the session, so it can
/// extend beyond the control and even beyond the window.
/// </summary>
internal sealed class ComboBoxPresenter : ControlPresenter
{
    public override Rectangle GetCellBounds(Control control, CellMetrics metrics) =>
        metrics.ToLine(control.Bounds, metrics.ControlRows);

    public override void Paint(Control control, Canvas canvas, PaintContext context)
    {
        var combo = (ComboBox)control;
        CellStyle style = context.StyleOf(combo);
        canvas.Fill(' ', style);

        int width = canvas.Size.Width;
        int height = canvas.Size.Height;
        int row = (height - 1) / 2;
        if (height >= 3 && width >= 4)
        {
            context.DrawFrame(canvas, canvas.Bounds, context.Glyphs.FieldBorder, style, raised: false);
        }
        else
        {
            canvas.Set(0, row, context.Glyphs.FieldLeft, style);
            canvas.Set(width - 1, row, context.Glyphs.FieldRight, style);
        }

        canvas.Set(width - 2, row, context.Glyphs.DropDownArrow, style);

        string text = combo.Text;
        int available = Math.Max(0, width - 3);
        bool focused = context.IsFocused(combo);
        bool editable = combo.DropDownStyle != ComboBoxStyle.DropDownList;

        // A list-only combo box shows the focus by highlighting its text, an editable one by the caret.
        CellStyle textStyle = focused && !editable
            ? style with { Foreground = context.Theme.SelectionText, Background = context.Theme.SelectionBackground }
            : style;
        int start = editable && focused ? Math.Max(0, text.Length - available + 1) : 0;
        canvas.DrawText(1, row, text.AsSpan(start, Math.Min(text.Length - start, available)), textStyle);
        if (focused)
        {
            context.SetCursor(canvas, new Point(editable ? 1 + Math.Min(text.Length - start, Math.Max(0, available - 1)) : width - 2, row));
        }
    }

    public override bool WantsKey(Control control, Keys keyData) =>
        (keyData & Keys.KeyCode) is Keys.Up or Keys.Down or Keys.F4;

    public override bool WantsChar(Control control, char character) => true;

    public override void HandleKey(Control control, Keys keyData)
    {
        var combo = (ComboBox)control;
        bool alt = (keyData & Keys.Alt) != 0;
        switch (keyData & Keys.KeyCode)
        {
            case Keys.F4:
            case Keys.Down when alt:
            case Keys.Up when alt:
                Open(combo);
                break;

            case Keys.Down when combo.Items.Count > 0:
                Commit(combo, Math.Min(combo.SelectedIndex + 1, combo.Items.Count - 1));
                break;

            case Keys.Up when combo.Items.Count > 0:
                Commit(combo, Math.Max(combo.SelectedIndex - 1, 0));
                break;

            case Keys.Back when combo.DropDownStyle != ComboBoxStyle.DropDownList && combo.Text.Length > 0:
                combo.Text = combo.Text[..^1];
                if (!combo.IsDisposed)
                {
                    ControlAccess.OnTextUpdate(combo, EventArgs.Empty);
                }

                break;
        }
    }

    public override void HandleChar(Control control, char character)
    {
        if (char.IsControl(character))
        {
            return;
        }

        var combo = (ComboBox)control;
        if (combo.DropDownStyle == ComboBoxStyle.DropDownList)
        {
            // Typing a letter selects the next item that starts with it.
            for (int step = 1; step <= combo.Items.Count; step++)
            {
                int index = (Math.Max(combo.SelectedIndex, -1) + step) % combo.Items.Count;
                if (combo.GetItemText(combo.Items[index])?.StartsWith(character.ToString(), StringComparison.CurrentCultureIgnoreCase) == true)
                {
                    Commit(combo, index);
                    return;
                }
            }
        }
        else if (combo.MaxLength <= 0 || combo.Text.Length < combo.MaxLength)
        {
            combo.Text += character;
            if (!combo.IsDisposed)
            {
                ControlAccess.OnTextUpdate(combo, EventArgs.Empty);
            }
        }
    }

    public override void HandleClick(Control control, Size size, Point cell, MouseEventArgs e)
    {
        var combo = (ComboBox)control;
        base.HandleClick(control, size, cell, e);
        if (!combo.IsDisposed && (combo.DropDownStyle == ComboBoxStyle.DropDownList || cell.X >= size.Width - 3))
        {
            Open(combo);
        }
    }

    public override void HandleWheel(Control control, int delta)
    {
        var combo = (ComboBox)control;
        if (combo.Items.Count > 0)
        {
            Commit(combo, Math.Clamp(combo.SelectedIndex + (delta > 0 ? -1 : 1), 0, combo.Items.Count - 1));
        }
    }

    /// <summary>A selection made by the user, as opposed to one made by the application.</summary>
    internal static void Commit(ComboBox combo, int index)
    {
        if (index == combo.SelectedIndex)
        {
            return;
        }

        combo.SelectedIndex = index;
        if (!combo.IsDisposed)
        {
            ControlAccess.OnSelectionChangeCommitted(combo, EventArgs.Empty);
        }
    }

    private static void Open(ComboBox combo)
    {
        if (TerminalSession.Current is not { } session || session.GetScreenBounds(combo) is not { } bounds)
        {
            return;
        }

        // DropDown comes first: applications fill the list in this event.
        ControlAccess.OnDropDown(combo, EventArgs.Empty);
        if (combo.IsDisposed || combo.Items.Count == 0)
        {
            return;
        }

        PopupItem[] items = combo.Items.Cast<object>().Select(item => new PopupItem(combo.GetItemText(item) ?? string.Empty)).ToArray();
        var list = new PopupList(
            items,
            bounds,
            combo.SelectedIndex,
            minWidth: bounds.Width,
            maxRows: Math.Max(1, combo.MaxDropDownItems));
        session.OpenPopup(new ComboPopup(combo, list));
    }

    private sealed class ComboPopup(ComboBox combo, PopupList list) : Popup(list)
    {
        public override void Accept(TerminalSession session, int index)
        {
            session.CloseAllPopups();
            if (!combo.IsDisposed)
            {
                Commit(combo, index);
            }
        }

        public override bool HandleKey(TerminalSession session, Keys keyData, char character)
        {
            if ((keyData & Keys.KeyCode) == Keys.F4 || ((keyData & Keys.Alt) != 0 && (keyData & Keys.KeyCode) is Keys.Up or Keys.Down))
            {
                session.CloseAllPopups();
                return true;
            }

            if (!char.IsControl(character) && character != '\0')
            {
                List.Select(List.FindPrefix(character));
                return true;
            }

            return false;
        }

        public override void OnClosed()
        {
            if (!combo.IsDisposed)
            {
                ControlAccess.OnDropDownClosed(combo, EventArgs.Empty);
            }
        }
    }
}

/// <summary>A bar that fills from the left.</summary>
internal sealed class ProgressBarPresenter : ControlPresenter
{
    public override Rectangle GetCellBounds(Control control, CellMetrics metrics) =>
        metrics.IsSingleLine(control.Height) ? metrics.ToLine(control.Bounds, 1) : metrics.ToCells(control.Bounds);

    public override void Paint(Control control, Canvas canvas, PaintContext context)
    {
        var progress = (ProgressBar)control;
        CellStyle style = context.StyleOf(progress) with { Foreground = context.Theme.ControlText };
        int range = progress.Maximum - progress.Minimum;
        double fraction = range <= 0 ? 0 : (double)(progress.Value - progress.Minimum) / range;
        int done = (int)Math.Round(canvas.Size.Width * Math.Clamp(fraction, 0, 1));

        canvas.Fill(context.Glyphs.ProgressRemaining, style);
        canvas.Fill(new Rectangle(0, 0, done, canvas.Size.Height), context.Glyphs.ProgressDone, style);
    }
}
