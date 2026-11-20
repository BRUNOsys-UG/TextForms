using TextForms.Terminal;
using Xunit;

namespace TextForms.Tests;

public sealed class DataGridViewImageTests
{
    private static DataGridView Create(Form form, Image image)
    {
        var grid = new DataGridView { Bounds = new Rectangle(14, 15, 420, 225), AllowUserToAddRows = false, RowHeadersVisible = false };
        grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Name", Width = 140 });
        grid.Columns.Add(new DataGridViewImageColumn { Name = "Preview", Width = 140, ImageLayout = DataGridViewImageCellLayout.Zoom, DefaultCellStyle = new DataGridViewCellStyle { NullValue = null } });
        for (int index = 0; index < 8; index++) grid.Rows.Add($"Row {index}", image);
        grid.Rows[0].Height = 45; grid.Rows[1].Height = 75;
        for (int index = 2; index < 8; index++) grid.Rows[index].Height = 60;
        form.Controls.Add(grid); return grid;
    }

    [Theory]
    [InlineData(LayoutDensity.Compact)]
    [InlineData(LayoutDensity.Roomy)]
    public void ImageCellsUseBitmapsAndMouseTracksVariableRowHeights(LayoutDensity density)
    {
        using var image = Solid(Color.Red); using var tui = new Tui(new TextFormsOptions { Density = density, ImageCellAspectRatio = 0.5f });
        tui.Terminal.Size = new Size(120, 65);
        using var form = new Form { AutoScaleMode = AutoScaleMode.None, ClientSize = new Size(500, 300) };
        var grid = Create(form, image); tui.Session.Show(form); grid.CurrentCell = grid[0, 0]; grid.Focus(); tui.Pump();
        Assert.DoesNotContain("System.Drawing.Bitmap", tui.Screen); Assert.Contains('▀', tui.Screen);
        Point first = tui.Find("Row 0"), second = tui.Find("Row 1");
        Assert.Equal(density == LayoutDensity.Compact ? 4 : 8, second.Y - first.Y);
        tui.Terminal.Click(second.X + 1, second.Y); tui.Pump(); Assert.Equal(new Point(0, 1), grid.CurrentCellAddress);
        // Clicking below the text, but inside the same tall cell, must still hit row 1.
        tui.Terminal.Click(second.X + 2, second.Y + 1); tui.Pump(); Assert.Equal(1, grid.CurrentCellAddress.Y);
        tui.Terminal.Press(ConsoleKey.End, ConsoleModifiers.Control); tui.Pump();
        Assert.Equal(7, grid.CurrentCellAddress.Y); Assert.Contains("Row 7", tui.Screen); Assert.DoesNotContain("Row 0", tui.Screen);
        Tui.AssertNoHandles(form);
    }

    [Fact]
    public void RawBitmapInTextColumnIsRenderedUnlessFormatterSuppliesDescriptiveText()
    {
        using var image = Solid(Color.Red); using var tui = new Tui(); using var form = new Form();
        var grid = new DataGridView { Size = new Size(350, 180), AllowUserToAddRows = false };
        grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Object", ValueType = typeof(object), Width = 200 }); grid.Rows.Add(image); grid.Rows[0].Height = 60;
        form.Controls.Add(grid); tui.Session.Show(form); tui.Pump();
        Assert.DoesNotContain("System.Drawing.Bitmap", tui.Screen); Assert.Contains('▀', tui.Screen);
        grid.CellFormatting += (_, e) => { e.Value = "Descriptive alternative"; e.FormattingApplied = true; }; tui.Pump();
        Assert.Contains("Descriptive alternative", tui.Screen); Assert.DoesNotContain('▀', tui.Screen);
        Tui.AssertNoHandles(form);
    }

    [Fact]
    public void TallRowsKeepNativeTextEditingAndImagesRefreshOnGridInvalidate()
    {
        using var image = Solid(Color.Red); using var tui = new Tui(new TextFormsOptions { Density = LayoutDensity.Compact }); using var form = new Form { ClientSize = new Size(500, 300) };
        var grid = Create(form, image); tui.Session.Show(form); grid.CurrentCell = grid[0, 1]; grid.Focus();
        tui.Terminal.Press(ConsoleKey.F2).Press(ConsoleKey.A, ConsoleModifiers.Control).Type("Changed"); tui.Pump();
        Assert.True(grid.IsCurrentCellInEditMode); Assert.Contains("Changed", tui.Screen);
        tui.Terminal.Press(ConsoleKey.Enter); tui.Pump(); Assert.Equal("Changed", grid[0, 1].Value);
        using (Graphics graphics = Graphics.FromImage(image)) graphics.Clear(Color.Blue);
        grid.Invalidate(); tui.Pump();
        bool blue = false; Rectangle bounds = tui.Session.GetScreenBounds(grid)!.Value;
        for (int y = bounds.Top; y < bounds.Bottom; y++)
            for (int x = bounds.Left; x < bounds.Right; x++)
            {
                Cell cell = tui.Session.Screen[x, y];
                blue |= cell.Character == '▀' && cell.Style.Foreground == TerminalColor.Rgb(0, 0, 255);
            }
        Assert.True(blue); Tui.AssertNoHandles(form);
    }

    [Fact]
    public void GridScrollbarMovesRowsAndPreservesCurrentCellWithTallImages()
    {
        using var image = Solid(Color.Red); using var tui = new Tui(new TextFormsOptions { Density = LayoutDensity.Compact }); using var form = new Form { ClientSize = new Size(500, 300) };
        var grid = Create(form, image); tui.Session.Show(form); grid.CurrentCell = grid[0, 0]; tui.Pump();
        Rectangle bounds = tui.Session.GetScreenBounds(grid)!.Value;
        tui.Terminal.Click(bounds.Right - 2, bounds.Bottom - 2); tui.Pump();
        Assert.DoesNotContain("Row 0", tui.Screen); Assert.Contains("Row 1", tui.Screen); Assert.Equal(0, grid.CurrentCellAddress.Y);
        tui.Terminal.Click(bounds.Right - 2, bounds.Top + 2); tui.Pump(); Assert.Contains("Row 0", tui.Screen);
        Tui.AssertNoHandles(form);
    }

    [Fact]
    public void SampleTableContainsRealImageColumnWithLargerRows()
    {
        using var tui = new Tui(); tui.Terminal.Size = new Size(110, 40); using var form = new RetroForms.ControlsForm(); tui.Session.Show(form);
        tui.Terminal.Press(ConsoleKey.D2, ConsoleModifiers.Control); tui.Pump();
        var grid = Assert.IsType<DataGridView>(Assert.Single(form.Controls.Find("Articles", true)));
        Assert.IsType<DataGridViewImageColumn>(grid.Columns["Bild"]); Assert.Contains('▀', tui.Screen); Assert.DoesNotContain("System.Drawing.Bitmap", tui.Screen);
        Tui.AssertNoHandles(form);
    }

    private static Bitmap Solid(Color color)
    {
        var image = new Bitmap(8, 8); using Graphics graphics = Graphics.FromImage(image); graphics.Clear(color); return image;
    }
}
