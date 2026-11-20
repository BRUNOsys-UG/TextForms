using TextForms.Terminal;
using Xunit;

// Sessions are bound to threads and the runtime hooks are process-wide.
[assembly: CollectionBehavior(DisableTestParallelization = true)]

namespace TextForms.Tests;

/// <summary>A terminal session without a user, driven by scripted key presses.</summary>
internal sealed class Tui : IDisposable
{
    public Tui(TextFormsOptions? options = null) => Session = new TerminalSession(Terminal, options);

    public ScriptedTerminal Terminal { get; } = new();

    public TerminalSession Session { get; }

    public string Screen => Session.Screen.ToString();

    /// <summary>Processes all queued input and renders the result.</summary>
    public void Pump()
    {
        Session.ProcessPendingInput();
        Session.Render();
    }

    /// <summary>Keeps the UI thread working until the condition holds.</summary>
    public void PumpUntil(Func<bool> condition, int timeoutMilliseconds = 5000)
    {
        long start = Environment.TickCount64;
        while (!condition())
        {
            Assert.True(Environment.TickCount64 - start < timeoutMilliseconds, "Timed out waiting for the UI thread.");
            Session.ProcessPendingInput();
            Thread.Sleep(5);
        }

        Session.Render();
    }

    /// <summary>Position of a text on the virtual screen.</summary>
    public Point Find(string text) =>
        Session.Screen.Find(text)
        ?? throw new InvalidOperationException($"'{text}' is not on the screen:{Environment.NewLine}{Screen}");

    /// <summary>The rows of a screen area whose top-left corner is where <paramref name="topLeft"/> starts.</summary>
    public string[] CutOut(string topLeft, int width, int height)
    {
        Point origin = Find(topLeft);
        return Enumerable.Range(origin.Y, height)
            .Select(y => Session.Screen.GetLine(y).Substring(origin.X, width))
            .ToArray();
    }

    public void Dispose() => Session.Dispose();

    public static void AssertNoHandles(Control root)
    {
        Assert.False(root.IsHandleCreated, $"{root.GetType().Name} '{root.Name}' has a native window handle.");
        foreach (Control child in root.Controls)
        {
            AssertNoHandles(child);
        }
    }
}
