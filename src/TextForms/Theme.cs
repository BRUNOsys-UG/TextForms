using TextForms.Terminal;

namespace TextForms;

/// <summary>
/// The characters that windows and controls are drawn with. The arrangement follows forms of
/// Visual Basic for MS-DOS in both sets; only the characters differ.
/// </summary>
public sealed class GlyphSet
{
    /// <summary>
    /// Unicode characters for a cleaner look: rounded corners, heavy lines for the default
    /// button, dedicated symbols for the title bar. Restricted to characters that the common
    /// terminal fonts (Consolas, Cascadia) contain.
    /// </summary>
    public static GlyphSet Modern => new();

    /// <summary>The original look, limited to the characters of code page 437.</summary>
    public static GlyphSet Classic => new()
    {
        WindowBorder = BoxStyle.Single,
        DialogBorder = BoxStyle.Double,
        ButtonBorder = BoxStyle.Single,
        DefaultButtonBorder = BoxStyle.Double,
        GroupBorder = BoxStyle.Single,
        ControlBox = '■',
        Minimize = '▼',
        Maximize = '▲',
        Restore = '↕',
        Close = null,
        CheckMark = 'X',
        RadioMark = '•',
        DropDownArrow = '↓',
        ScrollUp = '↑',
        ScrollDown = '↓',
        ScrollLeft = '←',
        ScrollRight = '→',
        ScrollThumb = '■',
    };

    public BoxStyle WindowBorder { get; set; } = BoxStyle.Rounded;

    /// <summary>Border of forms with <see cref="FormBorderStyle.FixedDialog"/>.</summary>
    public BoxStyle DialogBorder { get; set; } = BoxStyle.Rounded;

    public BoxStyle ButtonBorder { get; set; } = BoxStyle.Rounded;

    /// <summary>Border of the button that Enter activates.</summary>
    public BoxStyle DefaultButtonBorder { get; set; } = BoxStyle.Heavy;

    public BoxStyle GroupBorder { get; set; } = BoxStyle.Rounded;

    /// <summary>Text boxes and other input fields.</summary>
    public BoxStyle FieldBorder { get; set; } = BoxStyle.Single;

    /// <summary>The control-menu box at the left end of the title bar.</summary>
    public char ControlBox { get; set; } = '≡';

    public char Minimize { get; set; } = '▁';

    public char Maximize { get; set; } = '□';

    /// <summary>Shown instead of <see cref="Maximize"/> while a window is maximized.</summary>
    public char Restore { get; set; } = '▫';

    /// <summary>
    /// A close button at the right end of the title bar; null for none. VBDOS had none:
    /// windows were closed through the control menu.
    /// </summary>
    public char? Close { get; set; } = '×';

    public char CheckMark { get; set; } = '√';

    public char RadioMark { get; set; } = '●';

    /// <summary>The button of a combo box.</summary>
    public char DropDownArrow { get; set; } = '▼';

    /// <summary>Marks a menu item that opens another menu.</summary>
    public char SubmenuArrow { get; set; } = '►';

    public char ScrollUp { get; set; } = '▲';

    public char ScrollDown { get; set; } = '▼';

    public char ScrollLeft { get; set; } = '◀';

    public char ScrollRight { get; set; } = '▶';

    public char ScrollThumb { get; set; } = '█';

    public char ScrollTrack { get; set; } = '░';

    public char ProgressDone { get; set; } = '█';

    public char ProgressRemaining { get; set; } = '░';

    /// <summary>The brackets around a command button that is one row high.</summary>
    public char ButtonLeft { get; set; } = '[';

    public char ButtonRight { get; set; } = ']';

    /// <summary>The brackets around an input field that is one row high.</summary>
    public char FieldLeft { get; set; } = '[';

    public char FieldRight { get; set; } = ']';
}

/// <summary>
/// Terminal colors for everything that WinForms would paint with system colors.
/// Colors an application sets explicitly are passed through as RGB instead.
/// The defaults follow Visual Basic for MS-DOS: light gray windows with black text on a
/// dithered desktop, a black title bar, and controls with a light and a dark edge.
/// They are the colors of the VGA text mode as RGB values; for terminals without 24-bit
/// color, <see cref="TextFormsOptions.ColorDepth"/> maps them to the terminal's palette.
/// </summary>
public sealed class Theme
{
    // Exact colors instead of ANSI palette indices: the palette belongs to the terminal's
    // theme, and what it calls "white" differs from terminal to terminal.
    private static readonly TerminalColor Black = TerminalColor.Vga(0);
    private static readonly TerminalColor LightGray = TerminalColor.Vga(7);
    private static readonly TerminalColor DarkGray = TerminalColor.Vga(8);
    private static readonly TerminalColor White = TerminalColor.Vga(15);

    public GlyphSet Glyphs { get; set; } = GlyphSet.Modern;

    public char DesktopFill { get; set; } = '░';
    public TerminalColor DesktopForeground { get; set; } = LightGray;
    public TerminalColor DesktopBackground { get; set; } = Black;

    /// <summary><see cref="SystemColors.Control"/>: forms, buttons, labels.</summary>
    public TerminalColor ControlBackground { get; set; } = LightGray;
    public TerminalColor ControlText { get; set; } = Black;

    /// <summary><see cref="SystemColors.Window"/>: text boxes and lists.</summary>
    public TerminalColor WindowBackground { get; set; } = LightGray;
    public TerminalColor WindowText { get; set; } = Black;

    /// <summary>The caption of the control that has the input focus.</summary>
    public TerminalColor FocusBackground { get; set; } = Black;
    public TerminalColor FocusText { get; set; } = White;

    /// <summary><see cref="SystemColors.Highlight"/>: selected text and items.</summary>
    public TerminalColor SelectionBackground { get; set; } = Black;
    public TerminalColor SelectionText { get; set; } = White;

    public TerminalColor DisabledText { get; set; } = DarkGray;

    /// <summary>The access key in captions such as "&amp;Save"; dark red by default, like menu access keys.</summary>
    public TerminalColor MnemonicText { get; set; } = TerminalColor.Vga(1);

    /// <summary>
    /// Whether controls get a light and a dark edge. Buttons look raised, input fields sunken.
    /// </summary>
    public bool ThreeD { get; set; } = true;
    public TerminalColor BorderLight { get; set; } = White;
    public TerminalColor BorderDark { get; set; } = Black;

    public TerminalColor TitleBarBackground { get; set; } = Black;
    public TerminalColor TitleBarText { get; set; } = White;
    public TerminalColor InactiveTitleBarBackground { get; set; } = DarkGray;
    public TerminalColor InactiveTitleBarText { get; set; } = LightGray;

    /// <summary>Menu bar and status bar.</summary>
    public TerminalColor MenuBackground { get; set; } = White;
    public TerminalColor MenuText { get; set; } = Black;
    /// <summary>Access keys in the menu bar and in dropdown/context menus.</summary>
    public TerminalColor MenuMnemonicText { get; set; } = TerminalColor.Vga(1);

    /// <summary>The selected item of a list that does not have the focus.</summary>
    public TerminalColor InactiveSelectionBackground { get; set; } = DarkGray;
    public TerminalColor InactiveSelectionText { get; set; } = White;

    /// <summary>Whether the active window casts a shadow.</summary>
    public bool Shadow { get; set; } = true;
    public TerminalColor ShadowForeground { get; set; } = DarkGray;
    public TerminalColor ShadowBackground { get; set; } = Black;

    internal CellStyle DesktopStyle => new(DesktopForeground, DesktopBackground);

    internal CellStyle ShadowStyle => new(ShadowForeground, ShadowBackground);

    /// <summary>The theme color for a system color, or null if the theme has no opinion.</summary>
    internal TerminalColor? MapSystemColor(KnownColor color) => color switch
    {
        KnownColor.Control or KnownColor.ButtonFace or KnownColor.Menu or KnownColor.MenuBar
            or KnownColor.ControlLight or KnownColor.ControlLightLight
            or KnownColor.ActiveBorder or KnownColor.InactiveBorder => ControlBackground,
        KnownColor.ControlText or KnownColor.MenuText or KnownColor.WindowFrame
            or KnownColor.ControlDarkDark => ControlText,
        KnownColor.Window => WindowBackground,
        KnownColor.WindowText => WindowText,
        KnownColor.Highlight or KnownColor.MenuHighlight or KnownColor.HotTrack => SelectionBackground,
        KnownColor.HighlightText => SelectionText,
        KnownColor.GrayText or KnownColor.ControlDark or KnownColor.InactiveCaptionText => DisabledText,
        _ => null,
    };
}
