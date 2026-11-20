using System.ComponentModel;
using System.Globalization;
using System.Runtime.CompilerServices;
using TextForms.Interop;
using TextForms.Terminal;

namespace TextForms.Presenters;

/// <summary>Renders the actual grid model; native managed editing supplies parsing, validation and binding.</summary>
internal sealed class DataGridViewPresenter : ControlPresenter
{
    private sealed class GridState
    {
        public int Top, Left, Rows = 1;
        public Point LastCurrent = new(-1, -1);
        public readonly List<(DataGridViewColumn Column, int X, int Width)> Columns = [];
        public readonly List<(int Index, int Y, int Height)> VisibleRows = [];
        public int[] RowOffsets = [0];
        public int MaxTop;
        public Rectangle Area;
        public CellMetrics Metrics;
        public Control? Editor;
        public Point EditingCell = new(-1, -1);
    }
    private readonly ConditionalWeakTable<DataGridView, GridState> _states = new();
    private static DataGridViewColumn[] Columns(DataGridView grid) => grid.Columns.Cast<DataGridViewColumn>().Where(c => c.Visible).OrderBy(c => c.DisplayIndex).ToArray();
    private static DataGridViewRow[] Rows(DataGridView grid) => grid.Rows.Cast<DataGridViewRow>().Where(r => r.Visible).ToArray();
    public override void Prepare(Control control, CellMetrics metrics)
    {
        var grid = (DataGridView)control;
        GridState state = _states.GetOrCreateValue(grid);
        if (!grid.IsCurrentCellInEditMode || grid.EditingControl is not { } editor)
        { state.Editor = null; state.EditingCell = new Point(-1, -1); return; }
        // Native BeginEdit creates and initializes the real editing control, but its
        // visibility normally comes from ShowWindow. There is no HWND in terminal mode.
        grid.EditingPanel.Visible = true;
        editor.Visible = true;
        if (!ReferenceEquals(state.Editor, editor) || state.EditingCell != grid.CurrentCellAddress)
        {
            state.Editor = editor; state.EditingCell = grid.CurrentCellAddress;
            editor.Focus();
        }
    }
    public override void Paint(Control control, Canvas canvas, PaintContext context)
    {
        var grid = (DataGridView)control;
        GridState state = _states.GetOrCreateValue(grid);
        state.Metrics = context.Metrics;
        CellStyle style = context.StyleOf(grid);
        canvas.Fill(' ', style);
        Rectangle frame = TreeViewPresenter.Area(grid.BorderStyle, canvas.Size);
        if (frame.Y > 0) context.DrawFrame(canvas, canvas.Bounds, context.Glyphs.FieldBorder, style, false);
        int heading = grid.ColumnHeadersVisible ? 1 : 0, rowHeader = grid.RowHeadersVisible ? 5 : 0;
        state.Area = new Rectangle(frame.X, frame.Y + heading, frame.Width, Math.Max(0, frame.Height - heading));
        DataGridViewColumn[] columns = Columns(grid);
        DataGridViewRow[] rows = Rows(grid);
        int[] heights = rows.Select(row => Math.Max(1, context.Metrics.ToRows(row.Height))).ToArray();
        state.RowOffsets = new int[rows.Length + 1];
        for (int index = 0; index < rows.Length; index++) state.RowOffsets[index + 1] = state.RowOffsets[index] + heights[index];
        state.MaxTop = Math.Max(0, rows.Length - 1);
        while (state.MaxTop > 0 && state.RowOffsets[^1] - state.RowOffsets[state.MaxTop - 1] <= state.Area.Height) state.MaxTop--;
        state.Top = Math.Clamp(state.Top, 0, state.MaxTop);
        Point current = grid.CurrentCellAddress;
        int currentRow = Array.FindIndex(rows, r => r.Index == current.Y), currentColumn = Array.FindIndex(columns, c => c.Index == current.X);
        if (current != state.LastCurrent)
        {
            if (currentRow >= 0)
            {
                state.Top = Math.Min(state.Top, currentRow);
                while (state.Top < currentRow && state.RowOffsets[currentRow + 1] - state.RowOffsets[state.Top] > state.Area.Height) state.Top++;
            }
            if (currentColumn >= 0 && currentColumn < state.Left) state.Left = currentColumn;
            state.LastCurrent = current;
        }
        state.Top = Math.Clamp(state.Top, 0, state.MaxTop);
        state.VisibleRows.Clear();
        int rowY = state.Area.Y;
        for (int index = state.Top; index < rows.Length && rowY < state.Area.Bottom; index++)
        {
            state.VisibleRows.Add((index, rowY, heights[index])); rowY += heights[index];
        }
        state.Rows = Math.Max(1, state.VisibleRows.Count(r => r.Y + r.Height <= state.Area.Bottom));
        state.Left = Math.Clamp(state.Left, 0, Math.Max(0, columns.Length - 1));
        bool scroll = context.DrawScrollBar(canvas, state.Area.Right - 1, state.Area.Y, state.Area.Height, state.RowOffsets[state.Top], state.Area.Height, state.RowOffsets[^1], style);
        int available = Math.Max(0, state.Area.Width - rowHeader - (scroll ? 1 : 0));
        while (currentColumn > state.Left && columns.Skip(state.Left).Take(currentColumn - state.Left + 1).Sum(c => Math.Max(4, context.Metrics.ToColumns(c.Width))) > available) state.Left++;
        state.Columns.Clear();
        int x = frame.X + rowHeader;
        for (int i = state.Left; i < columns.Length && x < frame.Right - (scroll ? 1 : 0); i++)
        {
            int width = Math.Min(Math.Max(4, context.Metrics.ToColumns(columns[i].Width)), frame.Right - (scroll ? 1 : 0) - x);
            state.Columns.Add((columns[i], x, width)); x += width;
        }
        CellStyle headerStyle = new(context.Theme.MenuText, context.Theme.MenuBackground);
        if (heading > 0)
        {
            canvas.Fill(new Rectangle(frame.X, frame.Y, frame.Width, 1), ' ', headerStyle);
            foreach (var (column, columnX, width) in state.Columns)
            {
                string text = column.HeaderText + (grid.SortedColumn == column ? grid.SortOrder == SortOrder.Ascending ? " ^" : " v" : "");
                canvas.DrawText(columnX, frame.Y, text.AsSpan(0, Math.Min(text.Length, Math.Max(0, width - 1))), headerStyle);
                canvas.Set(columnX + width - 1, frame.Y, '│', headerStyle);
            }
        }
        Canvas body = canvas.Slice(state.Area);
        // Retain grid-relative coordinates while clipping the last (partial) row.
        Canvas clipped = body.Slice(new Rectangle(-state.Area.X, -state.Area.Y, canvas.Size.Width, canvas.Size.Height));
        foreach (var (rowIndex, y, height) in state.VisibleRows)
        {
            DataGridViewRow modelRow = rows[rowIndex];
            if (rowHeader > 0)
            {
                string text = modelRow.IsNewRow ? " *" : (modelRow.Index == current.Y ? ">" : " ") + (modelRow.Index + 1).ToString(CultureInfo.InvariantCulture);
                clipped.Fill(new Rectangle(frame.X, y, rowHeader, height), ' ', headerStyle);
                clipped.DrawText(frame.X, y, text.AsSpan(0, Math.Min(text.Length, rowHeader)), headerStyle);
            }
            foreach (var (column, columnX, width) in state.Columns)
            {
                DataGridViewCell cell = modelRow.Cells[column.Index];
                bool active = cell.ColumnIndex == current.X && cell.RowIndex == current.Y;
                DataGridViewCellStyle nativeStyle = cell.InheritedStyle;
                CellStyle cellStyle = new(StyleMapper.MapColor(nativeStyle.ForeColor, context.Theme, style.Foreground), StyleMapper.MapColor(nativeStyle.BackColor, context.Theme, style.Background));
                if (cell.Selected || active) cellStyle = cellStyle with { Foreground = context.Theme.SelectionText, Background = context.Theme.SelectionBackground };
                clipped.Fill(new Rectangle(columnX, y, width, height), ' ', cellStyle);
                object? formatted;
                try { formatted = cell.FormattedValue; }
                catch (Exception ex) when (ex is FormatException or InvalidCastException) { formatted = "! " + ex.Message; }
                Image? image = formatted as Image;
                if (image is null && cell.Value is Image raw && Equals(formatted, raw.ToString())) image = raw;
                if (image is not null && width > 1)
                {
                    var layout = cell is DataGridViewImageCell imageCell ? imageCell.ImageLayout : DataGridViewImageCellLayout.Zoom;
                    PictureBoxSizeMode mode = layout switch
                    {
                        DataGridViewImageCellLayout.Stretch => PictureBoxSizeMode.StretchImage,
                        DataGridViewImageCellLayout.Normal => PictureBoxSizeMode.CenterImage,
                        _ => PictureBoxSizeMode.Zoom,
                    };
                    Padding padding = nativeStyle.Padding;
                    int padX = context.Metrics.ToColumns(padding.Left), padY = context.Metrics.ToRows(padding.Top);
                    var area = new Rectangle(columnX + padX, y + padY,
                        Math.Max(0, width - 1 - padX - context.Metrics.ToColumns(padding.Right)),
                        Math.Max(0, height - padY - context.Metrics.ToRows(padding.Bottom)));
                    if (area.Width > 0 && area.Height > 0)
                        PictureBoxPresenter.PaintImage(cell, grid, image, clipped.Slice(area), mode, context.ImageCellAspectRatio, context.Metrics.CellWidth, cellStyle.Background);
                }
                string text = image is null ? formatted?.ToString() ?? "" : "";
                if (cell is DataGridViewCheckBoxCell)
                    text = cell.Value is true or CheckState.Checked ? "[X]" : cell.Value is null or CheckState.Indeterminate ? "[-]" : "[ ]";
                else if (cell is DataGridViewButtonCell) text = "[" + text + "]";
                else if (cell is DataGridViewComboBoxCell) text += " v";
                int length = Math.Min(text.Length, Math.Max(0, width - 1));
                int offset = nativeStyle.Alignment is DataGridViewContentAlignment.MiddleRight or DataGridViewContentAlignment.TopRight or DataGridViewContentAlignment.BottomRight ? Math.Max(0, width - 1 - length) : 0;
                int textY = nativeStyle.Alignment is DataGridViewContentAlignment.BottomLeft or DataGridViewContentAlignment.BottomCenter or DataGridViewContentAlignment.BottomRight ? height - 1
                    : nativeStyle.Alignment is DataGridViewContentAlignment.MiddleLeft or DataGridViewContentAlignment.MiddleCenter or DataGridViewContentAlignment.MiddleRight ? height / 2 : 0;
                clipped.DrawText(columnX + offset, y + textY, text.AsSpan(0, length), cellStyle);
                for (int line = 0; line < height; line++) clipped.Set(columnX + width - 1, y + line, '│', cellStyle);
            }
        }
        if (grid.IsCurrentCellInEditMode && grid.EditingControl is { } editor)
        {
            var column = state.Columns.FirstOrDefault(c => c.Column.Index == current.X);
            int visible = state.VisibleRows.FindIndex(r => r.Index == currentRow);
            if (column.Column is not null && visible >= 0)
            {
                var row = state.VisibleRows[visible];
                Panel panel = grid.EditingPanel;
                if (editor is TextBox box) { box.AutoSize = false; box.BorderStyle = BorderStyle.None; }
                panel.Bounds = new Rectangle(context.Metrics.ToPixelsX(column.X), context.Metrics.ToPixelsY(row.Y),
                    context.Metrics.ToPixelsX(Math.Max(1, column.Width - 1)), context.Metrics.ToPixelsY(row.Height));
                editor.Bounds = new Rectangle(Point.Empty, panel.ClientSize);
                Canvas editCanvas = clipped.Slice(new Rectangle(column.X, row.Y, Math.Max(1, column.Width - 1), row.Height));
                context.PaintChildren(panel, editCanvas);
            }
        }
    }
    public override bool WantsKey(Control control, Keys keyData) => (keyData & Keys.KeyCode) is Keys.Up or Keys.Down or Keys.Left or Keys.Right or Keys.Home or Keys.End or Keys.PageUp or Keys.PageDown or Keys.Enter or Keys.F2 or Keys.Space or Keys.Delete;
    public override bool WantsChar(Control control, char character) => true;
    private static bool Move(DataGridView grid, int column, int row)
    {
        DataGridViewColumn[] columns = Columns(grid);
        DataGridViewRow[] rows = Rows(grid);
        if (columns.Length == 0 || rows.Length == 0 || !grid.EndEdit()) return false;
        column = Math.Clamp(column, 0, columns.Length - 1); row = Math.Clamp(row, 0, rows.Length - 1);
        grid.CurrentCell = rows[row].Cells[columns[column].Index];
        return true;
    }
    private static void Toggle(DataGridView grid)
    {
        if (grid.CurrentCell is not DataGridViewCheckBoxCell cell || cell.ReadOnly || grid.ReadOnly) return;
        if (grid.IsCurrentCellInEditMode) { grid.EndEdit(); return; }
        cell.Value = cell.Value is true or CheckState.Checked ? cell.FalseValue ?? false : cell.TrueValue ?? true;
        ControlAccess.OnCellContentClick(grid, new DataGridViewCellEventArgs(cell.ColumnIndex, cell.RowIndex));
    }
    private static void Edit(DataGridView grid, bool selectAll)
    {
        if (grid.CurrentCell is null || grid.CurrentCell.ReadOnly || grid.ReadOnly) return;
        if (grid.CurrentCell is DataGridViewCheckBoxCell) { Toggle(grid); return; }
        if (grid.CurrentCell is DataGridViewButtonCell)
        { ControlAccess.OnCellContentClick(grid, new DataGridViewCellEventArgs(grid.CurrentCell.ColumnIndex, grid.CurrentCell.RowIndex)); return; }
        if (grid.BeginEdit(selectAll) && grid.EditingControl is { } editor) editor.Focus();
    }
    public override bool PreviewKey(Control control, Keys keyData)
    {
        var grid = (DataGridView)control;
        if (!grid.IsCurrentCellInEditMode || grid.EditingControl is null) return false;
        if (keyData == Keys.Escape) { ControlAccess.CancelEdit(grid, true); grid.Focus(); return true; }
        if (keyData == Keys.Enter) { if (grid.EndEdit()) grid.Focus(); return true; }
        return false;
    }
    public override bool HandleCommandKey(Control control, Keys keyData)
    {
        var grid = (DataGridView)control;
        if (keyData != Keys.Escape || !grid.IsCurrentCellInEditMode) return false;
        if (ControlAccess.CancelEdit(grid, true)) grid.Focus();
        return true;
    }
    public override void HandleKey(Control control, Keys keyData)
    {
        var grid = (DataGridView)control;
        if ((keyData & Keys.Alt) != 0) return;
        GridState state = _states.GetOrCreateValue(grid);
        DataGridViewColumn[] columns = Columns(grid); DataGridViewRow[] rows = Rows(grid);
        int column = Math.Max(0, Array.FindIndex(columns, c => c.Index == grid.CurrentCellAddress.X));
        int row = Math.Max(0, Array.FindIndex(rows, r => r.Index == grid.CurrentCellAddress.Y));
        switch (keyData & Keys.KeyCode)
        {
            case Keys.Left: Move(grid, column - 1, row); break;
            case Keys.Right: Move(grid, column + 1, row); break;
            case Keys.Up: Move(grid, column, row - 1); break;
            case Keys.Down: Move(grid, column, row + 1); break;
            case Keys.Home: Move(grid, 0, (keyData & Keys.Control) != 0 ? 0 : row); break;
            case Keys.End: Move(grid, columns.Length - 1, (keyData & Keys.Control) != 0 ? rows.Length - 1 : row); break;
            case Keys.PageUp: Move(grid, column, row - state.Rows); break;
            case Keys.PageDown: Move(grid, column, row + state.Rows); break;
            case Keys.Enter: case Keys.F2: Edit(grid, true); break;
            case Keys.Space: if (grid.CurrentCell is DataGridViewCheckBoxCell) Toggle(grid); break;
        }
    }
    public override void HandleChar(Control control, char character)
    {
        if (char.IsControl(character)) return;
        var grid = (DataGridView)control;
        if (!grid.IsCurrentCellInEditMode) Edit(grid, true);
        if (grid.EditingControl is TextBox box) new TextBoxPresenter().HandleChar(box, character);
    }
    public override bool HandleScrollBar(Control control, Size size, Point cell)
    {
        var grid = (DataGridView)control;
        GridState state = _states.GetOrCreateValue(grid);
        if (!ScrollBar.TryScroll(cell, state.Area, state.RowOffsets[state.Top], state.Area.Height, state.RowOffsets[^1], out int next)) return false;
        int top = Array.BinarySearch(state.RowOffsets, next);
        if (top < 0) top = ~top - (next > state.RowOffsets[state.Top] ? 0 : 1);
        if (cell.Y == state.Area.Y) top = state.Top - 1;
        else if (cell.Y == state.Area.Bottom - 1) top = state.Top + 1;
        if (grid.EndEdit()) state.Top = Math.Clamp(top, 0, state.MaxTop);
        return true;
    }
    public override void HandleWheel(Control control, int delta)
    {
        var grid = (DataGridView)control;
        GridState state = _states.GetOrCreateValue(grid);
        if (grid.EndEdit()) state.Top = Math.Clamp(state.Top + (delta > 0 ? -3 : 3), 0, state.MaxTop);
    }
    public override void HandleClick(Control control, Size size, Point cell, MouseEventArgs e)
    {
        var grid = (DataGridView)control;
        GridState state = _states.GetOrCreateValue(grid);
        if (HandleScrollBar(control, size, cell)) return;
        var column = state.Columns.FirstOrDefault(c => cell.X >= c.X && cell.X < c.X + c.Width);
        if (column.Column is null) return;
        if (grid.ColumnHeadersVisible && cell.Y == state.Area.Y - 1)
        {
            ControlAccess.OnColumnHeaderMouseClick(grid, new DataGridViewCellMouseEventArgs(column.Column.Index, -1, e.X, e.Y, e));
            return;
        }
        DataGridViewRow[] rows = Rows(grid);
        int visible = state.VisibleRows.FindIndex(r => cell.Y >= r.Y && cell.Y < r.Y + r.Height);
        if (!state.Area.Contains(cell) || visible < 0 || !grid.EndEdit()) return;
        int row = state.VisibleRows[visible].Index;
        if (row >= rows.Length) return;
        grid.CurrentCell = rows[row].Cells[column.Column.Index];
        ControlAccess.OnCellClick(grid, new DataGridViewCellEventArgs(column.Column.Index, rows[row].Index));
        if (grid.IsDisposed) return;
        if (grid.CurrentCell is DataGridViewCheckBoxCell) Toggle(grid);
        else if (grid.CurrentCell is DataGridViewButtonCell) ControlAccess.OnCellContentClick(grid, new DataGridViewCellEventArgs(column.Column.Index, rows[row].Index));
        base.HandleClick(control, size, cell, e);
    }
    public override void HandleDoubleClick(Control control, Size size, Point cell, MouseEventArgs e)
    { Edit((DataGridView)control, true); if (!control.IsDisposed) base.HandleDoubleClick(control, size, cell, e); }
}
