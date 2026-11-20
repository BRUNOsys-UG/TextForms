using TextForms.Presenters;
using TextForms.Terminal;
using Xunit;

namespace TextForms.Tests;

public sealed class HostPresenterTests
{
    private class HostControl : Control, ITextFormsContent { public string TerminalText => "fallback"; }
    private sealed class DerivedHost : HostControl { }
    private sealed class Presenter(string caption) : ControlPresenter
    {
        public bool Disposed;
        public int Keys, Clicks, Version;
        public override void Paint(Control control, Canvas canvas, PaintContext context)
        {
            Version = context.GetInvalidationVersion(control);
            canvas.Fill(' ', context.StyleOf(control));
            canvas.DrawText(0, 0, caption.AsSpan(), context.StyleOf(control));
        }
        public override bool WantsKey(Control control, Keys key) => key == System.Windows.Forms.Keys.Right;
        public override void HandleKey(Control control, Keys key) => Keys++;
        public override void HandleClick(Control control, Size size, Point cell, MouseEventArgs e) => Clicks++;
        public override void Dispose() => Disposed = true;
    }

    [Fact]
    public void ExplicitNearestRegistrationOverridesContentAndFactoryBelongsToSession()
    {
        var options = new TextFormsOptions();
        int factories = 0;
        options.Presenters.Register<Control>(() => new Presenter("base"));
        var instances = new List<Presenter>();
        options.Presenters.Register<HostControl>(() => { factories++; var presenter = new Presenter("host"); instances.Add(presenter); return presenter; });
        Assert.False(options.Presenters.TryRegister<HostControl>(() => new Presenter("unwanted default")));
        for (int run = 0; run < 2; run++)
        {
            using (var tui = new Tui(options))
            using (var form = new Form())
            {
                form.Controls.Add(new DerivedHost { Bounds = new Rectangle(14, 15, 140, 30) });
                form.Controls.Add(new HostControl { Bounds = new Rectangle(14, 60, 140, 30) });
                tui.Session.Show(form); tui.Pump();
                Assert.Contains("host", tui.Screen); Assert.DoesNotContain("fallback", tui.Screen);
                Assert.Equal(run + 1, factories);
            }
            Assert.True(instances[run].Disposed);
        }
        Assert.NotSame(instances[0], instances[1]);
    }

    [Fact]
    public void RegistrationsAreSnapshotsAndInvalidationAndInputReachHost()
    {
        var first = new Presenter("first");
        var options = new TextFormsOptions { Density = LayoutDensity.Compact };
        options.Presenters.Register<HostControl>(() => first);
        using (var tui = new Tui(options))
        using (var form = new Form())
        {
            options.Presenters.Register<HostControl>(() => new Presenter("second"));
            var control = new HostControl { Bounds = new Rectangle(14, 15, 140, 30), TabStop = true };
            form.Controls.Add(control); tui.Session.Show(form); control.Focus(); tui.Pump();
            Assert.Contains("first", tui.Screen);
            int version = first.Version;
            control.Invalidate(); tui.Pump(); Assert.True(first.Version > version);
            tui.Terminal.Press(ConsoleKey.RightArrow); tui.Pump(); Assert.Equal(1, first.Keys);
            var at = tui.Find("first"); tui.Terminal.Click(at.X, at.Y); tui.Pump(); Assert.Equal(1, first.Clicks);
            Tui.AssertNoHandles(form);
        }
        using var next = new Tui(options); using var nextForm = new Form();
        nextForm.Controls.Add(new HostControl { Bounds = new Rectangle(14, 15, 140, 30) });
        next.Session.Show(nextForm); next.Pump(); Assert.Contains("second", next.Screen);
    }

    [Fact]
    public void FocusMovesBetweenSplitContainerPanelsWithoutNativeWindows()
    {
        using var tui = new Tui(); using var form = new Form();
        var split = new SplitContainer { Dock = DockStyle.Fill };
        var left = new TreeView { Dock = DockStyle.Fill };
        var right = new Panel { Dock = DockStyle.Fill };
        var list = new ListView { Dock = DockStyle.Fill, View = View.Details };
        list.Columns.Add("Name"); list.Items.Add("Row");
        split.Panel1.Controls.Add(left); right.Controls.Add(list); split.Panel2.Controls.Add(right); form.Controls.Add(split);
        tui.Session.Show(form); left.Focus(); tui.Pump();
        list.Focus(); tui.Pump(); Assert.True(list.Focused);
        tui.Terminal.Press(ConsoleKey.End); tui.Pump(); Assert.True(list.Items[0].Selected);
        left.Focus(); tui.Pump(); Assert.True(left.Focused);
        Tui.AssertNoHandles(form);
    }
}
