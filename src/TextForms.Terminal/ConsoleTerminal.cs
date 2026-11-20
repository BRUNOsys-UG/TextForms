using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Text;

namespace TextForms.Terminal;

/// <summary>
/// The console the process is attached to: a local terminal window, or the pseudo console
/// that an SSH server provides for a remote session.
/// <para>
/// On Windows, input is read as console input records. That delivers mouse events and exact
/// key codes, and the same code works in the classic console host, in Windows Terminal and
/// behind a pseudo console.
/// </para>
/// </summary>
public sealed class ConsoleTerminal : ITerminal
{
    private readonly TerminalCapabilities _environmentCapabilities =
        TerminalCapabilities.Detect(Environment.GetEnvironmentVariable, OperatingSystem.IsWindows());

    public TerminalCapabilities Capabilities => _capabilityReplies?.Capabilities ?? _environmentCapabilities;

    /// <summary>Startup budget for XTGETTCAP replies. Zero disables queries. Maximum: two seconds.</summary>
    public TimeSpan CapabilityQueryTimeout { get; init; } = TimeSpan.FromMilliseconds(200);

    private XtGetTcap? _capabilityReplies;

    private const int StdInputHandle = -10;
    private const int StdOutputHandle = -11;

    private const uint EnableProcessedInput = 0x0001;
    private const uint EnableLineInput = 0x0002;
    private const uint EnableEchoInput = 0x0004;
    private const uint EnableWindowInput = 0x0008;
    private const uint EnableMouseInput = 0x0010;
    private const uint EnableQuickEditMode = 0x0040;
    private const uint EnableExtendedFlags = 0x0080;
    private const uint EnableVirtualTerminalInput = 0x0200;

    private const uint EnableProcessedOutput = 0x0001;
    private const uint EnableVirtualTerminalProcessing = 0x0004;

    private const ushort KeyEvent = 0x0001;
    private const ushort MouseEvent = 0x0002;
    private const uint MouseMoved = 0x0001;
    private const uint MouseWheeled = 0x0004;

    private static readonly UTF8Encoding s_utf8 = new(encoderShouldEmitUTF8Identifier: false);

    private readonly Queue<InputEvent> _pending = new();
    private Stream? _output;
    private Encoding? _savedOutputEncoding;
    private bool _savedTreatControlCAsInput;
    private uint? _savedOutputMode;
    private uint? _savedInputMode;
    private IntPtr _inputHandle;
    private IntPtr _outputHandle;
    private uint _mouseButtons;

    public Size Size
    {
        get
        {
            try
            {
                return new Size(Console.WindowWidth, Console.WindowHeight);
            }
            catch (IOException)
            {
                return new Size(80, 25);
            }
        }
    }

    public Size? CellPixelSize
    {
        get
        {
            // A pseudo console's legacy font metrics need not describe the user's terminal font.
            if (!OperatingSystem.IsWindows() || !string.IsNullOrEmpty(Environment.GetEnvironmentVariable("WT_SESSION"))
                || !string.IsNullOrEmpty(Environment.GetEnvironmentVariable("SSH_CONNECTION"))) return null;
            if (GetCurrentConsoleFont(GetStdHandle(StdOutputHandle), false, out ConsoleFontInfo font)
                && font.Width > 0 && font.Height > 0) return new Size(font.Width, font.Height);
            return null;
        }
    }

    public void Enter()
    {
        if (_output is not null)
        {
            return;
        }

        if (Capabilities.VirtualTerminal == false)
            throw new NotSupportedException("This terminal advertises no VT support (TERM=dumb); TextForms requires cursor-addressable VT output.");

        if (CapabilityQueryTimeout < TimeSpan.Zero || CapabilityQueryTimeout > TimeSpan.FromSeconds(2))
            throw new ArgumentOutOfRangeException(nameof(CapabilityQueryTimeout));

        if (OperatingSystem.IsWindows()
            ? !GetConsoleMode(GetStdHandle(StdInputHandle), out _) || !GetConsoleMode(GetStdHandle(StdOutputHandle), out _)
            : Console.IsInputRedirected || Console.IsOutputRedirected)
        {
            throw new InvalidOperationException(
                "TextForms needs an interactive terminal: standard input and output must not be redirected. " +
                "A WinForms application has to be built with OutputType 'Exe' to be attached to a console.");
        }

        _savedOutputEncoding = Console.OutputEncoding;
        Console.OutputEncoding = s_utf8;
        // A GUI app may have attached to its parent console after ConsolePal cached
        // its original input handle. Use the current native handles on Windows;
        // ConfigureWindowsConsole already saves/restores the processed-input bit.
        if (!OperatingSystem.IsWindows())
        {
            _savedTreatControlCAsInput = Console.TreatControlCAsInput;
            Console.TreatControlCAsInput = true;
        }
        ConfigureWindowsConsole();

        _output = OperatingSystem.IsWindows()
            ? new FileStream(new Microsoft.Win32.SafeHandles.SafeFileHandle(_outputHandle, ownsHandle: false), FileAccess.Write)
            : Console.OpenStandardOutput();

        // Alternate screen buffer, cursor hidden, no automatic line wrap.
        Write("\x1b[?1049h\x1b[?25l\x1b[?7l");
        if (CapabilityQueryTimeout > TimeSpan.Zero)
        {
            _capabilityReplies = new XtGetTcap(_environmentCapabilities);
            Write(XtGetTcap.Queries);
            long start = Stopwatch.GetTimestamp();
            while (CapabilityQueryTimeout - Stopwatch.GetElapsedTime(start) is var remaining && remaining > TimeSpan.Zero)
            {
                if (!TryReadRawInput(remaining, out InputEvent? input)) break;
                _capabilityReplies.Push(input);
            }
        }
    }

    public void Leave()
    {
        if (_output is null)
        {
            return;
        }

        Write("\x1b[0m\x1b[?7h\x1b[?25h\x1b[?1049l");
        _output = null;

        if (OperatingSystem.IsWindows())
        {
            if (_savedInputMode is { } inputMode)
            {
                SetConsoleMode(_inputHandle, inputMode);
                _savedInputMode = null;
            }

            if (_savedOutputMode is { } outputMode)
            {
                SetConsoleMode(_outputHandle, outputMode);
                _savedOutputMode = null;
            }
        }

        if (!OperatingSystem.IsWindows()) Console.TreatControlCAsInput = _savedTreatControlCAsInput;
        if (_savedOutputEncoding is not null)
        {
            Console.OutputEncoding = _savedOutputEncoding;
        }
    }

    public void Write(string data)
    {
        if (_output is null)
        {
            return;
        }

        byte[] bytes = s_utf8.GetBytes(data);
        _output.Write(bytes, 0, bytes.Length);
        _output.Flush();
    }

    public bool TryReadInput(TimeSpan timeout, [NotNullWhen(true)] out InputEvent? input)
    {
        if (_capabilityReplies is null) return TryReadRawInput(timeout, out input);
        long start = Stopwatch.GetTimestamp();
        while (true)
        {
            _capabilityReplies.Expire();
            if (_capabilityReplies.Input.TryDequeue(out input)) return true;
            TimeSpan remaining = timeout - Stopwatch.GetElapsedTime(start);
            TimeSpan wait = remaining > TimeSpan.Zero ? remaining : TimeSpan.Zero;
            if (wait > TimeSpan.FromMilliseconds(50)) wait = TimeSpan.FromMilliseconds(50);
            if (TryReadRawInput(wait, out InputEvent? raw))
                _capabilityReplies.Push(raw);
            else if (Stopwatch.GetElapsedTime(start) >= timeout)
            {
                _capabilityReplies.Expire();
                return _capabilityReplies.Input.TryDequeue(out input);
            }
            if (Stopwatch.GetElapsedTime(start) >= timeout)
                return _capabilityReplies.Input.TryDequeue(out input);
        }
    }

    private bool TryReadRawInput(TimeSpan timeout, [NotNullWhen(true)] out InputEvent? input)
    {
        if (_pending.TryDequeue(out input))
        {
            return true;
        }

        return _savedInputMode is not null ? TryReadRecord(timeout, out input) : TryReadKey(timeout, out input);
    }

    // --- Portable input: keys only -----------------------------------------------------------

    private static bool TryReadKey(TimeSpan timeout, [NotNullWhen(true)] out InputEvent? input)
    {
        long start = Stopwatch.GetTimestamp();
        while (true)
        {
            if (Console.KeyAvailable)
            {
                ConsoleKeyInfo key = Console.ReadKey(intercept: true);
                input = new KeyInputEvent(key.Key, key.KeyChar, key.Modifiers);
                return true;
            }

            if (Stopwatch.GetElapsedTime(start) >= timeout)
            {
                input = null;
                return false;
            }

            Thread.Sleep(5);
        }
    }

    // --- Windows console input records: keys and mouse ---------------------------------------

    private bool TryReadRecord(TimeSpan timeout, [NotNullWhen(true)] out InputEvent? input)
    {
        long start = Stopwatch.GetTimestamp();
        while (true)
        {
            TimeSpan remaining = timeout - Stopwatch.GetElapsedTime(start);
            uint milliseconds = remaining > TimeSpan.Zero ? (uint)Math.Min(remaining.TotalMilliseconds, int.MaxValue) : 0;
            if (WaitForSingleObject(_inputHandle, milliseconds) != 0
                || !ReadConsoleInputW(_inputHandle, out InputRecord record, 1, out uint read)
                || read == 0)
            {
                input = null;
                return false;
            }

            Translate(record);
            if (_pending.TryDequeue(out input))
            {
                return true;
            }

            if (Stopwatch.GetElapsedTime(start) >= timeout)
            {
                return false;
            }
        }
    }

    private void Translate(in InputRecord record)
    {
        if (record.EventType == KeyEvent)
        {
            TranslateKey(record);
        }
        else if (record.EventType == MouseEvent)
        {
            TranslateMouse(record);
        }
    }

    private void TranslateKey(in InputRecord record)
    {
        const ushort Shift = 0x10, Control = 0x11, Alt = 0x12, CapsLock = 0x14, NumLock = 0x90, ScrollLock = 0x91;
        const ushort LeftWindows = 0x5B, RightWindows = 0x5C;

        ushort virtualKey = record.VirtualKeyCode;
        char character = record.UnicodeChar;
        if (record.KeyDown == 0)
        {
            // A character composed with Alt+numpad is delivered when Alt is released.
            if (virtualKey == Alt && character != '\0')
            {
                _pending.Enqueue(new KeyInputEvent(0, character));
            }

            return;
        }

        if (virtualKey is Shift or Control or Alt or CapsLock or NumLock or ScrollLock or LeftWindows or RightWindows)
        {
            return;
        }

        ConsoleModifiers modifiers = 0;
        if ((record.ControlKeyState & 0x0010) != 0)
        {
            modifiers |= ConsoleModifiers.Shift;
        }

        if ((record.ControlKeyState & 0x000C) != 0)
        {
            modifiers |= ConsoleModifiers.Control;
        }

        if ((record.ControlKeyState & 0x0003) != 0)
        {
            modifiers |= ConsoleModifiers.Alt;
        }

        for (int i = 0; i < Math.Max((ushort)1, record.RepeatCount); i++)
        {
            _pending.Enqueue(new KeyInputEvent((ConsoleKey)virtualKey, character, modifiers));
        }
    }

    private void TranslateMouse(in InputRecord record)
    {
        // Mouse positions refer to the screen buffer; the terminal shows a window of it.
        var position = new Point(record.MouseX, record.MouseY);
        if (GetConsoleScreenBufferInfo(_outputHandle, out ScreenBufferInfo info))
        {
            position.Offset(-info.WindowLeft, -info.WindowTop);
        }

        uint buttons = record.MouseButtonState & 0x7;
        if ((record.MouseEventFlags & MouseWheeled) != 0)
        {
            _pending.Enqueue(new MouseInputEvent(position, MouseAction.Wheel, WheelDelta: (short)(record.MouseButtonState >> 16)));
            return;
        }

        if ((record.MouseEventFlags & MouseMoved) != 0)
        {
            _pending.Enqueue(new MouseInputEvent(position, MouseAction.Move, ToButton(buttons)));
            _mouseButtons = buttons;
            return;
        }

        // Button press, release or the second press of a double click.
        uint changed = buttons ^ _mouseButtons;
        _mouseButtons = buttons;
        for (uint mask = 1; mask <= 4; mask <<= 1)
        {
            if ((changed & mask) != 0)
            {
                MouseAction action = (buttons & mask) != 0 ? MouseAction.Down : MouseAction.Up;
                _pending.Enqueue(new MouseInputEvent(position, action, ToButton(mask)));
            }
        }
    }

    private static MouseButton ToButton(uint state) =>
        (state & 1) != 0 ? MouseButton.Left
        : (state & 2) != 0 ? MouseButton.Right
        : (state & 4) != 0 ? MouseButton.Middle
        : MouseButton.None;

    private void ConfigureWindowsConsole()
    {
        if (!OperatingSystem.IsWindows())
        {
            return;
        }

        _outputHandle = GetStdHandle(StdOutputHandle);
        if (GetConsoleMode(_outputHandle, out uint outputMode))
        {
            _savedOutputMode = outputMode;
            SetConsoleMode(_outputHandle, outputMode | EnableProcessedOutput | EnableVirtualTerminalProcessing);
        }

        _inputHandle = GetStdHandle(StdInputHandle);
        if (GetConsoleMode(_inputHandle, out uint inputMode))
        {
            // Raw input records with mouse reporting. Quick-edit mode has to go, because it
            // makes the console use the mouse for text selection instead of reporting it.
            uint mode = (inputMode | EnableMouseInput | EnableWindowInput | EnableExtendedFlags)
                & ~(EnableQuickEditMode | EnableLineInput | EnableEchoInput | EnableProcessedInput | EnableVirtualTerminalInput);
            if (SetConsoleMode(_inputHandle, mode))
            {
                _savedInputMode = inputMode;
            }
        }
    }

    [StructLayout(LayoutKind.Explicit, Size = 20, CharSet = CharSet.Unicode)]
    private struct InputRecord
    {
        [FieldOffset(0)] public ushort EventType;

        // KEY_EVENT_RECORD
        [FieldOffset(4)] public int KeyDown;
        [FieldOffset(8)] public ushort RepeatCount;
        [FieldOffset(10)] public ushort VirtualKeyCode;
        [FieldOffset(14)] public char UnicodeChar;
        [FieldOffset(16)] public uint ControlKeyState;

        // MOUSE_EVENT_RECORD
        [FieldOffset(4)] public short MouseX;
        [FieldOffset(6)] public short MouseY;
        [FieldOffset(8)] public uint MouseButtonState;
        [FieldOffset(16)] public uint MouseEventFlags;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct ConsoleFontInfo
    {
        public uint Index;
        public short Width;
        public short Height;
    }

    [DllImport("kernel32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetCurrentConsoleFont(IntPtr output, [MarshalAs(UnmanagedType.Bool)] bool maximumWindow, out ConsoleFontInfo font);

    [StructLayout(LayoutKind.Sequential)]
    private struct ScreenBufferInfo
    {
        public short SizeX;
        public short SizeY;
        public short CursorX;
        public short CursorY;
        public ushort Attributes;
        public short WindowLeft;
        public short WindowTop;
        public short WindowRight;
        public short WindowBottom;
        public short MaximumWindowSizeX;
        public short MaximumWindowSizeY;
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern IntPtr GetStdHandle(int nStdHandle);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetConsoleMode(IntPtr hConsoleHandle, out uint lpMode);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetConsoleMode(IntPtr hConsoleHandle, uint dwMode);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern uint WaitForSingleObject(IntPtr hHandle, uint dwMilliseconds);

    [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool ReadConsoleInputW(IntPtr hConsoleInput, out InputRecord lpBuffer, uint nLength, out uint lpNumberOfEventsRead);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetConsoleScreenBufferInfo(IntPtr hConsoleOutput, out ScreenBufferInfo lpConsoleScreenBufferInfo);
}
