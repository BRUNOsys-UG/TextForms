using System.ComponentModel;
using Xunit;

namespace TextForms.Tests;

public sealed class CustomContentTests
{
    [Fact]
    public void OwnerDrawnButton_RendersReadableContentAndKeepsClickBehavior()
    {
        using var tui = new Tui(new TextFormsOptions { Density = LayoutDensity.Compact });
        using var form = new Form { Text = "Custom controls", ClientSize = new(500, 250) };
        var button = new ContentButton { Text = "Open", Bounds = new(20, 30, 350, 100) };
        bool clicked = false;
        button.Click += (_, _) => clicked = true;
        form.Controls.Add(button);
        tui.Session.Show(form); tui.Pump();
        Assert.Contains("Readable card title", tui.Screen);
        Assert.Contains("Readable details", tui.Screen);
        var point = tui.Find("Readable card title");
        tui.Terminal.Click(point.X + 1, point.Y); tui.Pump();
        Assert.True(clicked);
        button.Description = "Changed details"; tui.Pump();
        Assert.Contains("Changed details", tui.Screen);
        Tui.AssertNoHandles(form);
    }

    private sealed class ContentButton : Button, ITextFormsContent
    {
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        internal string Description { get; set; } = "Readable details";
        public string TerminalText => "Readable card title\n" + Description;
    }
}
