using TextForms.Terminal;
using Xunit;
using NativeScrollBar = System.Windows.Forms.ScrollBar;

namespace TextForms.Tests;

public sealed class StandaloneScrollBarTests
{
    [Theory]
    [InlineData(false, LayoutDensity.Compact)]
    [InlineData(false, LayoutDensity.Roomy)]
    [InlineData(true, LayoutDensity.Compact)]
    [InlineData(true, LayoutDensity.Roomy)]
    public void NestedScrollBarSupportsArrowsPagesAndCapturedDragging(bool vertical, LayoutDensity density)
    {
        using var tui = new Tui(new TextFormsOptions { Density = density });
        tui.Terminal.Size = new Size(110, 60);
        using var form = new Form { AutoScaleMode = AutoScaleMode.None, ClientSize = new Size(350, 300) };
        var user = new UserControl { Bounds = new Rectangle(14, 15, 300, 255) };
        var panel = new Panel { Dock = DockStyle.Fill };
        NativeScrollBar bar = vertical ? new VScrollBar() : new HScrollBar();
        bar.Bounds = vertical ? new Rectangle(14, 15, 21, 210) : new Rectangle(14, 15, 252, 21);
        bar.Maximum = 109; bar.LargeChange = 10; bar.SmallChange = 2; bar.Value = 40;
        panel.Controls.Add(bar); user.Controls.Add(panel); form.Controls.Add(user);
        tui.Session.Show(form); tui.Pump();
        Rectangle bounds = tui.Session.GetScreenBounds(bar)!.Value;
        Point At(int coordinate) => vertical ? new Point(bounds.Left + bounds.Width / 2, bounds.Top + coordinate) : new Point(bounds.Left + coordinate, bounds.Top + bounds.Height / 2);
        int length = vertical ? bounds.Height : bounds.Width;
        Point arrow = At(length - 1);
        var events = new List<ScrollEventArgs>();
        int clicks = 0;
        bar.Scroll += (_, e) => events.Add(e);
        bar.Click += (_, _) => clicks++;
        tui.Terminal.Click(arrow.X, arrow.Y).Click(arrow.X, arrow.Y); tui.Pump();
        Assert.Equal(44, bar.Value);
        Assert.Equal(new[] { ScrollEventType.SmallIncrement, ScrollEventType.EndScroll, ScrollEventType.SmallIncrement, ScrollEventType.EndScroll }, events.Select(e => e.Type));
        Assert.All(events, e => Assert.Equal(vertical ? ScrollOrientation.VerticalScroll : ScrollOrientation.HorizontalScroll, e.ScrollOrientation));
        Point page = At(length - 2);
        tui.Terminal.Click(page.X, page.Y); tui.Pump(); Assert.Equal(54, bar.Value);
        Point thumb = FindThumb(tui, bounds, vertical);
        Point outside = vertical ? new Point(thumb.X, bounds.Bottom + 10) : new Point(bounds.Right + 10, thumb.Y);
        events.Clear();
        tui.Terminal.Enqueue(new MouseInputEvent(thumb, MouseAction.Down, MouseButton.Left))
            .Enqueue(new MouseInputEvent(outside, MouseAction.Move, MouseButton.Left))
            .Enqueue(new MouseInputEvent(outside, MouseAction.Up, MouseButton.Left));
        tui.Pump();
        Assert.Equal(100, bar.Value); // Maximum - LargeChange + 1
        Assert.Equal(new[] { ScrollEventType.ThumbTrack, ScrollEventType.ThumbPosition, ScrollEventType.EndScroll }, events.Select(e => e.Type));
        Assert.Equal(0, clicks); Tui.AssertNoHandles(form);
    }

    private static Point FindThumb(Tui tui, Rectangle bounds, bool vertical)
    {
        char glyph = tui.Session.Options.Theme.Glyphs.ScrollThumb;
        for (int index = 1; index < (vertical ? bounds.Height : bounds.Width) - 1; index++)
        {
            var point = vertical ? new Point(bounds.Left + bounds.Width / 2, bounds.Top + index) : new Point(bounds.Left + index, bounds.Top + bounds.Height / 2);
            if (tui.Session.Screen.GetLine(point.Y)[point.X] == glyph) return point;
        }
        throw new InvalidOperationException("No scrollbar thumb rendered.");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void KeyboardAndScrollHandlersUseNativeValueAndMutableNewValue(bool rtl)
    {
        using var tui = new Tui(); using var form = new Form();
        var bar = new HScrollBar { Width = 280, Maximum = 109, LargeChange = 10, SmallChange = 2, Value = 40, TabStop = true, RightToLeft = rtl ? RightToLeft.Yes : RightToLeft.No };
        form.Controls.Add(bar); tui.Session.Show(form); bar.Focus();
        var log = new List<string>();
        bar.Scroll += (_, e) => { log.Add($"{e.Type}:{e.OldValue}:{e.NewValue}:{bar.Value}"); if (e.Type == ScrollEventType.SmallIncrement) e.NewValue = 45; };
        bar.ValueChanged += (_, _) => log.Add($"value:{bar.Value}");
        tui.Terminal.Press(rtl ? ConsoleKey.LeftArrow : ConsoleKey.RightArrow); tui.Pump();
        Assert.Equal(45, bar.Value);
        Assert.Equal(new[] { "SmallIncrement:40:42:40", "value:45", "EndScroll:45:45:45" }, log);
        tui.Terminal.Press(rtl ? ConsoleKey.Home : ConsoleKey.End); tui.Pump(); Assert.Equal(100, bar.Value);
        tui.Terminal.Press(rtl ? ConsoleKey.End : ConsoleKey.Home); tui.Pump(); Assert.Equal(0, bar.Value);
        Tui.AssertNoHandles(form);
    }

    [Fact]
    public void WheelAccumulatesPartialStepsAndProgrammaticValueDoesNotScroll()
    {
        using var tui = new Tui(); using var form = new Form();
        var bar = new VScrollBar { Height = 180, Value = 40, SmallChange = 2 };
        form.Controls.Add(bar); tui.Session.Show(form); tui.Pump();
        var events = new List<ScrollEventType>(); bar.Scroll += (_, e) => events.Add(e.Type);
        bar.Value = 50; Assert.Empty(events);
        Point point = tui.Session.GetScreenBounds(bar)!.Value.Location;
        tui.Terminal.Enqueue(new MouseInputEvent(point, MouseAction.Wheel, MouseButton.None, 60)); tui.Pump(); Assert.Equal(50, bar.Value);
        tui.Terminal.Enqueue(new MouseInputEvent(point, MouseAction.Wheel, MouseButton.None, 180)); tui.Pump(); Assert.Equal(46, bar.Value);
        Assert.Equal(new[] { ScrollEventType.SmallDecrement, ScrollEventType.SmallDecrement, ScrollEventType.EndScroll }, events);
    }

    [Fact]
    public void EqualRangeAndDisabledParentDoNotChangeValue()
    {
        using var tui = new Tui(); using var form = new Form();
        var panel = new Panel { Size = new Size(280, 100) };
        var bar = new HScrollBar { Minimum = 7, Maximum = 7, Value = 7, Width = 252, TabStop = true };
        panel.Controls.Add(bar); form.Controls.Add(panel); tui.Session.Show(form); bar.Focus();
        tui.Terminal.Press(ConsoleKey.End).Press(ConsoleKey.RightArrow); tui.Pump(); Assert.Equal(7, bar.Value);
        bar.Maximum = 100; bar.Value = 50; panel.Enabled = false; tui.Pump();
        Rectangle bounds = tui.Session.GetScreenBounds(bar)!.Value;
        tui.Terminal.Click(bounds.Right - 1, bounds.Top + bounds.Height / 2)
            .Enqueue(new MouseInputEvent(bounds.Location, MouseAction.Wheel, MouseButton.None, -120)); tui.Pump();
        Assert.Equal(50, bar.Value); Tui.AssertNoHandles(form);
    }

    [Fact]
    public void DemoHasNestedUserControlEditorAndDockedScrollBars()
    {
        using var tui = new Tui(); tui.Terminal.Size = new Size(110, 40);
        using var form = new RetroForms.ControlsForm(); tui.Session.Show(form);
        tui.Terminal.Press(ConsoleKey.D3, ConsoleModifiers.Control); tui.Pump();
        var user = Assert.IsAssignableFrom<UserControl>(Assert.Single(form.Controls.Find("NestedDemo", true)));
        var editor = Assert.IsType<TextBox>(Assert.Single(user.Controls.Find("NestedEditor", true)));
        editor.Focus(); tui.Terminal.Press(ConsoleKey.A, ConsoleModifiers.Control).Type("verschachtelt"); tui.Pump();
        Assert.Equal("verschachtelt", editor.Text); Assert.Contains("verschachtelt", tui.Screen);
        var bar = Assert.IsType<VScrollBar>(Assert.Single(user.Controls.Find("VerticalScroll", true)));
        Rectangle bounds = tui.Session.GetScreenBounds(bar)!.Value;
        tui.Terminal.Click(bounds.Left + bounds.Width / 2, bounds.Bottom - 1); tui.Pump();
        Assert.Equal(1, bar.Value); Assert.Contains("Zeile 002", tui.Screen);
        Size previous = bar.Size; form.ClientSize = new Size(form.ClientSize.Width + 70, form.ClientSize.Height + 45); tui.Pump();
        Assert.True(bar.Height > previous.Height); Tui.AssertNoHandles(form);
    }
}
