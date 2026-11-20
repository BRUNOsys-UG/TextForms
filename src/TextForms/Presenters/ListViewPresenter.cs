using System.Runtime.CompilerServices;
using TextForms.Interop;
using TextForms.Terminal;

namespace TextForms.Presenters;

internal sealed class ListViewPresenter : ControlPresenter
{
    private sealed class ViewState { public int Rows = 1; public int LastFocused = -1; }
    private readonly ConditionalWeakTable<ListView, ViewState> _states = new();
    private static Rectangle RowsArea(ListView list, Size size)
    {
        Rectangle area = TreeViewPresenter.Area(list.BorderStyle, size);
        if (list.View == View.Details && list.HeaderStyle != ColumnHeaderStyle.None && area.Height > 0) { area.Y++; area.Height--; }
        return area;
    }
    public override void Paint(Control control, Canvas canvas, PaintContext context)
    {
        var list = (ListView)control;
        CellStyle style = context.StyleOf(list);
        canvas.Fill(' ', style);
        Rectangle frame = TreeViewPresenter.Area(list.BorderStyle, canvas.Size);
        if (frame.Y > 0) context.DrawFrame(canvas, canvas.Bounds, context.Glyphs.FieldBorder, style, raised: false);
        Rectangle area = RowsArea(list, canvas.Size);
        Canvas inner = canvas.Slice(area);
        ViewState view = _states.GetOrCreateValue(list);
        view.Rows = Math.Max(1, area.Height);
        var state = ItemControlHooks.State(list);
        int focused = list.FocusedItem?.Index ?? (list.SelectedIndices.Count > 0 ? list.SelectedIndices[0] : -1);
        if (view.LastFocused != focused)
        {
            view.LastFocused = focused;
            if (focused >= 0) state.Top = Math.Clamp(state.Top, Math.Max(0, focused - view.Rows + 1), focused);
        }
        state.Top = Math.Clamp(state.Top, 0, Math.Max(0, list.Items.Count - view.Rows));
        bool scroll = context.DrawScrollBar(inner, area.Width - 1, 0, area.Height, state.Top, view.Rows, list.Items.Count, style);
        int width = Math.Max(0, area.Width - (scroll ? 1 : 0));
        int[] columns = list.Columns.Cast<ColumnHeader>().OrderBy(c => c.DisplayIndex).Select(c => Math.Max(3, context.Metrics.ToColumns(c.Width))).ToArray();
        void DrawColumns(Canvas target, int row, Func<int, string> value, CellStyle rowStyle)
        {
            int x = 0;
            ColumnHeader[] headers = list.Columns.Cast<ColumnHeader>().OrderBy(c => c.DisplayIndex).ToArray();
            for (int i = 0; i < columns.Length && x < width; i++)
            {
                int available = Math.Max(0, Math.Min(columns[i] - 1, width - x));
                string text = value(headers[i].Index);
                if (text.Length > available) text = text[..available];
                int offset = headers[i].TextAlign == HorizontalAlignment.Right ? Math.Max(0, available - text.Length) : 0;
                target.DrawText(x + offset, row, text, rowStyle);
                if (x + columns[i] - 1 < width) target.Set(x + columns[i] - 1, row, '│', rowStyle);
                x += columns[i];
            }
        }
        if (area.Y > frame.Y)
        {
            Canvas heading = canvas.Slice(new Rectangle(frame.X, frame.Y, frame.Width, 1));
            CellStyle headingStyle = new(context.Theme.MenuText, context.Theme.MenuBackground);
            heading.Fill(' ', headingStyle);
            DrawColumns(heading, 0, i => list.Columns[i].Text, headingStyle);
        }
        for (int row = 0; row < area.Height && state.Top + row < list.Items.Count; row++)
        {
            ListViewItem item = list.Items[state.Top + row];
            CellStyle rowStyle = item.Selected && (context.IsFocused(list) || !list.HideSelection) ? style with
            {
                Foreground = context.IsFocused(list) ? context.Theme.SelectionText : context.Theme.InactiveSelectionText,
                Background = context.IsFocused(list) ? context.Theme.SelectionBackground : context.Theme.InactiveSelectionBackground,
            } : style;
            inner.Fill(new Rectangle(0, row, width, 1), ' ', rowStyle);
            if (list.View == View.Details && columns.Length > 0) DrawColumns(inner, row, i => i < item.SubItems.Count ? item.SubItems[i].Text : "", rowStyle);
            else inner.DrawText(0, row, item.Text.AsSpan(0, Math.Min(width, item.Text.Length)), rowStyle);
        }
    }
    public override bool WantsKey(Control control, Keys keyData) => (keyData & Keys.KeyCode) is Keys.Up or Keys.Down or Keys.Left or Keys.Right or Keys.Home or Keys.End or Keys.PageUp or Keys.PageDown or Keys.Enter or Keys.Space;
    private static void Select(ListView list, int index, Keys modifiers)
    {
        if (index < 0 || index >= list.Items.Count) return;
        ListViewItem item = list.Items[index];
        if (!list.MultiSelect || (modifiers & Keys.Control) == 0)
            foreach (int selected in list.SelectedIndices.Cast<int>().ToArray())
                if (selected != index && selected < list.Items.Count) list.Items[selected].Selected = false;
        if (item.ListView != list || list.IsDisposed) return;
        item.Focused = true;
        item.Selected = list.MultiSelect && (modifiers & Keys.Control) != 0 ? !item.Selected : true;
    }
    public override void HandleKey(Control control, Keys keyData)
    {
        var list = (ListView)control;
        if ((keyData & Keys.Alt) != 0 || list.Items.Count == 0) return;
        int current = list.FocusedItem?.Index ?? (list.SelectedIndices.Count > 0 ? list.SelectedIndices[0] : -1);
        int rows = _states.GetOrCreateValue(list).Rows;
        if ((keyData & Keys.KeyCode) == Keys.Enter) { ItemControlHooks.Raise(list, "OnItemActivate", EventArgs.Empty); return; }
        int target = (keyData & Keys.KeyCode) switch
        {
            Keys.Up or Keys.Left => Math.Max(0, current - 1), Keys.Down or Keys.Right => current + 1,
            Keys.Home => 0, Keys.End => list.Items.Count - 1,
            Keys.PageUp => current - Math.Max(1, rows - 1), Keys.PageDown => current + Math.Max(1, rows - 1), _ => Math.Max(0, current),
        };
        Select(list, Math.Clamp(target, 0, list.Items.Count - 1), keyData & Keys.Modifiers);
    }
    public override bool WantsChar(Control control, char character) => true;
    public override void HandleChar(Control control, char character)
    {
        if (char.IsControl(character) || character == ' ') return;
        var list = (ListView)control;
        if (list.VirtualMode)
        {
            if (list.VirtualListSize == 0) return;
            int startIndex = ((list.FocusedItem?.Index ?? -1) + 1) % list.VirtualListSize;
            var search = new SearchForVirtualItemEventArgs(true, true, false, character.ToString(), Point.Empty, SearchDirectionHint.Down, startIndex);
            ItemControlHooks.Raise(list, "OnSearchForVirtualItem", search);
            if (!list.IsDisposed) Select(list, search.Index, Keys.None);
            return;
        }
        int start = list.FocusedItem?.Index ?? -1;
        for (int step = 1; step <= list.Items.Count; step++)
        {
            int index = (start + step) % list.Items.Count;
            if (list.Items[index].Text.StartsWith(character.ToString(), StringComparison.CurrentCultureIgnoreCase)) { Select(list, index, Keys.None); return; }
        }
    }
    public override bool HandleScrollBar(Control control, Size size, Point cell)
    {
        var list = (ListView)control;
        var state = ItemControlHooks.State(list);
        if (!ScrollBar.TryScroll(cell, RowsArea(list, size), state.Top, _states.GetOrCreateValue(list).Rows, list.Items.Count, out int next)) return false;
        state.Top = next; return true;
    }
    public override void HandleWheel(Control control, int delta)
    {
        var list = (ListView)control;
        var state = ItemControlHooks.State(list);
        state.Top = Math.Clamp(state.Top + (delta > 0 ? -3 : 3), 0, Math.Max(0, list.Items.Count - _states.GetOrCreateValue(list).Rows));
    }
    public override void HandleClick(Control control, Size size, Point cell, MouseEventArgs e)
    {
        var list = (ListView)control;
        if (HandleScrollBar(control, size, cell)) return;
        Rectangle frame = TreeViewPresenter.Area(list.BorderStyle, size);
        Rectangle area = RowsArea(list, size);
        if (area.Y > frame.Y && cell.Y == frame.Y)
        {
            // Pixel coordinates from the terminal cell determine the same ColumnClick as native headers.
            int x = e.X;
            foreach (ColumnHeader column in list.Columns.Cast<ColumnHeader>().OrderBy(c => c.DisplayIndex))
            { if (x < column.Width) { ItemControlHooks.Raise(list, "OnColumnClick", new ColumnClickEventArgs(column.Index)); return; } x -= column.Width; }
            return;
        }
        if (!area.Contains(cell)) return;
        Select(list, ItemControlHooks.State(list).Top + cell.Y - area.Y, Control.ModifierKeys);
        if (!list.IsDisposed) base.HandleClick(control, size, cell, e);
    }
    public override void HandleDoubleClick(Control control, Size size, Point cell, MouseEventArgs e)
    {
        base.HandleDoubleClick(control, size, cell, e);
        if (!control.IsDisposed) ItemControlHooks.Raise(control, "OnItemActivate", EventArgs.Empty);
    }
}
