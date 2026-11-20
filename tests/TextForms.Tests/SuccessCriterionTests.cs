using HelloForms;
using Xunit;
using Xunit.Abstractions;

namespace TextForms.Tests;

/// <summary>
/// The milestone from IDEA.md §12: an ordinary form with its designer file (Fixtures/MainForm.cs
/// and MainForm.Designer.cs) is operated through the terminal without any change to either file.
/// </summary>
public sealed class SuccessCriterionTests(ITestOutputHelper output)
{
    [Fact]
    public void UserTypesText_ActivatesButton_ExistingHandlerUpdatesLabel()
    {
        using var tui = new Tui();
        using var form = new MainForm();
        tui.Session.Show(form);

        tui.Terminal.Type("Hallo Welt").Press(ConsoleKey.Tab).Press(ConsoleKey.Enter);
        tui.Pump();
        output.WriteLine(tui.Screen);

        Assert.Equal("Hallo Welt", form.Controls["label1"]!.Text);
        Assert.Equal("Hallo Welt", form.Controls["textBox1"]!.Text);
        Assert.Same(form.Controls["button1"], tui.Session.FocusedControl);
        Tui.AssertNoHandles(form);
    }

    [Fact]
    public void RunReturnsWhenMainFormIsClosed()
    {
        using var tui = new Tui();
        var form = new MainForm();
        bool closed = false;
        form.FormClosed += (_, _) => closed = true;

        tui.Terminal.Type("x").Press(ConsoleKey.F4, ConsoleModifiers.Control);
        tui.Session.Run(form);

        Assert.True(closed);
        Assert.True(form.IsDisposed);
        Assert.Null(tui.Session.ActiveForm);
    }
}
