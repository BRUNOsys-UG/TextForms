using RetroForms;
using Xunit;

namespace TextForms.Tests;

public sealed class RetroSamplesTests
{
    [Theory]
    [InlineData("calculator")]
    [InlineData("notepad")]
    [InlineData("cardfile")]
    [InlineData("calendar")]
    [InlineData("clock")]
    [InlineData("filemanager")]
    [InlineData("charmap")]
    [InlineData("minesweeper")]
    [InlineData("solitaire")]
    [InlineData("controls")]
    public void SampleRendersWithoutNativeHandles(string id)
    {
        using var tui = new Tui();
        tui.Terminal.Size = new Size(140, 80);
        var sample = RetroForms.Program.Samples.Single(s => s.Id == id);
        using Form form = sample.Create();
        tui.Session.Show(form);
        tui.Pump();
        Assert.Contains(form.Text, tui.Screen);
        Assert.NotNull(form.MainMenuStrip);
        tui.Terminal.Press(ConsoleKey.F10);
        tui.Pump();
        Assert.Contains("Beenden", tui.Screen);
        tui.Terminal.Press(ConsoleKey.Escape);
        tui.Pump();
        Tui.AssertNoHandles(form);
    }

    [Fact]
    public void CalculatorHandlesChainingDecimalsAndDivisionByZero()
    {
        using var calculator = new CalculatorForm();
        foreach (string key in new[] { "1", ".", "5", "+", "2", "*", "3", "=" }) calculator.Input(key);
        Assert.Equal("10.5", calculator.Display);
        calculator.Input("/");
        calculator.Input("0");
        calculator.Input("=");
        Assert.Equal("Fehler", calculator.Display);
        calculator.Input("7");
        Assert.Equal("7", calculator.Display);
    }

    [Fact]
    public void CalculatorAcceptsTerminalKeyboardInput()
    {
        using var tui = new Tui();
        using var form = new CalculatorForm();
        tui.Session.Show(form);
        tui.Terminal.Type("12+3=");
        tui.Pump();
        Assert.Equal("15", form.Display);
    }

    [Fact]
    public void CalculatorEnterEvaluatesEvenWhenClearButtonHasFocus()
    {
        using var tui = new Tui();
        using var form = new CalculatorForm();
        tui.Session.Show(form);
        form.Controls.OfType<Button>().First(b => b.Text == "C").Focus();
        tui.Terminal.Type("12+3").Press(ConsoleKey.Enter);
        tui.Pump();
        Assert.Equal("15", form.Display);
        tui.Terminal.Press(ConsoleKey.Escape);
        tui.Pump();
        Assert.Equal("0", form.Display);
    }

    [Fact]
    public void NotepadSavesAndReopensUnicodeText()
    {
        string folder = Path.Combine(Path.GetTempPath(), "RetroForms-" + Guid.NewGuid().ToString("N"));
        string path = Path.Combine(folder, "note.txt");
        Directory.CreateDirectory(folder);
        try
        {
            using var tui = new Tui();
            using var form = new NotepadForm();
            tui.Session.Show(form);
            TextBox editor = form.Controls.OfType<TextBox>().Single();
            Assert.DoesNotContain(form.Controls.Cast<Control>(), c => c is Button);
            Assert.True(editor.Top >= form.MainMenuStrip!.Bottom);
            StatusStrip status = form.Controls.OfType<StatusStrip>().Single();
            Assert.True(editor.Bottom <= status.Top);
            Size editorBefore = editor.Size;
            form.ClientSize = new Size(form.ClientSize.Width + 140, form.ClientSize.Height + 60);
            tui.Pump();
            Assert.Equal(new Size(editorBefore.Width + 140, editorBefore.Height + 60), editor.Size);
            ToolStripItemCollection fileMenu = form.MainMenuStrip!.Items.OfType<ToolStripMenuItem>().First().DropDownItems;
            editor.Text = "Gruesse: Ã¤Ã¶Ã¼\r\nZweite Zeile";
            tui.Terminal.Type(path).Press(ConsoleKey.Enter);
            fileMenu.OfType<ToolStripMenuItem>().Single(b => b.Text == "&Speichern").PerformClick();
            Assert.Equal(editor.Text, File.ReadAllText(path));
            fileMenu.OfType<ToolStripMenuItem>().Single(b => b.Text == "&Neu").PerformClick();
            Assert.Equal("", editor.Text);
            tui.Terminal.Type(path).Press(ConsoleKey.Enter);
            fileMenu.OfType<ToolStripMenuItem>().Single(b => b.Text == "&Oeffnen...").PerformClick();
            Assert.Equal(File.ReadAllText(path), editor.Text);
        }
        finally
        {
            // This test owns exactly these paths; do not recursively remove a computed directory.
            if (File.Exists(path)) File.Delete(path);
            if (Directory.Exists(folder)) Directory.Delete(folder);
        }
    }

    [Fact]
    public void ProgramManagerOpensAndClosesAnAccessoryFromKeyboard()
    {
        using var tui = new Tui();
        using var manager = new ProgramManagerForm();
        tui.Session.Show(manager);
        manager.Controls.OfType<Button>().First().Focus();
        tui.Terminal.Press(ConsoleKey.F4, ConsoleModifiers.Alt);
        manager.Controls.OfType<Button>().First().PerformClick();
        tui.Pump();
        Assert.Contains("Program Manager", tui.Screen);
        Tui.AssertNoHandles(manager);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ProgramManagerKeepsModelessSamplesAliveAfterLaunchHandlerReturns(bool fromMenu)
    {
        using var tui = new Tui();
        using var manager = new ProgramManagerForm();
        tui.Session.Show(manager);
        void Launch()
        {
            if (fromMenu)
                manager.MainMenuStrip!.Items.OfType<ToolStripMenuItem>().Single(m => m.Text == "&Programme")
                    .DropDownItems.OfType<ToolStripMenuItem>().First().PerformClick();
            else manager.Controls.OfType<Button>().First().PerformClick();
        }
        Launch();
        Form first = tui.Session.ActiveForm!;
        Assert.NotSame(manager, first);
        Assert.False(first.IsDisposed);
        Assert.False(first.Modal);
        Assert.Same(manager, first.Owner);
        manager.Activate();
        Launch();
        Form second = tui.Session.ActiveForm!;
        Assert.NotSame(first, second);
        Assert.False(second.IsDisposed);
        Assert.False(second.Modal);
        Assert.True(manager.Enabled);
        tui.Pump();
        Tui.AssertNoHandles(first);
        Tui.AssertNoHandles(second);
        first.Activate();
        Assert.Same(first, tui.Session.ActiveForm);
        second.Close();
        first.Close();
        Assert.True(first.IsDisposed);
        Assert.True(second.IsDisposed);
        Assert.Same(manager, tui.Session.ActiveForm);
    }

    [Fact]
    public void CharmapMovesByArrowsAndHasOneGridTabStop()
    {
        using var tui = new Tui();
        using var form = new CharmapForm();
        tui.Session.Show(form);
        var grid = form.Controls.OfType<ButtonGrid>().Single();
        grid.Select(0);
        tui.Terminal.Press(ConsoleKey.RightArrow).Press(ConsoleKey.DownArrow).Press(ConsoleKey.Enter);
        tui.Pump();
        Assert.Equal(9, grid.SelectedIndex);
        Assert.Equal(")", form.Controls.OfType<TextBox>().Single().Text); // U+0029
        Assert.Single(grid.Controls.OfType<Button>(), b => b.TabStop);
        Assert.Contains("U+0029", tui.Screen);
        tui.Terminal.Press(ConsoleKey.Tab);
        tui.Pump();
        Assert.False(grid.ContainsFocus);
    }

    [Fact]
    public void CharmapCanPageAndSwitchCharacterGroups()
    {
        using var tui = new Tui();
        using var form = new CharmapForm();
        tui.Session.Show(form);
        form.Controls.OfType<Button>().Single(b => b.Text == ">").PerformClick();
        tui.Pump();
        Assert.Contains("Seite 2 von 3", tui.Screen);
        Assert.Contains("U+0040", tui.Screen);
        form.Controls.OfType<ComboBox>().Single().SelectedIndex = 1;
        tui.Pump();
        Assert.Contains("Seite 1 von 3", tui.Screen);
        Assert.Contains("U+00A0", tui.Screen);
    }

    [Fact]
    public void MinesweeperArrowsAndFlagShortcutWorkWithoutTabbingThroughCells()
    {
        using var tui = new Tui(new TextFormsOptions { Theme = RetroForms.Program.RetroTheme() });
        using var form = new MinesweeperForm();
        tui.Session.Show(form);
        var grid = form.Controls.OfType<ButtonGrid>().Single();
        grid.Select(0);
        tui.Terminal.Press(ConsoleKey.RightArrow).Press(ConsoleKey.DownArrow).Type("f");
        tui.Pump();
        Assert.Equal(10, grid.SelectedIndex);
        Assert.Contains("Auswahl: B2 - Flagge", tui.Screen);
        Button flagged = grid.Controls.OfType<Button>().Single(b => b.Text == "[F]");
        Assert.Equal(Color.Gold, flagged.BackColor);
        Assert.Single(grid.Controls.OfType<Button>(), b => b.TabStop);
        tui.Terminal.Type("f").Press(ConsoleKey.Enter);
        tui.Pump();
        Assert.Contains("Auswahl: B2 - frei", tui.Screen);
    }

    [Fact]
    public void MinesweeperRightClickFlagsWithoutRevealingAndUsesTerminalColors()
    {
        using var tui = new Tui(new TextFormsOptions { Theme = RetroForms.Program.RetroTheme() });
        using var form = new MinesweeperForm();
        tui.Session.Show(form);
        tui.Pump();
        Point cell = tui.Find("?");
        tui.Terminal.Enqueue(new TextForms.Terminal.MouseInputEvent(cell, TextForms.Terminal.MouseAction.Down, TextForms.Terminal.MouseButton.Right))
            .Enqueue(new TextForms.Terminal.MouseInputEvent(cell, TextForms.Terminal.MouseAction.Up, TextForms.Terminal.MouseButton.Right));
        tui.Pump();
        Assert.Contains("Auswahl: A1 - Flagge", tui.Screen);
        form.Controls.OfType<ButtonGrid>().Single().Select(1);
        tui.Pump();
        Assert.Equal('F', tui.Session.Screen[cell.X, cell.Y].Character);
        Assert.Equal(TextForms.Terminal.TerminalColor.Rgb(255, 215, 0), tui.Session.Screen[cell.X, cell.Y].Style.Background);
    }

    [Fact]
    public void MinefieldFirstClickIsSafeAndAllSafeCellsWin()
    {
        for (int attempt = 0; attempt < 20; attempt++)
        {
            var field = new Minefield();
            field.Reveal(4, 4);
            Assert.False(field.Lost);
            Assert.Equal(0, field.Adjacent(4, 4));
            int mines = 0;
            for (int y = 0; y < Minefield.Size; y++)
                for (int x = 0; x < Minefield.Size; x++)
                    if (field.IsMine(x, y)) mines++; else field.Reveal(x, y);
            Assert.Equal(Minefield.MineCount, mines);
            Assert.True(field.Won);
        }
    }

    [Fact]
    public void FlagPreventsRevealAndMineEndsGame()
    {
        var field = new Minefield();
        field.ToggleFlag(0, 0);
        field.Reveal(0, 0);
        Assert.False(field.Revealed[0, 0]);
        field.ToggleFlag(0, 0);
        field.Reveal(0, 0);
        var mine = (from y in Enumerable.Range(0, Minefield.Size)
                    from x in Enumerable.Range(0, Minefield.Size)
                    where field.IsMine(x, y) select (X: x, Y: y)).First();
        field.Reveal(mine.X, mine.Y);
        Assert.True(field.Lost);
        Assert.False(field.Won);
    }
}

