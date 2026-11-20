using System.Globalization;
using System.Runtime.CompilerServices;
using TextForms.Interop;
using TextForms.Terminal;

namespace TextForms.Presenters;

internal sealed class MonthCalendarPresenter : ControlPresenter
{
    private sealed class CalendarState { public DateTime Month, LastSelection, LastEnd, Anchor, Focus; }
    private readonly ConditionalWeakTable<MonthCalendar, CalendarState> _states = new();
    private CalendarState State(MonthCalendar calendar)
    {
        CalendarState state = _states.GetOrCreateValue(calendar);
        if (state.LastSelection != calendar.SelectionStart || state.LastEnd != calendar.SelectionEnd)
        {
            state.Month = new DateTime(calendar.SelectionStart.Year, calendar.SelectionStart.Month, 1);
            state.LastSelection = calendar.SelectionStart; state.LastEnd = calendar.SelectionEnd;
            state.Anchor = calendar.SelectionStart; state.Focus = calendar.SelectionEnd;
        }
        return state;
    }
    private static DayOfWeek FirstDay(MonthCalendar calendar) => calendar.FirstDayOfWeek switch
    {
        Day.Monday => DayOfWeek.Monday, Day.Tuesday => DayOfWeek.Tuesday,
        Day.Wednesday => DayOfWeek.Wednesday, Day.Thursday => DayOfWeek.Thursday,
        Day.Friday => DayOfWeek.Friday, Day.Saturday => DayOfWeek.Saturday,
        Day.Sunday => DayOfWeek.Sunday, _ => CultureInfo.CurrentCulture.DateTimeFormat.FirstDayOfWeek,
    };
    private static int Offset(MonthCalendar calendar, DateTime month) => ((int)month.DayOfWeek - (int)FirstDay(calendar) + 7) % 7;
    public override Rectangle GetCellBounds(Control control, CellMetrics metrics)
    {
        var calendar = (MonthCalendar)control;
        if (calendar.Parent is ControlDropDownForm dropDown)
            return new Rectangle(Point.Empty, dropDown.CellSize);
        Rectangle bounds = metrics.ToCells(control.Bounds);
        // Native pixels leave only two cells per day after conversion. Calendar dates
        // need their own spacing, including the optional week-number column.
        bounds.Width = Math.Max(bounds.Width, 2 + (calendar.ShowWeekNumbers ? 4 : 0) + 7 * 4);
        bounds.Height = Math.Max(bounds.Height, calendar.ShowToday ? 11 : 10);
        return bounds;
    }
    public override void Paint(Control control, Canvas canvas, PaintContext context)
    {
        var calendar = (MonthCalendar)control;
        CalendarState state = State(calendar);
        CellStyle style = context.StyleOf(calendar);
        canvas.Fill(' ', style);
        if (canvas.Size.Width < 3 || canvas.Size.Height < 3) return;
        context.DrawFrame(canvas, canvas.Bounds, context.Glyphs.FieldBorder, style, false);
        Canvas inner = canvas.Slice(new Rectangle(1, 1, canvas.Size.Width - 2, canvas.Size.Height - 2));
        inner.Set(0, 0, '◀', style); inner.Set(inner.Size.Width - 1, 0, '▶', style);
        string month = state.Month.ToString("MMMM yyyy", CultureInfo.CurrentCulture);
        inner.DrawText(Math.Max(1, (inner.Size.Width - month.Length) / 2), 0, month.AsSpan(0, Math.Min(month.Length, Math.Max(0, inner.Size.Width - 2))), style);
        int weekWidth = calendar.ShowWeekNumbers ? 4 : 0;
        int columnWidth = Math.Max(2, (inner.Size.Width - weekWidth) / 7);
        if (weekWidth > 0)
        {
            inner.DrawText(0, 1, "KW", style);
            for (int row = 1; row < Math.Min(inner.Size.Height, 8); row++) inner.Set(weekWidth - 1, row, '│', style);
        }
        var format = CultureInfo.CurrentCulture.DateTimeFormat;
        for (int column = 0; column < 7; column++)
        {
            string day = format.GetAbbreviatedDayName((DayOfWeek)(((int)FirstDay(calendar) + column) % 7));
            int length = Math.Min(day.Length, columnWidth - 1);
            inner.DrawText(weekWidth + column * columnWidth + (columnWidth - length) / 2, 1, day.AsSpan(0, length), style);
        }
        int offset = Offset(calendar, state.Month), count = DateTime.DaysInMonth(state.Month.Year, state.Month.Month);
        if (weekWidth > 0)
            for (int row = 0; row < 6; row++)
            {
                DateTime date = state.Month.AddDays(row * 7 - offset);
                inner.DrawText(0, row + 2, format.Calendar.GetWeekOfYear(date, format.CalendarWeekRule, FirstDay(calendar)).ToString("00", CultureInfo.InvariantCulture), style);
            }
        for (int day = 1; day <= count; day++)
        {
            DateTime date = state.Month.AddDays(day - 1);
            int index = offset + day - 1, row = 2 + index / 7;
            bool valid = date >= calendar.MinDate.Date && date <= calendar.MaxDate.Date;
            CellStyle cell = !valid ? style with { Foreground = context.Theme.DisabledText }
                : date >= calendar.SelectionStart.Date && date <= calendar.SelectionEnd.Date
                ? style with { Foreground = context.Theme.SelectionText, Background = context.Theme.SelectionBackground } : style;
            if (calendar.ShowTodayCircle && date == calendar.TodayDate.Date) cell = cell with { Attributes = cell.Attributes | TextAttributes.Underline };
            if (calendar.BoldedDates.Any(d => d.Date == date) || calendar.AnnuallyBoldedDates.Any(d => d.Month == date.Month && d.Day == date.Day) || calendar.MonthlyBoldedDates.Any(d => d.Day == date.Day))
                cell = cell with { Attributes = cell.Attributes | TextAttributes.Bold };
            inner.DrawText(weekWidth + index % 7 * columnWidth + (columnWidth - 2) / 2, row, day.ToString("00", CultureInfo.InvariantCulture), cell);
        }
        if (calendar.ShowToday && inner.Size.Height > 8) inner.DrawText(0, inner.Size.Height - 1, "Heute: " + calendar.TodayDate.ToString("d", CultureInfo.CurrentCulture), style);
    }
    public override bool WantsKey(Control control, Keys keyData) => (keyData & Keys.KeyCode) is Keys.Up or Keys.Down or Keys.Left or Keys.Right or Keys.Home or Keys.End or Keys.PageUp or Keys.PageDown or Keys.Enter or Keys.Space;
    private static void Select(MonthCalendar calendar, DateTime date, bool extend, CalendarState state)
    {
        date = date < calendar.MinDate.Date ? calendar.MinDate.Date : date > calendar.MaxDate.Date ? calendar.MaxDate.Date : date.Date;
        if (!extend) { calendar.SetDate(date); state.Anchor = date; }
        else
        {
            double distance = Math.Clamp((date - state.Anchor).TotalDays, -(calendar.MaxSelectionCount - 1), calendar.MaxSelectionCount - 1);
            date = state.Anchor.AddDays(distance);
            calendar.SetSelectionRange(date < state.Anchor ? date : state.Anchor, date > state.Anchor ? date : state.Anchor);
        }
        state.Focus = date;
        state.LastSelection = calendar.SelectionStart; state.LastEnd = calendar.SelectionEnd;
        state.Month = new DateTime(date.Year, date.Month, 1);
    }
    public override void HandleKey(Control control, Keys keyData)
    {
        var calendar = (MonthCalendar)control;
        CalendarState state = State(calendar);
        DateTime date = state.Focus;
        if (keyData is Keys.Enter or Keys.Space) { ControlAccess.OnDateSelected(calendar, new DateRangeEventArgs(calendar.SelectionStart, calendar.SelectionEnd)); return; }
        try
        {
            DateTime target = (keyData & Keys.KeyCode) switch
            {
                Keys.Left => date.AddDays(-1), Keys.Right => date.AddDays(1), Keys.Up => date.AddDays(-7), Keys.Down => date.AddDays(7),
                Keys.PageUp => (keyData & Keys.Control) != 0 ? date.AddYears(-1) : date.AddMonths(-1),
                Keys.PageDown => (keyData & Keys.Control) != 0 ? date.AddYears(1) : date.AddMonths(1),
                Keys.Home => new DateTime(date.Year, date.Month, 1), Keys.End => new DateTime(date.Year, date.Month, DateTime.DaysInMonth(date.Year, date.Month)), _ => date,
            };
            Select(calendar, target, (keyData & Keys.Shift) != 0, state);
        }
        catch (ArgumentOutOfRangeException) { }
    }
    private void MoveMonth(MonthCalendar calendar, int direction)
    {
        CalendarState state = State(calendar);
        try
        {
            DateTime month = state.Month.AddMonths(direction);
            if (month <= calendar.MaxDate && month.AddMonths(1).AddDays(-1) >= calendar.MinDate) state.Month = month;
        }
        catch (ArgumentOutOfRangeException) { }
    }
    public override void HandleWheel(Control control, int delta) => MoveMonth((MonthCalendar)control, delta > 0 ? -1 : 1);
    public override void HandleClick(Control control, Size size, Point cell, MouseEventArgs e)
    {
        var calendar = (MonthCalendar)control;
        CalendarState state = State(calendar);
        int x = cell.X - 1, y = cell.Y - 1, width = size.Width - 2, height = size.Height - 2;
        if (y == 0) { MoveMonth(calendar, x < width / 2 ? -1 : 1); return; }
        if (calendar.ShowToday && y == height - 1 && height > 8) { Select(calendar, calendar.TodayDate, false, state); return; }
        int weekWidth = calendar.ShowWeekNumbers ? 4 : 0, columnWidth = Math.Max(2, (width - weekWidth) / 7);
        int column = (x - weekWidth) / columnWidth;
        if (x < weekWidth || column >= 7 || y < 2 || y > 7) return;
        int day = (y - 2) * 7 + column - Offset(calendar, state.Month) + 1;
        if (day < 1 || day > DateTime.DaysInMonth(state.Month.Year, state.Month.Month)) return;
        DateTime date = state.Month.AddDays(day - 1);
        if (date < calendar.MinDate.Date || date > calendar.MaxDate.Date) return;
        Select(calendar, date, (Control.ModifierKeys & Keys.Shift) != 0, state);
        ControlAccess.OnDateSelected(calendar, new DateRangeEventArgs(calendar.SelectionStart, calendar.SelectionEnd));
        if (!calendar.IsDisposed) base.HandleClick(control, size, cell, e);
    }
}
