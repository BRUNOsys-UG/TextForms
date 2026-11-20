using TextForms.Terminal;
using Xunit;

namespace TextForms.Tests;

public sealed class TrackBarTests
{
    [Theory]
    [InlineData(Orientation.Horizontal, RightToLeft.No)]
    [InlineData(Orientation.Horizontal, RightToLeft.Yes)]
    [InlineData(Orientation.Vertical, RightToLeft.No)]
    public void KeyboardUpdatesActualValueAndRaisesScrollBeforeValueChanged(Orientation orientation, RightToLeft rtl)
    {
        using var tui = new Tui();
        tui.Terminal.Size = new Size(100, 50);
        using var form = new Form { AutoScaleMode = AutoScaleMode.None, ClientSize = new Size(300, 240) };
        var track = new TrackBar { Orientation = orientation, AutoSize = false, RightToLeft = rtl, Minimum = 0, Maximum = 100, SmallChange = 2, LargeChange = 10, Value = 50 };
        track.Bounds = orientation == Orientation.Horizontal ? new Rectangle(14, 15, 210, 45) : new Rectangle(14, 15, 45, 210);
        form.Controls.Add(track);
        tui.Session.Show(form);
        track.Focus();
        var events = new List<string>();
        track.Scroll += (_, _) => events.Add($"scroll {track.Value}");
        track.ValueChanged += (_, _) => events.Add($"value {track.Value}");
        track.Value = 52;
        Assert.Equal(new[] { "value 52" }, events);
        events.Clear();
        bool reversed = orientation == Orientation.Vertical || rtl == RightToLeft.Yes;
        tui.Terminal.Press(orientation == Orientation.Vertical ? ConsoleKey.UpArrow : reversed ? ConsoleKey.LeftArrow : ConsoleKey.RightArrow);
        tui.Pump();
        Assert.Equal(54, track.Value);
        Assert.Equal(new[] { "scroll 54", "value 54" }, events);
        tui.Terminal.Press(reversed ? ConsoleKey.PageUp : ConsoleKey.PageDown);
        tui.Pump();
        Assert.Equal(64, track.Value);
        tui.Terminal.Press(reversed ? ConsoleKey.Home : ConsoleKey.End);
        tui.Pump();
        Assert.Equal(100, track.Value);
        int count = events.Count;
        tui.Terminal.Press(reversed ? ConsoleKey.Home : ConsoleKey.End);
        tui.Pump();
        Assert.Equal(count, events.Count);
        Tui.AssertNoHandles(form);
    }

    [Theory]
    [InlineData(Orientation.Horizontal, LayoutDensity.Compact)]
    [InlineData(Orientation.Horizontal, LayoutDensity.Roomy)]
    [InlineData(Orientation.Vertical, LayoutDensity.Compact)]
    [InlineData(Orientation.Vertical, LayoutDensity.Roomy)]
    public void ThumbCanBeDraggedAndTrackClicksUseLargeChange(Orientation orientation, LayoutDensity density)
    {
        using var tui = new Tui(new TextFormsOptions { Density = density });
        tui.Terminal.Size = new Size(100, 60);
        using var form = new Form { AutoScaleMode = AutoScaleMode.None, ClientSize = new Size(300, 240) };
        var track = new TrackBar { Orientation = orientation, AutoSize = false, Maximum = 100, Value = 50, LargeChange = 10, TickFrequency = 10 };
        track.Bounds = orientation == Orientation.Horizontal ? new Rectangle(14, 15, 210, 45) : new Rectangle(14, 15, 45, 210);
        form.Controls.Add(track);
        tui.Session.Show(form);
        tui.Pump();
        Rectangle bounds = tui.Session.GetScreenBounds(track)!.Value;
        Point thumb = tui.Find("█");
        Point maximum = orientation == Orientation.Horizontal ? new Point(bounds.Right - 2, thumb.Y) : new Point(thumb.X, bounds.Top + 1);
        var values = new List<int>();
        track.Scroll += (_, _) => values.Add(track.Value);
        tui.Terminal.Enqueue(new MouseInputEvent(thumb, MouseAction.Down, MouseButton.Left))
            .Enqueue(new MouseInputEvent(maximum, MouseAction.Move, MouseButton.Left))
            .Enqueue(new MouseInputEvent(maximum, MouseAction.Up, MouseButton.Left));
        tui.Pump();
        Assert.Equal(100, track.Value);
        Assert.Equal(new[] { 100 }, values);
        Point minimum = orientation == Orientation.Horizontal ? new Point(bounds.Left + 1, thumb.Y) : new Point(thumb.X, bounds.Bottom - 2);
        tui.Terminal.Click(minimum.X, minimum.Y);
        tui.Pump();
        Assert.Equal(90, track.Value);
        thumb = tui.Find("█");
        Point outside = orientation == Orientation.Horizontal ? new Point(bounds.Left - 10, thumb.Y) : new Point(thumb.X, bounds.Bottom + 10);
        tui.Terminal.Enqueue(new MouseInputEvent(thumb, MouseAction.Down, MouseButton.Left))
            .Enqueue(new MouseInputEvent(outside, MouseAction.Move, MouseButton.Left))
            .Enqueue(new MouseInputEvent(outside, MouseAction.Up, MouseButton.Left));
        tui.Pump();
        Assert.Equal(0, track.Value);
        Tui.AssertNoHandles(form);
    }

    [Fact]
    public void FullIntegerRangeAndSingleValueRangeDoNotOverflow()
    {
        using var tui = new Tui();
        using var form = new Form();
        var track = new TrackBar { Minimum = int.MinValue, Maximum = int.MaxValue, Value = 0, LargeChange = int.MaxValue, Width = 210 };
        form.Controls.Add(track);
        tui.Session.Show(form);
        tui.Terminal.Press(ConsoleKey.PageDown).Press(ConsoleKey.PageDown);
        tui.Pump();
        Assert.Equal(int.MaxValue, track.Value);
        track.SetRange(7, 7);
        tui.Terminal.Press(ConsoleKey.LeftArrow).Press(ConsoleKey.End);
        tui.Pump();
        Assert.Equal(7, track.Value);
    }

    [Fact]
    public void DemoUsesRealTrackBarAndDisplaysItsCurrentValue()
    {
        using var tui = new Tui();
        tui.Terminal.Size = new Size(110, 40);
        using var form = new RetroForms.ControlsForm();
        tui.Session.Show(form);
        var track = Assert.IsType<TrackBar>(form.Controls.Find("Level", true).Single());
        track.Focus();
        tui.Terminal.Press(ConsoleKey.RightArrow);
        tui.Pump();
        Assert.Equal(51, track.Value);
        Assert.Contains("Regler: 51", tui.Screen);
        Assert.Contains("█", tui.Screen);
        Tui.AssertNoHandles(form);
    }
}
