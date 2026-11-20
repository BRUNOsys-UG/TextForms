using Xunit;

namespace TextForms.Tests;

public sealed class ThreadingTests
{
    [Fact]
    public void InvokeFromBackgroundThreadRunsOnUiThread()
    {
        using var tui = new Tui();
        using var form = new Form();
        var label = new Label { Text = "alt", AutoSize = true };
        form.Controls.Add(label);
        tui.Session.Show(form);
        int uiThread = Environment.CurrentManagedThreadId;
        Assert.False(label.InvokeRequired);

        bool invokeRequired = false;
        int invokedOn = -1;
        object? beginInvokeResult = null;
        Task worker = Task.Run(() =>
        {
            invokeRequired = label.InvokeRequired;
            label.Invoke(() =>
            {
                invokedOn = Environment.CurrentManagedThreadId;
                label.Text = "neu";
            });
            IAsyncResult pending = label.BeginInvoke(new Func<int, int>(x => x * 2), 21);
            beginInvokeResult = label.EndInvoke(pending);
        });

        // The test itself has to stay on the session's thread, so it pumps instead of awaiting.
        tui.PumpUntil(() => worker.IsCompleted);
        Assert.Null(worker.Exception);

        Assert.True(invokeRequired);
        Assert.Equal(uiThread, invokedOn);
        Assert.Equal("neu", label.Text);
        Assert.Equal(42, beginInvokeResult);
        Assert.Contains("neu", tui.Screen);
    }

    [Fact]
    public void AwaitInEventHandlerContinuesOnUiThread()
    {
        using var tui = new Tui();
        using var form = new Form();
        var button = new Button { Text = "Start" };
        form.Controls.Add(button);
        int uiThread = Environment.CurrentManagedThreadId;
        int continuedOn = -1;
        button.Click += async (_, _) =>
        {
            await Task.Delay(20);
            continuedOn = Environment.CurrentManagedThreadId;
            button.Text = "Fertig";
        };
        tui.Session.Show(form);

        tui.Terminal.Press(ConsoleKey.Enter);
        tui.PumpUntil(() => continuedOn != -1);

        Assert.Equal(uiThread, continuedOn);
        Assert.Contains("Fertig", tui.Screen);
    }

    [Fact]
    public void WinFormsTimerTicks()
    {
        using var tui = new Tui();
        using var form = new Form();
        using var timer = new System.Windows.Forms.Timer { Interval = 15 };
        int ticks = 0;
        timer.Tick += (_, _) => ticks++;
        tui.Session.Show(form);

        timer.Start();
        tui.PumpUntil(() => ticks >= 2);
        timer.Stop();

        Tui.AssertNoHandles(form);
    }
}
