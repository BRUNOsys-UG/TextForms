using System.Diagnostics.CodeAnalysis;
using System.Drawing;
using System.Text;

namespace TextForms.Terminal;

/// <summary>
/// A terminal without a user: input comes from a queue, output is collected in memory.
/// Used to drive a session from automated tests.
/// </summary>
public sealed class ScriptedTerminal : ITerminal
{
    private readonly Queue<InputEvent> _input = new();
    private int _emptyReads;

    public ScriptedTerminal(int width = 100, int height = 30) => Size = new Size(width, height);

    public Size Size { get; set; }

    public TerminalCapabilities Capabilities { get; set; } = new()
    {
        ColorDepth = TerminalColorDepth.TrueColor,
        VirtualTerminal = true,
        Mouse = true,
        Bell = true,
        Evidence = "Scripted terminal",
    };

    public Size? CellPixelSize { get; set; }

    /// <summary>Everything written to the terminal so far.</summary>
    public StringBuilder Output { get; } = new();

    public bool IsEntered { get; private set; }

    /// <summary>
    /// How often an empty queue may be polled in a row before the script counts as stuck.
    /// Without this limit, a modal loop waiting for input that never comes would hang the test.
    /// </summary>
    public int MaxEmptyReads { get; set; } = 50;

    public void Enter() => IsEntered = true;

    public void Leave() => IsEntered = false;

    public void Write(string data) => Output.Append(data);

    public bool TryReadInput(TimeSpan timeout, [NotNullWhen(true)] out InputEvent? input)
    {
        if (_input.TryDequeue(out input))
        {
            _emptyReads = 0;
            return true;
        }

        if (++_emptyReads > MaxEmptyReads)
        {
            throw new InvalidOperationException(
                "The scripted input is exhausted, but the session is still waiting for input.");
        }

        return false;
    }

    public ScriptedTerminal Enqueue(InputEvent input)
    {
        _input.Enqueue(input);
        _emptyReads = 0;
        return this;
    }

    /// <summary>Queues a key that produces no text, or a control key such as Enter or Tab.</summary>
    public ScriptedTerminal Press(ConsoleKey key, ConsoleModifiers modifiers = 0)
    {
        char character = key switch
        {
            ConsoleKey.Enter => '\r',
            ConsoleKey.Tab => '\t',
            ConsoleKey.Escape => '\x1b',
            ConsoleKey.Backspace => '\b',
            ConsoleKey.Spacebar => ' ',
            >= ConsoleKey.A and <= ConsoleKey.Z when (modifiers & ConsoleModifiers.Control) != 0 =>
                (char)(key - ConsoleKey.A + 1),
            >= ConsoleKey.A and <= ConsoleKey.Z =>
                (char)((modifiers & ConsoleModifiers.Shift) != 0 ? 'A' + (key - ConsoleKey.A) : 'a' + (key - ConsoleKey.A)),
            >= ConsoleKey.D0 and <= ConsoleKey.D9 => (char)('0' + (key - ConsoleKey.D0)),
            _ => '\0',
        };
        return Enqueue(new KeyInputEvent(key, character, modifiers));
    }

    /// <summary>Queues a left click (button down and up) on a terminal cell.</summary>
    public ScriptedTerminal Click(int x, int y)
    {
        Enqueue(new MouseInputEvent(new Point(x, y), MouseAction.Down, MouseButton.Left));
        return Enqueue(new MouseInputEvent(new Point(x, y), MouseAction.Up, MouseButton.Left));
    }

    /// <summary>Queues the key presses that type <paramref name="text"/>.</summary>
    public ScriptedTerminal Type(string text)
    {
        foreach (char character in text)
        {
            ConsoleKey key = character switch
            {
                >= 'a' and <= 'z' => ConsoleKey.A + (character - 'a'),
                >= 'A' and <= 'Z' => ConsoleKey.A + (character - 'A'),
                >= '0' and <= '9' => ConsoleKey.D0 + (character - '0'),
                ' ' => ConsoleKey.Spacebar,
                _ => 0,
            };
            ConsoleModifiers modifiers = char.IsUpper(character) ? ConsoleModifiers.Shift : 0;
            Enqueue(new KeyInputEvent(key, character, modifiers));
        }

        return this;
    }
}
