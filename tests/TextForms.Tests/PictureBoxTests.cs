using TextForms.Presenters;
using TextForms.Terminal;
using Xunit;

namespace TextForms.Tests;

public sealed class PictureBoxTests
{
    [Fact]
    public void TwoVerticalPixelsBecomeIndependentForegroundAndBackgroundColors()
    {
        using var image = new Bitmap(2, 2);
        image.SetPixel(0, 0, Color.Red); image.SetPixel(0, 1, Color.Blue);
        image.SetPixel(1, 0, Color.Lime); image.SetPixel(1, 1, Color.Yellow);
        using var tui = new Tui(new TextFormsOptions { Density = LayoutDensity.Compact });
        using var form = new Form { AutoScaleMode = AutoScaleMode.None, ClientSize = new Size(140, 90) };
        var picture = new PictureBox { Bounds = new Rectangle(14, 15, 14, 15), Image = image, SizeMode = PictureBoxSizeMode.StretchImage };
        form.Controls.Add(picture); tui.Session.Show(form); tui.Pump();
        Point point = tui.Session.GetScreenBounds(picture)!.Value.Location;
        Cell left = tui.Session.Screen[point.X, point.Y], right = tui.Session.Screen[point.X + 1, point.Y];
        Assert.Equal('▀', left.Character);
        Assert.Equal(TerminalColor.Rgb(255, 0, 0), left.Style.Foreground); Assert.Equal(TerminalColor.Rgb(0, 0, 255), left.Style.Background);
        Assert.Equal(TerminalColor.Rgb(0, 255, 0), right.Style.Foreground); Assert.Equal(TerminalColor.Rgb(255, 255, 0), right.Style.Background);
        Tui.AssertNoHandles(form);
    }

    [Theory]
    [InlineData(LayoutDensity.Compact, 0.5f)]
    [InlineData(LayoutDensity.Roomy, 0.5f)]
    [InlineData(LayoutDensity.Compact, 1f)]
    [InlineData(LayoutDensity.Roomy, 1f)]
    public void ZoomKeepsSquareProportionsInPhysicalCellDimensions(LayoutDensity density, float aspect)
    {
        using var image = Solid(Color.Red);
        using var tui = new Tui(new TextFormsOptions { Density = density, ImageCellAspectRatio = aspect }); tui.Terminal.Size = new Size(110, 65);
        using var form = new Form { AutoScaleMode = AutoScaleMode.None, ClientSize = new Size(350, 300) };
        var picture = new PictureBox { Bounds = new Rectangle(14, 15, 140, 150), Image = image, SizeMode = PictureBoxSizeMode.Zoom, BackColor = Color.Blue };
        form.Controls.Add(picture); tui.Session.Show(form); tui.Pump();
        Rectangle bounds = tui.Session.GetScreenBounds(picture)!.Value;
        var pixels = new List<Point>();
        for (int y = 0; y < bounds.Height; y++)
            for (int x = 0; x < bounds.Width; x++)
            {
                Cell cell = tui.Session.Screen[bounds.X + x, bounds.Y + y];
                if (cell.Style.Foreground.R > 240 && cell.Style.Foreground.B < 10) pixels.Add(new Point(x, y * 2));
                if (cell.Style.Background.R > 240 && cell.Style.Background.B < 10) pixels.Add(new Point(x, y * 2 + 1));
            }
        Assert.NotEmpty(pixels);
        int width = pixels.Max(p => p.X) - pixels.Min(p => p.X) + 1;
        int height = pixels.Max(p => p.Y) - pixels.Min(p => p.Y) + 1;
        Assert.InRange(Math.Abs(width * aspect - height / 2f), 0, 0.6f);
        Assert.InRange(Math.Abs(pixels.Min(p => p.X) - (bounds.Width - width) / 2f), 0, 1);
        Assert.InRange(Math.Abs(pixels.Min(p => p.Y) - (bounds.Height * 2 - height) / 2f), 0, 1);
        Tui.AssertNoHandles(form);
    }

    [Fact]
    public void AlphaIsCompositedAgainstThePictureBackground()
    {
        using var image = new Bitmap(2, 2);
        image.SetPixel(0, 0, Color.FromArgb(128, 255, 0, 0));
        using var tui = new Tui(new TextFormsOptions { Density = LayoutDensity.Compact }); using var form = new Form();
        var picture = new PictureBox { Image = image, Bounds = new Rectangle(14, 15, 14, 15), SizeMode = PictureBoxSizeMode.StretchImage, BackColor = Color.Blue };
        form.Controls.Add(picture); tui.Session.Show(form); tui.Pump();
        Point point = tui.Session.GetScreenBounds(picture)!.Value.Location;
        Cell cell = tui.Session.Screen[point.X, point.Y];
        // Both channels must be blended; GDI+ compositing quality can apply gamma correction.
        Assert.InRange(cell.Style.Foreground.R, (byte)120, (byte)195);
        Assert.InRange(cell.Style.Foreground.B, (byte)120, (byte)195);
        Assert.Equal(TerminalColor.Rgb(0, 0, 255), cell.Style.Background);
        Assert.Equal(TerminalColor.Rgb(0, 0, 255), tui.Session.Screen[point.X + 1, point.Y].Style.Foreground);
    }

    [Fact]
    public void CacheRefreshesOnInvalidateImageSizeBackgroundModeAndTerminalMetricsChanges()
    {
        using var image = Solid(Color.Red); using var replacement = Solid(Color.Green);
        var options = new TextFormsOptions { Density = LayoutDensity.Compact };
        using var tui = new Tui(options); using var form = new Form();
        var picture = new PictureBox { Image = image, Bounds = new Rectangle(14, 15, 140, 90), SizeMode = PictureBoxSizeMode.Zoom, BackColor = Color.Blue };
        form.Controls.Add(picture); tui.Session.Show(form); tui.Pump();
        int count = PictureBoxPresenter.ConversionCount(picture);
        tui.Pump(); tui.Pump(); Assert.Equal(count, PictureBoxPresenter.ConversionCount(picture));
        using (Graphics graphics = Graphics.FromImage(image)) graphics.Clear(Color.Yellow);
        picture.Invalidate(); tui.Pump(); Assert.Equal(++count, PictureBoxPresenter.ConversionCount(picture));
        Rectangle bounds = tui.Session.GetScreenBounds(picture)!.Value;
        Assert.Equal(TerminalColor.Rgb(255, 255, 0), tui.Session.Screen[bounds.Left + bounds.Width / 2, bounds.Top + bounds.Height / 2].Style.Foreground);
        picture.Image = replacement; tui.Pump(); Assert.Equal(++count, PictureBoxPresenter.ConversionCount(picture));
        picture.Width += 14; tui.Pump(); Assert.Equal(++count, PictureBoxPresenter.ConversionCount(picture));
        picture.BackColor = Color.Black; tui.Pump(); Assert.Equal(++count, PictureBoxPresenter.ConversionCount(picture));
        picture.SizeMode = PictureBoxSizeMode.StretchImage; tui.Pump(); Assert.Equal(++count, PictureBoxPresenter.ConversionCount(picture));
        tui.Terminal.CellPixelSize = new Size(10, 10); tui.Pump(); Assert.Equal(++count, PictureBoxPresenter.ConversionCount(picture));
        options.ImageCellAspectRatio = 0.75f; tui.Pump(); Assert.Equal(++count, PictureBoxPresenter.ConversionCount(picture));
        picture.Image = null; tui.Pump(); Assert.Contains("PictureBox", tui.Screen);
        Tui.AssertNoHandles(form);
    }

    [Fact]
    public void BitmapIsClippedInsideNestedContainerAndBorderRemainsVisible()
    {
        using var image = Solid(Color.Red); using var tui = new Tui(new TextFormsOptions { Density = LayoutDensity.Compact });
        using var form = new Form(); var panel = new Panel { Bounds = new Rectangle(14, 15, 70, 75) };
        var picture = new PictureBox { Image = image, Bounds = new Rectangle(14, 15, 140, 90), BorderStyle = BorderStyle.FixedSingle, SizeMode = PictureBoxSizeMode.StretchImage };
        panel.Controls.Add(picture); form.Controls.Add(panel); tui.Session.Show(form); tui.Pump();
        Rectangle bounds = tui.Session.GetScreenBounds(picture)!.Value, parent = tui.Session.GetScreenBounds(panel)!.Value;
        Assert.Equal('┌', tui.Session.Screen[bounds.Left, bounds.Top].Character);
        Assert.Equal('▀', tui.Session.Screen[bounds.Left + 1, bounds.Top + 1].Character);
        Assert.NotEqual('▀', tui.Session.Screen[parent.Right, bounds.Top + 1].Character);
        Tui.AssertNoHandles(form);
    }

    [Fact]
    public void EmptyImagePlaceholderCanBeHiddenWithoutHidingLoadedImages()
    {
        using var image = Solid(Color.Red);
        using var tui = new Tui(new TextFormsOptions { ShowImagePlaceholders = false }); using var form = new Form();
        var picture = new PictureBox { Size = new Size(140, 90), SizeMode = PictureBoxSizeMode.Zoom };
        form.Controls.Add(picture); tui.Session.Show(form); tui.Pump(); Assert.DoesNotContain("PictureBox", tui.Screen);
        picture.Image = image; tui.Pump(); Assert.Contains('▀', tui.Screen); Tui.AssertNoHandles(form);
    }

    [Theory]
    [InlineData(PictureBoxSizeMode.Normal, 0, 0, 10, 10)]
    [InlineData(PictureBoxSizeMode.CenterImage, 5, 5, 10, 10)]
    [InlineData(PictureBoxSizeMode.StretchImage, 0, 0, 20, 20)]
    public void SizeModesPositionAndScaleTheImage(PictureBoxSizeMode mode, int expectedX, int expectedY, int expectedWidth, int expectedHeight)
    {
        using var image = new Bitmap(70, 70);
        using (Graphics graphics = Graphics.FromImage(image)) graphics.Clear(Color.Red);
        using var tui = new Tui(new TextFormsOptions { Density = LayoutDensity.Compact, ImageCellAspectRatio = 0.5f });
        using var form = new Form();
        var picture = new PictureBox { Image = image, Bounds = new Rectangle(14, 15, 140, 150), BackColor = Color.Blue, SizeMode = mode };
        form.Controls.Add(picture); tui.Session.Show(form); tui.Pump();
        Rectangle bounds = tui.Session.GetScreenBounds(picture)!.Value;
        var pixels = new List<Point>();
        for (int y = 0; y < bounds.Height; y++)
            for (int x = 0; x < bounds.Width; x++)
            {
                Cell cell = tui.Session.Screen[bounds.Left + x, bounds.Top + y];
                if (cell.Style.Foreground.R > 240) pixels.Add(new Point(x, y * 2));
                if (cell.Style.Background.R > 240) pixels.Add(new Point(x, y * 2 + 1));
            }
        Assert.Equal(expectedX, pixels.Min(p => p.X)); Assert.Equal(expectedY, pixels.Min(p => p.Y));
        Assert.Equal(expectedWidth, pixels.Max(p => p.X) - expectedX + 1); Assert.Equal(expectedHeight, pixels.Max(p => p.Y) - expectedY + 1);
    }

    [Fact]
    public void ImageDemoUsesRealPictureBoxAndChangesSizeMode()
    {
        using var tui = new Tui(); tui.Terminal.Size = new Size(110, 40);
        using var form = new RetroForms.ControlsForm(); tui.Session.Show(form);
        tui.Terminal.Press(ConsoleKey.D4, ConsoleModifiers.Control); tui.Pump();
        var picture = Assert.IsType<PictureBox>(Assert.Single(form.Controls.Find("BitmapPreview", true)));
        Assert.NotNull(picture.Image); Assert.Equal(PictureBoxSizeMode.Zoom, picture.SizeMode); Assert.Contains('▀', tui.Screen);
        var mode = Assert.IsType<ComboBox>(Assert.Single(form.Controls.Find("ImageMode", true))); mode.SelectedIndex = 1; tui.Pump();
        Assert.Equal(PictureBoxSizeMode.StretchImage, picture.SizeMode);
        Tui.AssertNoHandles(form);
    }

    private static Bitmap Solid(Color color)
    {
        var image = new Bitmap(8, 8);
        using Graphics graphics = Graphics.FromImage(image); graphics.Clear(color);
        return image;
    }
}
