using System.Runtime.CompilerServices;
using TextForms.Interop;
using TextForms.Terminal;

namespace TextForms.Presenters;

internal sealed class TrackBarPresenter : ControlPresenter
{
    private sealed class TrackState { public bool Dragging; }
    private readonly ConditionalWeakTable<TrackBar, TrackState> _states = new();
    private static bool Reversed(TrackBar track) => track.Orientation == Orientation.Vertical || track.RightToLeft == RightToLeft.Yes;
    private static int Length(TrackBar track, Size size) => Math.Max(1, (track.Orientation == Orientation.Horizontal ? size.Width : size.Height) - 2);
    private static int Position(TrackBar track, int length, long value)
    {
        long range = (long)track.Maximum - track.Minimum;
        int position = range == 0 ? 0 : (int)((value - track.Minimum) * Math.Max(0, length - 1) / range);
        return Reversed(track) ? length - 1 - position : position;
    }
    private static int ValueAt(TrackBar track, int length, int position)
    {
        position = Math.Clamp(position, 0, length - 1);
        if (Reversed(track)) position = length - 1 - position;
        long range = (long)track.Maximum - track.Minimum;
        return length <= 1 ? track.Minimum : (int)(track.Minimum + (position * range + (length - 1) / 2) / (length - 1));
    }
    private static void Change(TrackBar track, long value)
    {
        int next = (int)Math.Clamp(value, track.Minimum, track.Maximum);
        if (next == track.Value) return;
        // The native window updates the cached value, then raises Scroll and ValueChanged.
        ControlAccess.SetTrackBarValue(track, next);
        ControlAccess.OnScroll(track, EventArgs.Empty);
        if (!track.IsDisposed) ControlAccess.OnValueChanged(track, EventArgs.Empty);
    }
    public override void Paint(Control control, Canvas canvas, PaintContext context)
    {
        var track = (TrackBar)control;
        CellStyle style = context.StyleOf(track);
        canvas.Fill(' ', style);
        bool horizontal = track.Orientation == Orientation.Horizontal;
        int length = Length(track, canvas.Size), line = horizontal ? canvas.Size.Height / 2 : canvas.Size.Width / 2;
        for (int position = 0; position < length; position++)
            canvas.Set(horizontal ? position + 1 : line, horizontal ? line : position + 1, horizontal ? '─' : '│', style);
        canvas.Set(horizontal ? 0 : line, horizontal ? line : 0, horizontal ? '[' : '┬', style);
        canvas.Set(horizontal ? canvas.Size.Width - 1 : line, horizontal ? line : canvas.Size.Height - 1, horizontal ? ']' : '┴', style);
        void Tick(int position)
        {
            if (track.TickStyle is TickStyle.TopLeft or TickStyle.Both)
                canvas.Set(horizontal ? position + 1 : line - 1, horizontal ? line - 1 : position + 1, horizontal ? '│' : '─', style);
            if (track.TickStyle is TickStyle.BottomRight or TickStyle.Both)
                canvas.Set(horizontal ? position + 1 : line + 1, horizontal ? line + 1 : position + 1, horizontal ? '│' : '─', style);
        }
        if (track.TickStyle != TickStyle.None)
        {
            long range = (long)track.Maximum - track.Minimum;
            long ticks = track.TickFrequency <= 0 ? 0 : range / track.TickFrequency;
            if (ticks >= length) for (int position = 0; position < length; position++) Tick(position);
            else
            {
                for (long tick = 0; tick <= ticks; tick++) Tick(Position(track, length, track.Minimum + tick * track.TickFrequency));
                Tick(Position(track, length, track.Maximum));
            }
        }
        int thumb = Position(track, length, track.Value);
        CellStyle thumbStyle = context.IsFocused(track)
            ? style with { Foreground = context.Theme.SelectionText, Background = context.Theme.SelectionBackground, Attributes = style.Attributes | TextAttributes.Underline }
            : style;
        canvas.Set(horizontal ? thumb + 1 : line, horizontal ? line : thumb + 1, '█', thumbStyle);
    }
    public override bool WantsKey(Control control, Keys keyData) => (keyData & Keys.KeyCode) is Keys.Left or Keys.Right or Keys.Up or Keys.Down or Keys.PageUp or Keys.PageDown or Keys.Home or Keys.End;
    public override void HandleKey(Control control, Keys keyData)
    {
        if ((keyData & (Keys.Control | Keys.Alt)) != 0) return;
        var track = (TrackBar)control;
        int direction = Reversed(track) ? -1 : 1;
        long next = (keyData & Keys.KeyCode) switch
        {
            Keys.Left or Keys.Up => (long)track.Value - (long)direction * track.SmallChange,
            Keys.Right or Keys.Down => (long)track.Value + (long)direction * track.SmallChange,
            Keys.PageUp => (long)track.Value - (long)direction * track.LargeChange,
            Keys.PageDown => (long)track.Value + (long)direction * track.LargeChange,
            Keys.Home => Reversed(track) ? track.Maximum : track.Minimum,
            Keys.End => Reversed(track) ? track.Minimum : track.Maximum,
            _ => track.Value,
        };
        Change(track, next);
    }
    public override void HandleWheel(Control control, int delta)
    {
        if (delta == 0 || (Control.ModifierKeys & (Keys.Shift | Keys.Alt)) != 0) return;
        var track = (TrackBar)control;
        Change(track, (long)track.Value + Math.Sign(delta) * (long)track.SmallChange);
    }
    public override void HandleMouseDown(Control control, Size size, Point cell)
    {
        var track = (TrackBar)control;
        int length = Length(track, size), coordinate = (track.Orientation == Orientation.Horizontal ? cell.X : cell.Y) - 1;
        int thumb = Position(track, length, track.Value);
        _states.GetOrCreateValue(track).Dragging = coordinate == thumb;
        if (coordinate == thumb) return;
        int target = ValueAt(track, length, coordinate);
        int direction = Math.Sign((long)target - track.Value);
        long step = (long)track.Value + (long)direction * track.LargeChange;
        Change(track, direction > 0 ? Math.Min(step, target) : Math.Max(step, target));
    }
    public override void HandleMouseMove(Control control, Size size, Point cell)
    {
        var track = (TrackBar)control;
        if (!track.Enabled || !_states.GetOrCreateValue(track).Dragging) return;
        int coordinate = (track.Orientation == Orientation.Horizontal ? cell.X : cell.Y) - 1;
        Change(track, ValueAt(track, Length(track, size), coordinate));
    }
    public override void HandleMouseUp(Control control, Size size, Point cell)
    {
        HandleMouseMove(control, size, cell);
        _states.GetOrCreateValue((TrackBar)control).Dragging = false;
    }
}
