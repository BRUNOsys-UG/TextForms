using Xunit;

namespace TextForms.Tests;

public sealed class ValueControlTests
{
    [Fact]
    public void NumericSpinTypingAndBoundsUseNativeValueAndEvents()
    {
        using var tui = new Tui();
        using var form = new Form();
        var number = new NumericUpDown { Maximum = 10, Minimum = -2, Increment = 2, DecimalPlaces = 1, Value = 1, Width = 180 };
        form.Controls.Add(number);
        tui.Session.Show(form);
        number.Focus();
        int changes = 0;
        number.ValueChanged += (_, _) => changes++;
        tui.Terminal.Press(ConsoleKey.UpArrow);
        tui.Pump();
        Assert.Equal(3, number.Value);
        Assert.Equal(1, changes);
        tui.Terminal.Type("99").Press(ConsoleKey.Enter);
        tui.Pump();
        Assert.Equal(10, number.Value);
        tui.Terminal.Press(ConsoleKey.UpArrow);
        tui.Pump();
        Assert.Equal(10, number.Value);
        Tui.AssertNoHandles(form);
    }

    [Fact]
    public void NumericReadOnlyAllowsSpinButRejectsTyping()
    {
        using var tui = new Tui();
        using var form = new Form();
        var number = new NumericUpDown { ReadOnly = true, Value = 4 };
        form.Controls.Add(number);
        tui.Session.Show(form);
        number.Focus();
        tui.Terminal.Type("88").Press(ConsoleKey.Enter).Press(ConsoleKey.DownArrow);
        tui.Pump();
        Assert.Equal(3, number.Value);
    }

    [Fact]
    public void DatePickerSupportsPartsTypedDatesAndCheckBox()
    {
        using var tui = new Tui();
        using var form = new Form();
        var picker = new DateTimePicker { Format = DateTimePickerFormat.Short, Value = new DateTime(2026, 1, 31), MinDate = new DateTime(2026, 1, 1), MaxDate = new DateTime(2026, 12, 31), ShowCheckBox = true, Width = 230 };
        form.Controls.Add(picker);
        tui.Session.Show(form);
        int changed = 0;
        picker.ValueChanged += (_, _) => changed++;
        tui.Terminal.Press(ConsoleKey.RightArrow).Press(ConsoleKey.UpArrow);
        tui.Pump();
        Assert.Equal(new DateTime(2026, 2, 28), picker.Value);
        Assert.Contains("Mon", tui.Screen);
        Assert.Equal(1, changed);
        tui.Terminal.Type("2026-06-15").Press(ConsoleKey.Enter);
        tui.Pump();
        Assert.Equal(new DateTime(2026, 6, 15), picker.Value);
        bool before = picker.Checked;
        tui.Terminal.Press(ConsoleKey.Spacebar);
        tui.Pump();
        Assert.NotEqual(before, picker.Checked);
        Tui.AssertNoHandles(form);
    }

    [Fact]
    public void MonthCalendarNavigationRespectsDateRangeAndRaisesSelection()
    {
        using var tui = new Tui();
        tui.Terminal.Size = new Size(120, 55);
        using var form = new Form { ClientSize = new Size(600, 450) };
        var calendar = new MonthCalendar { MinDate = new DateTime(2026, 2, 1), MaxDate = new DateTime(2026, 3, 31), MaxSelectionCount = 1 };
        calendar.SetDate(new DateTime(2026, 2, 28));
        form.Controls.Add(calendar);
        tui.Session.Show(form);
        int changed = 0, selected = 0;
        calendar.DateChanged += (_, _) => changed++;
        calendar.DateSelected += (_, _) => selected++;
        tui.Terminal.Press(ConsoleKey.RightArrow).Press(ConsoleKey.Enter);
        tui.Pump();
        Assert.Equal(new DateTime(2026, 3, 1), calendar.SelectionStart);
        Assert.Equal(1, changed);
        Assert.Equal(1, selected);
        tui.Terminal.Press(ConsoleKey.PageDown);
        tui.Pump();
        Assert.Equal(new DateTime(2026, 3, 31), calendar.SelectionStart);
        Tui.AssertNoHandles(form);
    }

    [Fact]
    public void DatePickerCalendarCommitsOrCancelsAndRaisesDropDownEvents()
    {
        using var tui = new Tui();
        using var form = new Form();
        var picker = new DateTimePicker { Value = new DateTime(2026, 6, 15), Width = 210 };
        form.Controls.Add(picker);
        tui.Session.Show(form);
        var events = new List<string>();
        picker.DropDown += (_, _) => events.Add("open");
        picker.CloseUp += (_, _) => events.Add("close");
        tui.Terminal.Press(ConsoleKey.F4).Press(ConsoleKey.RightArrow).Press(ConsoleKey.Enter);
        tui.Pump();
        Assert.Equal(new DateTime(2026, 6, 16), picker.Value);
        tui.Terminal.Press(ConsoleKey.F4).Press(ConsoleKey.RightArrow).Press(ConsoleKey.Escape);
        tui.Pump();
        Assert.Equal(new DateTime(2026, 6, 16), picker.Value);
        Assert.Equal(new[] { "open", "close", "open", "close" }, events);
        Tui.AssertNoHandles(form);
    }

    [Fact]
    public void CalendarDropDownOutsideClickCancelsWithoutActivatingUnderlyingButton()
    {
        using var tui = new Tui();
        using var form = new Form();
        var picker = new DateTimePicker { Value = new DateTime(2026, 6, 15), Width = 210 };
        var button = new Button { Text = "Other", Bounds = new Rectangle(224, 0, 84, 28) };
        form.Controls.AddRange([picker, button]); tui.Session.Show(form); tui.Pump();
        int clicks = 0, closed = 0; button.Click += (_, _) => clicks++; picker.CloseUp += (_, _) => closed++;
        Point outside = tui.Session.GetScreenBounds(button)!.Value.Location;
        tui.Terminal.Press(ConsoleKey.F4).Press(ConsoleKey.RightArrow).Click(outside.X, outside.Y); tui.Pump();
        Assert.Equal(new DateTime(2026, 6, 15), picker.Value);
        Assert.Equal(0, clicks); Assert.Equal(1, closed);
        Assert.Same(form, tui.Session.ActiveForm); Assert.Same(picker, tui.Session.FocusedControl);
        Tui.AssertNoHandles(form);
    }

    [Theory]
    [InlineData(LayoutDensity.Compact, false, false)]
    [InlineData(LayoutDensity.Roomy, false, false)]
    [InlineData(LayoutDensity.Compact, true, false)]
    [InlineData(LayoutDensity.Roomy, true, false)]
    [InlineData(LayoutDensity.Compact, false, true)]
    [InlineData(LayoutDensity.Roomy, false, true)]
    public void CalendarDropDownIsCompactAndAnchoredToNestedPicker(LayoutDensity density, bool bottom, bool right)
    {
        using var tui = new Tui(new TextFormsOptions { Density = density });
        tui.Terminal.Size = new Size(100, 50);
        // Roomy maps half a design line to one terminal row.
        int rowPixels = density == LayoutDensity.Roomy ? 8 : 15;
        using var form = new Form { AutoScaleMode = AutoScaleMode.None, FormBorderStyle = FormBorderStyle.None, StartPosition = FormStartPosition.Manual, Location = Point.Empty, ClientSize = new Size(700, rowPixels * 48) };
        var user = new UserControl { Bounds = new Rectangle(14, 15, 672, rowPixels * 44) };
        var panel = new Panel { Dock = DockStyle.Fill };
        var picker = new DateTimePicker { Value = new DateTime(2026, 6, 15), Bounds = new Rectangle(right ? 550 : 14, bottom ? rowPixels * 39 : rowPixels * 2, 112, 24) };
        panel.Controls.Add(picker); user.Controls.Add(panel); form.Controls.Add(user);
        tui.Session.Show(form); picker.Focus(); tui.Pump();
        Rectangle field = tui.Session.GetScreenBounds(picker)!.Value;
        Rectangle? popup = null; Form? popupForm = null;
        picker.DropDown += (_, _) => SynchronizationContext.Current!.Post(_ =>
        {
            tui.Session.Render(); popupForm = tui.Session.ActiveForm;
            var calendar = Assert.IsType<MonthCalendar>(Assert.Single(popupForm!.Controls.Cast<Control>()));
            popup = tui.Session.GetScreenBounds(calendar);
            Assert.Equal(FormBorderStyle.None, popupForm.FormBorderStyle);
            Tui.AssertNoHandles(popupForm);
        }, null);
        tui.Terminal.Press(ConsoleKey.F4).Press(ConsoleKey.Escape); tui.Pump();
        Assert.NotNull(popup); Rectangle bounds = popup.Value;
        Assert.Equal(new Size(30, 11), bounds.Size);
        Assert.Equal(right ? 70 : field.Left, bounds.Left);
        Assert.Equal(bottom ? field.Top - 11 : field.Bottom, bounds.Top);
        Assert.InRange(bounds.Right, 1, 100); Assert.InRange(bounds.Bottom, 1, 50);
        Assert.Same(form, tui.Session.ActiveForm); Assert.Same(picker, tui.Session.FocusedControl);
        Tui.AssertNoHandles(form);
    }

    [Fact]
    public void CalendarHonorsExplicitFirstDayAndCapsBackwardRangeSelection()
    {
        using var tui = new Tui(new TextFormsOptions { Density = LayoutDensity.Compact });
        using var form = new Form { ClientSize = new Size(500, 300) };
        var calendar = new MonthCalendar { FirstDayOfWeek = Day.Monday, ShowToday = false, MaxSelectionCount = 3 };
        calendar.SetDate(new DateTime(2026, 11, 1));
        form.Controls.Add(calendar);
        tui.Session.Show(form);
        tui.Pump();
        Point sunday = tui.Find("01 "), monday = tui.Find("02 ");
        Assert.Equal(sunday.Y + 1, monday.Y);
        Assert.True(sunday.X > monday.X);
        Assert.Contains("30", tui.Screen); // sixth calendar week must fit in compact density
        calendar.SetDate(new DateTime(2026, 6, 15));
        tui.Terminal.Press(ConsoleKey.LeftArrow, ConsoleModifiers.Shift).Press(ConsoleKey.LeftArrow, ConsoleModifiers.Shift).Press(ConsoleKey.LeftArrow, ConsoleModifiers.Shift);
        tui.Pump();
        Assert.Equal(new DateTime(2026, 6, 13), calendar.SelectionStart);
        Assert.Equal(new DateTime(2026, 6, 15), calendar.SelectionEnd);
    }

    [Theory]
    [InlineData(false, LayoutDensity.Compact)]
    [InlineData(true, LayoutDensity.Compact)]
    [InlineData(false, LayoutDensity.Roomy)]
    [InlineData(true, LayoutDensity.Roomy)]
    public void CalendarHasSpacedDayColumnsAndMouseUsesExpandedBounds(bool weekNumbers, LayoutDensity density)
    {
        using var tui = new Tui(new TextFormsOptions { Density = density });
        tui.Terminal.Size = new Size(120, 60);
        using var form = new Form { AutoScaleMode = AutoScaleMode.None, ClientSize = new Size(600, 400) };
        var calendar = new MonthCalendar { FirstDayOfWeek = Day.Monday, ShowWeekNumbers = weekNumbers, MaxSelectionCount = 1 };
        calendar.SetDate(new DateTime(2026, 11, 1));
        form.Controls.Add(calendar);
        tui.Session.Show(form);
        Rectangle nativeBounds = calendar.Bounds;
        tui.Pump();
        Assert.True(tui.Session.GetScreenBounds(calendar)!.Value.Width >= (weekNumbers ? 34 : 30));
        Point monday = tui.Find("02 "), tuesday = tui.Find("03 ");
        Assert.True(tuesday.X - monday.X >= 4);
        Assert.Equal(monday.Y, tuesday.Y);
        if (weekNumbers) Assert.Contains("KW", tui.Screen);
        Point sunday = tui.Find("08 ");
        int selected = 0;
        calendar.DateSelected += (_, _) => selected++;
        tui.Terminal.Click(sunday.X + 1, sunday.Y);
        tui.Pump();
        Assert.Equal(new DateTime(2026, 11, 8), calendar.SelectionStart);
        Assert.Equal(1, selected);
        Assert.Equal(nativeBounds, calendar.Bounds);
        Tui.AssertNoHandles(form);
    }
}
