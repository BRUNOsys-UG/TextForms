using System.Drawing;
using System.Text;

namespace TextForms.Terminal;

public enum TerminalColorDepth
{
    /// <summary>Use the terminal profile, falling back to 16 colors when unknown.</summary>
    Auto = -1,
    /// <summary>Only the 16 ANSI palette colors; RGB colors are mapped to the nearest one.</summary>
    Ansi16,

    /// <summary>The xterm 256-color palette.</summary>
    Ansi256,

    /// <summary>24-bit colors.</summary>
    TrueColor,

    Monochrome,
    Ansi8,
}

/// <summary>
/// Sends a <see cref="ScreenBuffer"/> to a terminal as ANSI/VT sequences. It remembers what the
/// terminal currently shows (double buffering) and only transmits cells that changed.
/// </summary>
public sealed class AnsiRenderer
{
    private const string Escape = "\x1b[";

    private readonly ITerminal _terminal;
    private Cell[] _front = [];
    private Size _frontSize;
    private bool _cursorVisible;
    private Point _cursorPosition = new(-1, -1);
    private TerminalColorDepth? _lastColorDepth;

    public AnsiRenderer(ITerminal terminal)
    {
        ArgumentNullException.ThrowIfNull(terminal);
        _terminal = terminal;
    }

    public TerminalColorDepth ColorDepth { get; set; } = TerminalColorDepth.Auto;

    public TerminalColorDepth EffectiveColorDepth => ColorDepth == TerminalColorDepth.Auto
        ? _terminal.Capabilities.ColorDepth is { } depth && depth != TerminalColorDepth.Auto
            ? depth : TerminalColorDepth.Ansi16
        : ColorDepth;

    /// <summary>Forgets what the terminal shows, so the next frame is transmitted completely.</summary>
    public void Invalidate() => _frontSize = Size.Empty;

    /// <summary>
    /// Shows the part of <paramref name="screen"/> that starts at <paramref name="viewportOrigin"/>.
    /// </summary>
    /// <param name="cursor">Cursor position in screen coordinates, or null to hide the cursor.</param>
    public void Present(ScreenBuffer screen, Point viewportOrigin, Point? cursor)
    {
        ArgumentNullException.ThrowIfNull(screen);

        // A late capability reply can change Auto after the first frame was painted.
        TerminalColorDepth depth = EffectiveColorDepth;
        if (_lastColorDepth != depth)
        {
            Invalidate();
            _lastColorDepth = depth;
        }

        Size size = _terminal.Size;
        if (size.Width <= 0 || size.Height <= 0)
        {
            return;
        }

        var output = new StringBuilder();
        bool fullRepaint = size != _frontSize;
        if (fullRepaint)
        {
            // A default Cell has the character '\0', which never equals a painted cell.
            _front = new Cell[size.Width * size.Height];
            _frontSize = size;
            output.Append(Escape).Append("0m").Append(Escape).Append("2J");
        }

        CellStyle? currentStyle = null;
        int lastX = -2;
        int lastY = -1;
        for (int y = 0; y < size.Height; y++)
        {
            for (int x = 0; x < size.Width; x++)
            {
                Cell cell = screen[viewportOrigin.X + x, viewportOrigin.Y + y];
                if (char.IsControl(cell.Character))
                {
                    cell = cell with { Character = ' ' };
                }

                ref Cell front = ref _front[y * size.Width + x];
                if (front == cell)
                {
                    continue;
                }

                front = cell;
                if (y != lastY || x != lastX + 1)
                {
                    AppendCursorPosition(output, x, y);
                }

                if (currentStyle != cell.Style)
                {
                    AppendStyle(output, cell.Style);
                    currentStyle = cell.Style;
                }

                output.Append(cell.Character);
                lastX = x;
                lastY = y;
            }
        }

        bool cellsChanged = currentStyle is not null;
        if (cellsChanged)
        {
            output.Append(Escape).Append("0m");
        }

        Point? target = null;
        if (cursor is { } position)
        {
            var local = new Point(position.X - viewportOrigin.X, position.Y - viewportOrigin.Y);
            if (local.X >= 0 && local.Y >= 0 && local.X < size.Width && local.Y < size.Height)
            {
                target = local;
            }
        }

        if (target is { } visible)
        {
            if (cellsChanged || fullRepaint || !_cursorVisible || visible != _cursorPosition)
            {
                AppendCursorPosition(output, visible.X, visible.Y);
                output.Append(Escape).Append("?25h");
            }

            _cursorVisible = true;
            _cursorPosition = visible;
        }
        else if (_cursorVisible || fullRepaint)
        {
            output.Append(Escape).Append("?25l");
            _cursorVisible = false;
        }

        if (output.Length == 0)
        {
            return;
        }

        if (cellsChanged)
        {
            // Hide the cursor while painting and let terminals that support synchronized
            // output (mode 2026) apply the frame atomically. Others ignore the sequence.
            output.Insert(0, Escape + "?2026h" + Escape + "?25l");
            if (target is null)
            {
                _cursorVisible = false;
            }

            output.Append(Escape).Append("?2026l");
        }

        _terminal.Write(output.ToString());
    }

    private static void AppendCursorPosition(StringBuilder output, int x, int y) =>
        output.Append(Escape).Append(y + 1).Append(';').Append(x + 1).Append('H');

    private void AppendStyle(StringBuilder output, CellStyle style)
    {
        output.Append(Escape).Append('0');
        if ((style.Attributes & TextAttributes.Bold) != 0)
        {
            output.Append(";1");
        }

        if ((style.Attributes & TextAttributes.Italic) != 0)
        {
            output.Append(";3");
        }

        if ((style.Attributes & TextAttributes.Underline) != 0)
        {
            output.Append(";4");
        }

        if ((style.Attributes & TextAttributes.Inverse) != 0)
        {
            output.Append(";7");
        }

        if ((style.Attributes & TextAttributes.Strikeout) != 0)
        {
            output.Append(";9");
        }

        AppendColor(output, style.Foreground, background: false);
        AppendColor(output, style.Background, background: true);
        output.Append('m');
    }

    private void AppendColor(StringBuilder output, TerminalColor color, bool background)
    {
        if (EffectiveColorDepth == TerminalColorDepth.Monochrome) return;
        switch (color.Kind)
        {
            case TerminalColorKind.Default:
                output.Append(background ? ";49" : ";39");
                break;

            case TerminalColorKind.Ansi16:
                AppendPaletteColor(output, color.AnsiIndex, background);
                break;

            default:
                if (EffectiveColorDepth == TerminalColorDepth.TrueColor)
                {
                    output.Append(background ? ";48;2;" : ";38;2;")
                        .Append(color.R).Append(';').Append(color.G).Append(';').Append(color.B);
                }
                else if (EffectiveColorDepth == TerminalColorDepth.Ansi256)
                {
                    output.Append(background ? ";48;5;" : ";38;5;").Append(ToAnsi256(color.R, color.G, color.B));
                }
                else
                {
                    AppendPaletteColor(output, ToAnsi16(color.R, color.G, color.B), background);
                }

                break;
        }
    }

    private void AppendPaletteColor(StringBuilder output, int index, bool background)
    {
        if (EffectiveColorDepth == TerminalColorDepth.Ansi8) index %= 8;
        int code = index < 8
            ? (background ? 40 : 30) + index
            : (background ? 100 : 90) + index - 8;
        output.Append(';').Append(code);
    }

    internal static int ToAnsi256(byte r, byte g, byte b)
    {
        if (r == g && g == b)
        {
            // Grayscale ramp 232..255, with black and white taken from the color cube.
            if (r < 8)
            {
                return 16;
            }

            if (r > 248)
            {
                return 231;
            }

            return 232 + (int)Math.Round((r - 8) / 247.0 * 24);
        }

        return 16 + 36 * ToCubeLevel(r) + 6 * ToCubeLevel(g) + ToCubeLevel(b);

        // The 6 levels of the color cube are 0, 95, 135, 175, 215, 255.
        static int ToCubeLevel(byte value) => value < 48 ? 0 : value < 115 ? 1 : (value - 35) / 40;
    }

    internal static int ToAnsi16(byte r, byte g, byte b)
    {
        int best = 0;
        int bestDistance = int.MaxValue;
        ReadOnlySpan<(byte R, byte G, byte B)> palette = TerminalColor.VgaPalette;
        for (int i = 0; i < palette.Length; i++)
        {
            int dr = r - palette[i].R;
            int dg = g - palette[i].G;
            int db = b - palette[i].B;
            int distance = dr * dr + dg * dg + db * db;
            if (distance < bestDistance)
            {
                bestDistance = distance;
                best = i;
            }
        }

        return best;
    }
}
