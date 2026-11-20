using System.Data;
using Xunit;

namespace TextForms.Tests;

public sealed class DataGridViewTests
{
    private static DataGridView Grid(Form form)
    {
        var grid = new DataGridView { Size = new Size(420, 220), AllowUserToAddRows = false, MultiSelect = false };
        grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Name", HeaderText = "Name", Width = 150 });
        grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Count", HeaderText = "Count", ValueType = typeof(int), Width = 100 });
        grid.Rows.Add("Alpha", 2);
        grid.Rows.Add("Beta", 3);
        form.Controls.Add(grid);
        return grid;
    }
    [Fact]
    public void GridNavigationRendersActualCellsAndHeaders()
    {
        using var tui = new Tui();
        using var form = new Form { ClientSize = new Size(500, 300) };
        DataGridView grid = Grid(form);
        tui.Session.Show(form);
        grid.CurrentCell = grid[0, 0]; grid.Focus();
        tui.Terminal.Press(ConsoleKey.RightArrow).Press(ConsoleKey.DownArrow);
        tui.Pump();
        Assert.Equal(new Point(1, 1), grid.CurrentCellAddress);
        Assert.Contains("Alpha", tui.Screen);
        Assert.Contains("Beta", tui.Screen);
        Assert.Contains("Count", tui.Screen);
        Tui.AssertNoHandles(form);
    }
    [Theory]
    [InlineData(LayoutDensity.Compact)]
    [InlineData(LayoutDensity.Roomy)]
    public void NativeEditingControlCommitsAndCancelsTextWithValidationEvents(LayoutDensity density)
    {
        using var tui = new Tui(new TextFormsOptions { Density = density });
        tui.Terminal.Size = new Size(120, 55);
        using var form = new Form { ClientSize = new Size(500, 300) };
        DataGridView grid = Grid(form);
        tui.Session.Show(form);
        grid.CurrentCell = grid[0, 0]; grid.Focus();
        var events = new List<string>();
        grid.CellBeginEdit += (_, _) => events.Add("begin");
        grid.CellValidating += (_, _) => events.Add("validate");
        grid.CellValueChanged += (_, _) => events.Add("value");
        grid.CellEndEdit += (_, _) => events.Add("end");
        tui.Terminal.Press(ConsoleKey.F2).Press(ConsoleKey.A, ConsoleModifiers.Control).Type("Changed");
        tui.Pump();
        Assert.True(grid.IsCurrentCellInEditMode);
        Assert.IsAssignableFrom<DataGridViewTextBoxEditingControl>(grid.EditingControl);
        Assert.Contains("Changed", tui.Screen);
        tui.Terminal.Press(ConsoleKey.Enter);
        tui.Pump();
        Assert.Equal("Changed", grid[0, 0].Value);
        Assert.False(grid.IsCurrentCellInEditMode);
        Assert.Contains("validate", events);
        Assert.Contains("value", events);
        Assert.Contains("end", events);
        grid.CurrentCell = grid[0, 0]; grid.Focus();
        tui.Terminal.Press(ConsoleKey.F2).Type("Discard").Press(ConsoleKey.Escape);
        tui.Pump();
        Assert.Equal("Changed", grid[0, 0].Value);
        Tui.AssertNoHandles(form);
    }
    [Fact]
    public void BeginEditCancellationAndReadOnlyPreventEdits()
    {
        using var tui = new Tui();
        using var form = new Form();
        DataGridView grid = Grid(form);
        tui.Session.Show(form);
        grid.CurrentCell = grid[0, 0]; grid.Focus();
        grid.CellBeginEdit += (_, e) => e.Cancel = true;
        tui.Terminal.Press(ConsoleKey.F2).Type("No");
        tui.Pump();
        Assert.False(grid.IsCurrentCellInEditMode);
        Assert.Equal("Alpha", grid[0, 0].Value);
        grid.ReadOnly = true;
        tui.Terminal.Press(ConsoleKey.F2).Type("No");
        tui.Pump();
        Assert.False(grid.IsCurrentCellInEditMode);
    }
    [Fact]
    public void BoundGridUpdatesDataTableThroughNativeParsingAndCommit()
    {
        using var tui = new Tui();
        using var form = new Form { ClientSize = new Size(500, 300) };
        using var table = new DataTable();
        table.Columns.Add("Name", typeof(string)); table.Columns.Add("Count", typeof(int));
        table.Rows.Add("Bound", 2);
        var grid = new DataGridView { DataSource = table, AllowUserToAddRows = false, Size = new Size(420, 220) };
        form.Controls.Add(grid);
        tui.Session.Show(form);
        grid.CurrentCell = grid[1, 0]; grid.Focus();
        tui.Terminal.Press(ConsoleKey.F2).Press(ConsoleKey.A, ConsoleModifiers.Control).Type("42").Press(ConsoleKey.Enter);
        tui.Pump();
        grid.EndEdit();
        ((CurrencyManager)grid.BindingContext![table]!).EndCurrentEdit();
        Assert.Equal(42, table.Rows[0]["Count"]);
        Tui.AssertNoHandles(form);
    }

    [Fact]
    public void CellValidationCanKeepEditorOpenUntilEscape()
    {
        using var tui = new Tui();
        using var form = new Form();
        DataGridView grid = Grid(form);
        tui.Session.Show(form);
        grid.CurrentCell = grid[0, 0]; grid.Focus();
        int validations = 0;
        grid.CellValidating += (_, e) => { validations++; e.Cancel = Equals(e.FormattedValue, "reject"); };
        tui.Terminal.Press(ConsoleKey.F2).Press(ConsoleKey.A, ConsoleModifiers.Control).Type("reject").Press(ConsoleKey.Enter);
        tui.Pump();
        Assert.True(grid.IsCurrentCellInEditMode);
        Assert.Equal("Alpha", grid[0, 0].Value);
        int beforeCancel = validations;
        tui.Terminal.Press(ConsoleKey.Escape);
        tui.Pump();
        Assert.False(grid.IsCurrentCellInEditMode);
        Assert.Equal(beforeCancel, validations);
        Assert.Equal("Alpha", grid[0, 0].Value);
    }

    [Fact]
    public void CheckBoxCellsToggleAndColumnHeaderClickSortsActualRows()
    {
        using var tui = new Tui();
        using var form = new Form { ClientSize = new Size(500, 300) };
        DataGridView grid = Grid(form);
        grid.Columns[0].SortMode = DataGridViewColumnSortMode.Automatic;
        grid.Columns.Add(new DataGridViewCheckBoxColumn { Name = "Active", Width = 80 });
        grid[2, 0].Value = false;
        tui.Session.Show(form);
        grid.CurrentCell = grid[2, 0]; grid.Focus();
        tui.Terminal.Press(ConsoleKey.Spacebar);
        tui.Pump();
        grid.EndEdit();
        Assert.Equal(true, grid[2, 0].Value);
        tui.Pump();
        Point header = tui.Find("Name");
        tui.Terminal.Click(header.X + 1, header.Y);
        tui.Pump();
        Assert.Same(grid.Columns[0], grid.SortedColumn);
        Assert.Equal(SortOrder.Ascending, grid.SortOrder);
        Tui.AssertNoHandles(form);
    }
}
