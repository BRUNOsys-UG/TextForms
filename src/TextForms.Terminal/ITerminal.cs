using System.Diagnostics.CodeAnalysis;
using System.Drawing;

namespace TextForms.Terminal;

/// <summary>Something a user did at the terminal.</summary>
public abstract record InputEvent;

/// <summary>
/// A key press. <see cref="Key"/> is 0 when the terminal only delivered a character.
/// <see cref="KeyChar"/> is '\0' for keys that produce no character.
/// </summary>
public sealed record KeyInputEvent(ConsoleKey Key, char KeyChar, ConsoleModifiers Modifiers = 0) : InputEvent;

public enum MouseButton
{
    None,
    Left,
    Right,
    Middle,
}

public enum MouseAction
{
    Down,
    Up,
    Move,
    Wheel,
}

/// <summary>
/// A mouse event. <see cref="Position"/> is the cell under the pointer, relative to the top-left
/// corner of the terminal. For <see cref="MouseAction.Move"/>, <see cref="Button"/> is the button
/// that is held down, if any.
/// </summary>
public sealed record MouseInputEvent(
    Point Position,
    MouseAction Action,
    MouseButton Button = MouseButton.None,
    int WheelDelta = 0) : InputEvent;

/// <summary>
/// The physical terminal of one session: its size, an output channel for VT sequences
/// and an input channel. Implementations exist for the local console and for scripted tests;
/// SSH/Telnet streams and browsers can be added the same way.
/// </summary>
public interface ITerminal
{
    /// <summary>Known or advertised client capabilities; unknown values remain null.</summary>
    TerminalCapabilities Capabilities => new();

    /// <summary>Requests a client-side bell. True means sent, not necessarily audible.</summary>
    bool RequestBell()
    {
        if (Capabilities.Bell == false) return false;
        Write("\a");
        return true;
    }

    /// <summary>Current size in character cells. May change at any time.</summary>
    Size Size { get; }

    /// <summary>Physical character-cell dimensions, when known; null when the terminal cannot report them.</summary>
    Size? CellPixelSize => null;

    /// <summary>Prepares the terminal for full-screen output.</summary>
    void Enter();

    /// <summary>Restores the terminal to the state before <see cref="Enter"/>.</summary>
    void Leave();

    /// <summary>Sends text and VT control sequences to the terminal.</summary>
    void Write(string data);

    /// <summary>Waits up to <paramref name="timeout"/> for the next input event.</summary>
    bool TryReadInput(TimeSpan timeout, [NotNullWhen(true)] out InputEvent? input);
}
