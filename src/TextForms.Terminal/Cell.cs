namespace TextForms.Terminal;

[Flags]
public enum TextAttributes : byte
{
    None = 0,
    Bold = 1,
    Italic = 2,
    Underline = 4,
    Strikeout = 8,
    Inverse = 16,
}

/// <summary>Colors and attributes of one screen cell.</summary>
public readonly record struct CellStyle(
    TerminalColor Foreground,
    TerminalColor Background,
    TextAttributes Attributes = TextAttributes.None);

/// <summary>One character cell of the virtual screen.</summary>
public readonly record struct Cell(char Character, CellStyle Style)
{
    public static Cell Blank => new(' ', default);
}
