using System.Text;

namespace TextForms.Terminal;

/// <summary>Separates XTGETTCAP replies from input, including replies arriving after startup.</summary>
internal sealed class XtGetTcap(TerminalCapabilities initial, TimeProvider? timeProvider = null)
{
    // Separate queries: an unsupported name must not prevent processing the other names.
    internal const string Queries = "\x1bP+q436f\x1b\\\x1bP+q524742\x1b\\\x1bP+q62656c\x1b\\";
    private readonly List<InputEvent> _held = [];
    private readonly StringBuilder _text = new();
    private long _started;
    private bool _rgb;
    private readonly TimeProvider _time = timeProvider ?? TimeProvider.System;
    internal Queue<InputEvent> Input { get; } = new();
    internal TerminalCapabilities Capabilities { get; private set; } = initial;

    internal void Push(InputEvent input)
    {
        Expire();
        if (input is not KeyInputEvent { KeyChar: not '\0' } key)
        {
            if (!IsResponse()) Release();
            Input.Enqueue(input);
            return;
        }

        if (_held.Count == 0)
        {
            if (key.KeyChar is not ('\x1b' or '\x90'))
            {
                Input.Enqueue(input);
                return;
            }
            _started = _time.GetTimestamp();
        }

        _held.Add(input);
        _text.Append(key.KeyChar);
        string text = _text.ToString();
        string prefix = text[0] == '\x90' ? "\x90" : "\x1bP";
        string success = prefix + "1+r";
        string failure = prefix + "0+r";
        if (success.StartsWith(text, StringComparison.Ordinal) || failure.StartsWith(text, StringComparison.Ordinal))
            return;
        bool recognized = text.StartsWith(success, StringComparison.Ordinal) || text.StartsWith(failure, StringComparison.Ordinal);
        if (!recognized)
        {
            // Retry a new Escape rather than losing the start of a following response.
            _held.RemoveAt(_held.Count - 1);
            Release();
            Push(input);
            return;
        }

        int terminator = text.EndsWith("\x1b\\", StringComparison.Ordinal) ? 2 : text.EndsWith('\x9c') ? 1 : 0;
        if (terminator != 0)
        {
            if (text.StartsWith(success, StringComparison.Ordinal))
                Apply(text[success.Length..^terminator]);
            Clear(); // Negative replies mean query unsupported, not feature unsupported.
        }
        else if (_held.Count >= 4096)
        {
            Clear(); // Bound memory even for a broken or hostile peer.
        }
    }

    /// <summary>Release a lone Escape promptly; bound incomplete response lifetime as well.</summary>
    internal void Expire()
    {
        if (_held.Count == 0) return;
        bool response = IsResponse();
        if (_time.GetElapsedTime(_started) < TimeSpan.FromMilliseconds(response ? 1000 : 50)) return;
        if (response) Clear();
        else Release();
    }

    private bool IsResponse() => _text.ToString() is var text
        && (text.StartsWith("\x1bP1+r", StringComparison.Ordinal) || text.StartsWith("\x1bP0+r", StringComparison.Ordinal)
            || text.StartsWith("\u00901+r", StringComparison.Ordinal) || text.StartsWith("\u00900+r", StringComparison.Ordinal));

    private void Release()
    {
        foreach (InputEvent input in _held) Input.Enqueue(input);
        Clear();
    }

    private void Clear()
    {
        _held.Clear();
        _text.Clear();
    }

    private void Apply(string payload)
    {
        foreach (string pair in payload.Split(';'))
        {
            int equals = pair.IndexOf('=');
            string name;
            string value;
            try
            {
                name = Encoding.ASCII.GetString(Convert.FromHexString(equals < 0 ? pair : pair[..equals]));
                value = equals < 0 ? "" : Encoding.ASCII.GetString(Convert.FromHexString(pair[(equals + 1)..]));
            }
            catch (FormatException) { continue; }

            if (name == "RGB" && value != "0")
            {
                _rgb = true;
                Capabilities = Capabilities with
                {
                    ColorDepth = TerminalColorDepth.TrueColor,
                    VirtualTerminal = true,
                    Evidence = "XTGETTCAP RGB",
                };
            }
            else if (name is "Co" or "colors" && !_rgb
                && int.TryParse(value, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out int colors)
                && colors >= 0)
            {
                TerminalColorDepth depth = colors >= 16777216 ? TerminalColorDepth.TrueColor
                    : colors >= 256 ? TerminalColorDepth.Ansi256
                    : colors >= 16 ? TerminalColorDepth.Ansi16
                    : colors >= 8 ? TerminalColorDepth.Ansi8 : TerminalColorDepth.Monochrome;
                Capabilities = Capabilities with { ColorDepth = depth, VirtualTerminal = true, Evidence = $"XTGETTCAP Co={colors}" };
            }
            else if (name is "bel" or "bl" && value == "\a")
                Capabilities = Capabilities with { Bell = true, Evidence = Capabilities.Evidence + "; XTGETTCAP bel" };
        }
    }
}
