using TextForms.Terminal;
using Xunit;

namespace TextForms.Tests;

public sealed class TextAlignmentTests
{
    [Theory]
    [InlineData(HorizontalAlignment.Left, false)]
    [InlineData(HorizontalAlignment.Center, false)]
    [InlineData(HorizontalAlignment.Right, false)]
    [InlineData(HorizontalAlignment.Left, true)]
    [InlineData(HorizontalAlignment.Center, true)]
    [InlineData(HorizontalAlignment.Right, true)]
    public void AlignmentAppliesPerLineAndMouseSelectionUsesPaintedPosition(HorizontalAlignment alignment, bool readOnly)
    {
        using var tui = new Tui();
        using var form = new Form { AutoScaleMode = AutoScaleMode.None, ClientSize = new Size(350, 180) };
        var box = new TextBox
        {
            Multiline = true, BorderStyle = BorderStyle.None, Bounds = new Rectangle(14, 15, 210, 90),
            Text = "Alpha beta\r\nGamma", TextAlign = alignment, ReadOnly = readOnly,
        };
        form.Controls.Add(box);
        tui.Session.Show(form);
        tui.Pump();
        Rectangle bounds = tui.Session.GetScreenBounds(box)!.Value;
        Point first = tui.Find("Alpha beta"), second = tui.Find("Gamma");
        int ExpectedX(int length) => bounds.X + (alignment == HorizontalAlignment.Right ? bounds.Width - length
            : alignment == HorizontalAlignment.Center ? (bounds.Width - length) / 2 : 0);
        Assert.Equal(ExpectedX(10), first.X);
        Assert.Equal(ExpectedX(5), second.X);
        tui.Terminal.Enqueue(new MouseInputEvent(new Point(first.X + 6, first.Y), MouseAction.Down, MouseButton.Left))
            .Enqueue(new MouseInputEvent(new Point(first.X + 10, first.Y), MouseAction.Move, MouseButton.Left))
            .Enqueue(new MouseInputEvent(new Point(first.X + 10, first.Y), MouseAction.Up, MouseButton.Left));
        tui.Pump();
        Assert.Equal("beta", box.SelectedText);
        Assert.Equal(tui.Session.Options.Theme.SelectionBackground, tui.Session.Screen[first.X + 6, first.Y].Style.Background);
        Tui.AssertNoHandles(form);
    }
}
