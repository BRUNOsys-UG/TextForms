namespace TextForms.Terminal;

public enum TerminalColorKind : byte
{
    /// <summary>The terminal's own default foreground/background.</summary>
    Default = 0,

    /// <summary>One of the 16 ANSI palette colors.</summary>
    Ansi16 = 1,

    /// <summary>A 24-bit color. Downgraded by the renderer if the terminal supports less.</summary>
    Rgb = 2,
}

/// <summary>A terminal color: terminal default, ANSI palette index (0-15) or 24-bit RGB.</summary>
public readonly struct TerminalColor : IEquatable<TerminalColor>
{
    // kind << 24 | r << 16 | g << 8 | b   (Ansi16 keeps its index in the low byte)
    private readonly uint _packed;

    private static readonly (byte R, byte G, byte B)[] s_vgaPalette =
    [
        (0, 0, 0), (170, 0, 0), (0, 170, 0), (170, 85, 0),
        (0, 0, 170), (170, 0, 170), (0, 170, 170), (170, 170, 170),
        (85, 85, 85), (255, 85, 85), (85, 255, 85), (255, 255, 85),
        (85, 85, 255), (255, 85, 255), (85, 255, 255), (255, 255, 255),
    ];

    private TerminalColor(uint packed) => _packed = packed;

    internal static ReadOnlySpan<(byte R, byte G, byte B)> VgaPalette => s_vgaPalette;

    public static TerminalColor Default => default;

    public static TerminalColor Black => Ansi(0);
    public static TerminalColor Red => Ansi(1);
    public static TerminalColor Green => Ansi(2);
    public static TerminalColor Yellow => Ansi(3);
    public static TerminalColor Blue => Ansi(4);
    public static TerminalColor Magenta => Ansi(5);
    public static TerminalColor Cyan => Ansi(6);
    public static TerminalColor White => Ansi(7);
    public static TerminalColor BrightBlack => Ansi(8);
    public static TerminalColor BrightRed => Ansi(9);
    public static TerminalColor BrightGreen => Ansi(10);
    public static TerminalColor BrightYellow => Ansi(11);
    public static TerminalColor BrightBlue => Ansi(12);
    public static TerminalColor BrightMagenta => Ansi(13);
    public static TerminalColor BrightCyan => Ansi(14);
    public static TerminalColor BrightWhite => Ansi(15);

    public static TerminalColor Ansi(int index)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(index);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(index, 15);
        return new TerminalColor((1u << 24) | (uint)index);
    }

    /// <summary>
    /// One of the 16 colors of the VGA text mode as an exact RGB value.
    /// <para>
    /// Unlike <see cref="Ansi"/>, the result does not depend on the terminal: every terminal
    /// theme defines its own ANSI palette, and in a light theme "white" may well be a dark gray.
    /// </para>
    /// </summary>
    public static TerminalColor Vga(int index)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(index);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(index, 15);
        (byte r, byte g, byte b) = s_vgaPalette[index];
        return Rgb(r, g, b);
    }

    public static TerminalColor Rgb(byte r, byte g, byte b) =>
        new((2u << 24) | ((uint)r << 16) | ((uint)g << 8) | b);

    public TerminalColorKind Kind => (TerminalColorKind)(_packed >> 24);

    /// <summary>Palette index; only meaningful for <see cref="TerminalColorKind.Ansi16"/>.</summary>
    public int AnsiIndex => (int)(_packed & 0xFF);

    public byte R => (byte)(_packed >> 16);
    public byte G => (byte)(_packed >> 8);
    public byte B => (byte)_packed;

    public bool Equals(TerminalColor other) => _packed == other._packed;
    public override bool Equals(object? obj) => obj is TerminalColor other && Equals(other);
    public override int GetHashCode() => (int)_packed;
    public static bool operator ==(TerminalColor left, TerminalColor right) => left.Equals(right);
    public static bool operator !=(TerminalColor left, TerminalColor right) => !left.Equals(right);

    public override string ToString() => Kind switch
    {
        TerminalColorKind.Ansi16 => $"Ansi({AnsiIndex})",
        TerminalColorKind.Rgb => $"Rgb({R},{G},{B})",
        _ => "Default",
    };
}
