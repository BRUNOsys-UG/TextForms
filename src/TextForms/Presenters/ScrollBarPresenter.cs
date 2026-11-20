using System.Runtime.CompilerServices;
using TextForms.Interop;
using TextForms.Terminal;
using NativeScrollBar = System.Windows.Forms.ScrollBar;

namespace TextForms.Presenters;

internal sealed class ScrollBarPresenter : ControlPresenter
{
    private sealed class State { public bool Pressed, Dragging; public int Offset; public long Wheel; }
    private readonly ConditionalWeakTable<NativeScrollBar, State> _states = new();
    private static bool Horizontal(NativeScrollBar bar) => bar is HScrollBar;
    private static bool Reversed(NativeScrollBar bar) => Horizontal(bar) && bar.RightToLeft == RightToLeft.Yes;
    private static int Limit(NativeScrollBar bar) => (int)Math.Clamp((long)bar.Maximum - Math.Max(0, bar.LargeChange - 1), bar.Minimum, bar.Maximum);
    private static int Axis(NativeScrollBar bar, Point point) => Horizontal(bar) ? point.X : point.Y;
    private static (int Track, int Thumb, int Start, int Travel) Geometry(NativeScrollBar bar, Size size)
    {
        int track = Math.Max(0, (Horizontal(bar) ? size.Width : size.Height) - 2);
        long range = (long)bar.Maximum - bar.Minimum + 1;
        int thumb = track == 0 ? 0 : Math.Clamp((int)(track * (long)Math.Max(1, bar.LargeChange) / range), 1, track);
        int travel = track - thumb;
        long span = (long)Limit(bar) - bar.Minimum;
        int position = span <= 0 ? 0 : (int)((Math.Clamp((long)bar.Value, bar.Minimum, Limit(bar)) - bar.Minimum) * travel / span);
        if (Reversed(bar)) position = travel - position;
        return (track, thumb, 1 + position, travel);
    }
    private static void Change(NativeScrollBar bar, ScrollEventType type, long value)
    {
        var args = new ScrollEventArgs(type, bar.Value, (int)Math.Clamp(value, bar.Minimum, Limit(bar)),
            Horizontal(bar) ? ScrollOrientation.HorizontalScroll : ScrollOrientation.VerticalScroll);
        ControlAccess.OnScroll(bar, args);
        if (!bar.IsDisposed) bar.Value = Math.Clamp(args.NewValue, bar.Minimum, bar.Maximum);
    }
    private static void Step(NativeScrollBar bar, bool increase, bool page)
    {
        if (Reversed(bar)) increase = !increase;
        Change(bar, page ? (increase ? ScrollEventType.LargeIncrement : ScrollEventType.LargeDecrement)
            : (increase ? ScrollEventType.SmallIncrement : ScrollEventType.SmallDecrement),
            (long)bar.Value + (increase ? 1L : -1L) * (page ? bar.LargeChange : bar.SmallChange));
    }
    public override void Paint(Control control, Canvas canvas, PaintContext context)
    {
        var bar = (NativeScrollBar)control;
        CellStyle style = context.StyleOf(bar);
        canvas.Fill(' ', style);
        bool horizontal = Horizontal(bar);
        int length = horizontal ? canvas.Size.Width : canvas.Size.Height;
        int cross = horizontal ? canvas.Size.Height / 2 : canvas.Size.Width / 2;
        var geometry = Geometry(bar, canvas.Size);
        void Draw(int axis, char glyph, CellStyle cell) => canvas.Set(horizontal ? axis : cross, horizontal ? cross : axis, glyph, cell);
        for (int index = 0; index < geometry.Track; index++) Draw(index + 1, context.Glyphs.ScrollTrack, style);
        Draw(0, horizontal ? context.Glyphs.ScrollLeft : context.Glyphs.ScrollUp, style);
        Draw(length - 1, horizontal ? context.Glyphs.ScrollRight : context.Glyphs.ScrollDown, style);
        CellStyle thumb = context.IsFocused(bar) ? style with { Attributes = style.Attributes | TextAttributes.Underline } : style;
        for (int index = 0; index < geometry.Thumb; index++) Draw(geometry.Start + index, context.Glyphs.ScrollThumb, thumb);
    }
    public override bool WantsKey(Control control, Keys keyData) => (keyData & Keys.KeyCode) is Keys.Left or Keys.Right or Keys.Up or Keys.Down or Keys.PageUp or Keys.PageDown or Keys.Home or Keys.End;
    public override void HandleKey(Control control, Keys keyData)
    {
        if ((keyData & (Keys.Control | Keys.Alt)) != 0) return;
        var bar = (NativeScrollBar)control;
        switch (keyData & Keys.KeyCode)
        {
            case Keys.Left: case Keys.Up: Step(bar, false, false); break;
            case Keys.Right: case Keys.Down: Step(bar, true, false); break;
            case Keys.PageUp: Step(bar, false, true); break;
            case Keys.PageDown: Step(bar, true, true); break;
            case Keys.Home: Change(bar, Reversed(bar) ? ScrollEventType.Last : ScrollEventType.First, Reversed(bar) ? Limit(bar) : bar.Minimum); break;
            case Keys.End: Change(bar, Reversed(bar) ? ScrollEventType.First : ScrollEventType.Last, Reversed(bar) ? bar.Minimum : Limit(bar)); break;
            default: return;
        }
        if (!bar.IsDisposed) Change(bar, ScrollEventType.EndScroll, bar.Value);
    }
    public override void HandleWheel(Control control, int delta)
    {
        var bar = (NativeScrollBar)control;
        State state = _states.GetOrCreateValue(bar);
        state.Wheel += delta;
        bool scrolled = false;
        while (Math.Abs(state.Wheel) >= 120 && !bar.IsDisposed)
        {
            bool increase = state.Wheel < 0;
            state.Wheel += increase ? 120 : -120;
            Step(bar, increase, false); scrolled = true;
        }
        if (scrolled && !bar.IsDisposed) Change(bar, ScrollEventType.EndScroll, bar.Value);
    }
    public override void HandleMouseDown(Control control, Size size, Point cell)
    {
        var bar = (NativeScrollBar)control;
        State state = _states.GetOrCreateValue(bar);
        var geometry = Geometry(bar, size);
        int coordinate = Axis(bar, cell), length = Horizontal(bar) ? size.Width : size.Height;
        state.Pressed = true;
        state.Dragging = coordinate >= geometry.Start && coordinate < geometry.Start + geometry.Thumb;
        state.Offset = coordinate - geometry.Start;
        if (state.Dragging) return;
        if (coordinate == 0) Step(bar, false, false);
        else if (coordinate == length - 1) Step(bar, true, false);
        else Step(bar, coordinate >= geometry.Start + geometry.Thumb, true);
    }
    private static int DragValue(NativeScrollBar bar, Size size, Point cell, int offset)
    {
        var geometry = Geometry(bar, size);
        int position = Math.Clamp(Axis(bar, cell) - 1 - offset, 0, geometry.Travel);
        if (Reversed(bar)) position = geometry.Travel - position;
        return geometry.Travel == 0 ? bar.Minimum : (int)(bar.Minimum + ((long)position * ((long)Limit(bar) - bar.Minimum) + geometry.Travel / 2) / geometry.Travel);
    }
    public override void HandleMouseMove(Control control, Size size, Point cell)
    {
        var bar = (NativeScrollBar)control;
        State state = _states.GetOrCreateValue(bar);
        if (bar.Enabled && state.Dragging) Change(bar, ScrollEventType.ThumbTrack, DragValue(bar, size, cell, state.Offset));
    }
    public override void HandleMouseUp(Control control, Size size, Point cell)
    {
        var bar = (NativeScrollBar)control;
        State state = _states.GetOrCreateValue(bar);
        bool pressed = state.Pressed, dragging = state.Dragging;
        state.Pressed = state.Dragging = false;
        if (!bar.Enabled || !pressed) return;
        if (dragging) Change(bar, ScrollEventType.ThumbPosition, DragValue(bar, size, cell, state.Offset));
        if (!bar.IsDisposed) Change(bar, ScrollEventType.EndScroll, bar.Value);
    }
}
