using System.Globalization;
using System.Runtime.CompilerServices;
using TextForms.Interop;
using TextForms.Terminal;

namespace TextForms.Presenters;

internal sealed class FieldEdit
{
    internal string? Buffer;
    internal int Caret, Anchor;
    internal void Start(string text) { Buffer = text; Anchor = 0; Caret = text.Length; }
    internal void Insert(string text, char value)
    {
        if (Buffer is null) Start(text);
        int start = Math.Min(Caret, Anchor), end = Math.Max(Caret, Anchor);
        Buffer = Buffer![..start] + value + Buffer[end..]; Caret = Anchor = start + 1;
    }
    internal bool Key(string text, Keys key)
    {
        if (key == (Keys.Control | Keys.A)) { Start(Buffer ?? text); return true; }
        if (key == Keys.Escape) { Buffer = null; return true; }
        if ((key & Keys.KeyCode) is not (Keys.Back or Keys.Delete or Keys.Home or Keys.End or Keys.Left or Keys.Right)) return false;
        if (Buffer is null) Start(text);
        int start = Math.Min(Caret, Anchor), end = Math.Max(Caret, Anchor);
        switch (key & Keys.KeyCode)
        {
            case Keys.Back: if (start == end) start = Math.Max(0, start - 1); break;
            case Keys.Delete: if (start == end) end = Math.Min(Buffer!.Length, end + 1); break;
            case Keys.Home: Caret = 0; break;
            case Keys.End: Caret = Buffer!.Length; break;
            case Keys.Left: Caret = Math.Max(0, Caret - 1); break;
            case Keys.Right: Caret = Math.Min(Buffer!.Length, Caret + 1); break;
        }
        if ((key & Keys.KeyCode) is Keys.Back or Keys.Delete)
        { Buffer = Buffer![..start] + Buffer[end..]; Caret = Anchor = start; }
        else if ((key & Keys.Shift) == 0) Anchor = Caret;
        return true;
    }
}

internal static class ValueField
{
    internal static Canvas Draw(Control control, Canvas canvas, PaintContext context)
    {
        CellStyle style = context.StyleOf(control);
        canvas.Fill(' ', style);
        if (canvas.Size.Height >= 3 && canvas.Size.Width >= 3)
        { context.DrawFrame(canvas, canvas.Bounds, context.Glyphs.FieldBorder, style, false); return canvas.Slice(new Rectangle(1, 1, canvas.Size.Width - 2, canvas.Size.Height - 2)); }
        canvas.Set(0, 0, context.Glyphs.FieldLeft, style);
        canvas.Set(canvas.Size.Width - 1, 0, context.Glyphs.FieldRight, style);
        return canvas.Slice(new Rectangle(1, 0, Math.Max(0, canvas.Size.Width - 2), Math.Max(1, canvas.Size.Height)));
    }
    internal static void Text(Control control, Canvas canvas, PaintContext context, FieldEdit edit, string text, string suffix)
    {
        CellStyle style = context.StyleOf(control);
        int row = Math.Max(0, canvas.Size.Height / 2), width = Math.Max(0, canvas.Size.Width - suffix.Length - 1);
        string value = edit.Buffer ?? text;
        int start = edit.Buffer is not null ? Math.Max(0, edit.Caret - width + 1) : 0;
        start = Math.Min(start, value.Length);
        canvas.DrawText(0, row, value.AsSpan(start, Math.Min(width, value.Length - start)), style);
        canvas.DrawText(Math.Max(0, canvas.Size.Width - suffix.Length), row, suffix, style);
        if (context.IsFocused(control)) context.SetCursor(canvas, new Point(Math.Min(Math.Max(0, width - 1), edit.Buffer is not null ? edit.Caret - start : 0), row));
    }
}

internal sealed class NumericUpDownPresenter : ControlPresenter
{
    private readonly ConditionalWeakTable<NumericUpDown, FieldEdit> _edits = new();
    private FieldEdit Edit(NumericUpDown number) => _edits.GetValue(number, n =>
    {
        var edit = new FieldEdit();
        n.Validating += (_, e) => { if (!Commit(n, edit)) e.Cancel = true; };
        return edit;
    });
    private static bool Commit(NumericUpDown number, FieldEdit edit)
    {
        if (edit.Buffer is null) return true;
        decimal value;
        if (number.Hexadecimal)
        { if (!long.TryParse(edit.Buffer, NumberStyles.HexNumber, CultureInfo.CurrentCulture, out long hex)) return false; value = hex; }
        else if (!decimal.TryParse(edit.Buffer, NumberStyles.Number, CultureInfo.CurrentCulture, out value)) return false;
        edit.Buffer = null;
        number.Value = Math.Clamp(value, number.Minimum, number.Maximum);
        return true;
    }
    public override Rectangle GetCellBounds(Control control, CellMetrics metrics) => metrics.ToLine(control.Bounds, metrics.ControlRows);
    public override void Paint(Control control, Canvas canvas, PaintContext context)
    {
        var number = (NumericUpDown)control;
        ValueField.Text(number, ValueField.Draw(number, canvas, context), context, Edit(number), number.Text, $"{context.Glyphs.ScrollUp}{context.Glyphs.ScrollDown}");
    }
    public override bool WantsKey(Control control, Keys keyData) => (keyData & Keys.KeyCode) is Keys.Up or Keys.Down or Keys.Enter or Keys.Left or Keys.Right or Keys.Back or Keys.Delete or Keys.Home or Keys.End;
    public override bool WantsChar(Control control, char character) => true;
    public override void HandleKey(Control control, Keys keyData)
    {
        var number = (NumericUpDown)control;
        if ((keyData & Keys.Alt) != 0) return;
        FieldEdit edit = Edit(number);
        if (keyData == Keys.Enter) { Commit(number, edit); return; }
        if (keyData is Keys.Up or Keys.Down && number.InterceptArrowKeys)
        { if (!Commit(number, edit)) return; if (keyData == Keys.Up) number.UpButton(); else number.DownButton(); return; }
        if (!number.ReadOnly) edit.Key(number.Text, keyData);
    }
    public override void HandleChar(Control control, char character)
    {
        var number = (NumericUpDown)control;
        if (!number.ReadOnly && !char.IsControl(character)) Edit(number).Insert(number.Text, character);
    }
    public override void HandleWheel(Control control, int delta)
    {
        var number = (NumericUpDown)control;
        if (!Commit(number, Edit(number))) return;
        if (delta > 0) number.UpButton(); else number.DownButton();
    }
    public override void HandleClick(Control control, Size size, Point cell, MouseEventArgs e)
    {
        var number = (NumericUpDown)control;
        if (cell.X >= size.Width - 3 && cell.X < size.Width - 1)
        { if (!Commit(number, Edit(number))) return; if (cell.X == size.Width - 3) number.UpButton(); else number.DownButton(); }
        else if (!number.ReadOnly) Edit(number).Start(number.Text);
        base.HandleClick(control, size, cell, e);
    }
}

internal sealed class DateTimePickerPresenter : ControlPresenter
{
    private sealed class DateState { internal readonly FieldEdit Edit = new(); internal int Part; }
    private readonly ConditionalWeakTable<DateTimePicker, DateState> _states = new();
    private DateState State(DateTimePicker picker) => _states.GetValue(picker, p =>
    {
        var state = new DateState();
        p.Validating += (_, e) => { if (!Commit(p, state.Edit)) e.Cancel = true; };
        return state;
    });
    private static string Text(DateTimePicker picker) => picker.Value.ToString(picker.Format switch
    { DateTimePickerFormat.Short => "d", DateTimePickerFormat.Long => "D", DateTimePickerFormat.Time => "T", _ => picker.CustomFormat ?? "d" }, CultureInfo.CurrentCulture);
    private static bool Commit(DateTimePicker picker, FieldEdit edit)
    {
        if (edit.Buffer is null) return true;
        if (!DateTime.TryParse(edit.Buffer, CultureInfo.CurrentCulture, DateTimeStyles.None, out DateTime date)) return false;
        if (picker.Format == DateTimePickerFormat.Time) date = picker.Value.Date + date.TimeOfDay;
        if (date < picker.MinDate || date > picker.MaxDate) return false;
        edit.Buffer = null; picker.Value = date; return true;
    }
    public override Rectangle GetCellBounds(Control control, CellMetrics metrics) => metrics.ToLine(control.Bounds, metrics.ControlRows);
    public override void Paint(Control control, Canvas canvas, PaintContext context)
    {
        var picker = (DateTimePicker)control;
        Canvas inner = ValueField.Draw(picker, canvas, context);
        if (picker.ShowCheckBox)
        {
            inner.DrawText(0, inner.Size.Height / 2, picker.Checked ? "[X]" : "[ ]", context.StyleOf(picker));
            inner = inner.Slice(new Rectangle(Math.Min(4, inner.Size.Width), 0, Math.Max(0, inner.Size.Width - 4), inner.Size.Height));
        }
        DateState state = State(picker);
        string suffix = picker.ShowUpDown ? $"{context.Glyphs.ScrollUp}{context.Glyphs.ScrollDown}" : context.Glyphs.DropDownArrow.ToString();
        if (context.IsFocused(picker) && state.Edit.Buffer is null)
        {
            string part = picker.Format == DateTimePickerFormat.Time
                ? new[] { "Std", "Min", "Sek" }[state.Part] : new[] { "Tag", "Mon", "Jahr" }[state.Part];
            suffix = part + " " + suffix;
        }
        ValueField.Text(picker, inner, context, state.Edit, Text(picker), suffix);
    }
    public override bool WantsKey(Control control, Keys keyData) => (keyData & Keys.KeyCode) is Keys.Up or Keys.Down or Keys.Left or Keys.Right or Keys.F4 or Keys.Enter or Keys.Space or Keys.Back or Keys.Delete;
    public override bool WantsChar(Control control, char character) => true;
    public override void HandleChar(Control control, char character)
    {
        var picker = (DateTimePicker)control;
        if (!char.IsControl(character) && character != ' ') State(picker).Edit.Insert(Text(picker), character);
    }
    private void Step(DateTimePicker picker, int direction)
    {
        DateState state = State(picker);
        if (!Commit(picker, state.Edit)) return;
        DateTime value = picker.Value;
        try
        {
            value = picker.Format == DateTimePickerFormat.Time ? state.Part switch
                { 0 => value.AddHours(direction), 1 => value.AddMinutes(direction), _ => value.AddSeconds(direction) }
                : state.Part switch { 0 => value.AddDays(direction), 1 => value.AddMonths(direction), _ => value.AddYears(direction) };
            picker.Value = value < picker.MinDate ? picker.MinDate : value > picker.MaxDate ? picker.MaxDate : value;
        }
        catch (ArgumentOutOfRangeException) { }
    }
    public override void HandleKey(Control control, Keys keyData)
    {
        var picker = (DateTimePicker)control;
        DateState state = State(picker);
        if (keyData == Keys.F4 || keyData == (Keys.Alt | Keys.Down)) { Open(picker); return; }
        if (keyData == Keys.Space && picker.ShowCheckBox) { picker.Checked = !picker.Checked; return; }
        if (keyData == Keys.Enter) { Commit(picker, state.Edit); return; }
        if (keyData is Keys.Up or Keys.Down) { Step(picker, keyData == Keys.Up ? 1 : -1); return; }
        if (state.Edit.Buffer is null && keyData is Keys.Left or Keys.Right) { state.Part = (state.Part + (keyData == Keys.Right ? 1 : 2)) % 3; return; }
        state.Edit.Key(Text(picker), keyData);
    }
    public override void HandleWheel(Control control, int delta) => Step((DateTimePicker)control, delta > 0 ? 1 : -1);
    public override void HandleClick(Control control, Size size, Point cell, MouseEventArgs e)
    {
        var picker = (DateTimePicker)control;
        if (picker.ShowCheckBox && cell.X is >= 1 and <= 3) picker.Checked = !picker.Checked;
        else if (cell.X >= size.Width - (picker.ShowUpDown ? 3 : 2) && cell.X < size.Width - 1)
        { if (picker.ShowUpDown) Step(picker, cell.X == size.Width - 3 ? 1 : -1); else Open(picker); }
        else State(picker).Edit.Start(Text(picker));
        if (!picker.IsDisposed) base.HandleClick(control, size, cell, e);
    }
    private void Open(DateTimePicker picker)
    {
        if (picker.ShowUpDown || !Commit(picker, State(picker).Edit)) return;
        ControlAccess.OnDropDown(picker, EventArgs.Empty);
        if (picker.IsDisposed) return;
        try
        {
            using var form = new ControlDropDownForm(picker, new Size(30, 11))
            {
                AutoScaleMode = AutoScaleMode.None, FormBorderStyle = FormBorderStyle.None,
                ShowInTaskbar = false, StartPosition = FormStartPosition.Manual,
            };
            var calendar = new MonthCalendar { MinDate = picker.MinDate, MaxDate = picker.MaxDate, MaxSelectionCount = 1, Location = Point.Empty };
            calendar.SetDate(picker.Value.Date);
            form.Controls.Add(calendar);
            calendar.DateSelected += (_, _) => form.DialogResult = DialogResult.OK;
            form.ActiveControl = calendar;
            if (form.ShowDialog(picker.FindForm()) == DialogResult.OK && !picker.IsDisposed)
            {
                DateTime chosen = calendar.SelectionStart.Date + picker.Value.TimeOfDay;
                picker.Value = chosen < picker.MinDate ? picker.MinDate : chosen > picker.MaxDate ? picker.MaxDate : chosen;
            }
        }
        finally { if (!picker.IsDisposed) ControlAccess.OnCloseUp(picker, EventArgs.Empty); }
    }
}
