using TextForms.Terminal;

namespace TextForms;

/// <summary>How a WinForms application is presented.</summary>
public enum TextFormsMode
{
    /// <summary>
    /// Decide at startup: command line (<c>--tui</c> / <c>--gui</c>), then the environment variable
    /// <c>TEXTFORMS_MODE</c>, then the environment (SSH session or no interactive desktop means terminal).
    /// </summary>
    Auto,

    /// <summary>The original Windows Forms GUI. TextForms stays completely out of the way.</summary>
    Native,

    /// <summary>Text user interface in the terminal, without native windows.</summary>
    Terminal,
}

/// <summary>How many rows a control gets.</summary>
public enum LayoutDensity
{
    /// <summary>Roomy for every form that fits on the screen that way, compact for the others.</summary>
    Auto,

    /// <summary>One row per line of text. Buttons appear as <c>&lt; OK &gt;</c>, text boxes as <c>[    ]</c>.</summary>
    Compact,

    /// <summary>
    /// Two rows per line of text. Buttons and text boxes are three rows high and have a border,
    /// as in Visual Basic for MS-DOS. Needs about twice the screen height.
    /// </summary>
    Roomy,
}

public sealed class TextFormsOptions
{
    /// <summary>Render enlarged Label/Button fonts with hand-authored block glyphs in 2, 3 or 4 rows.</summary>
    public bool UseBlockFonts { get; set; } = true;
    /// <summary>Host presenters. A session snapshots registrations and creates its own presenter instances.</summary>
    public Presenters.PresenterCollection Presenters { get; } = new();
    /// <summary>Show a named placeholder for empty PictureBoxes. Loaded images are rendered as half blocks.</summary>
    public bool ShowImagePlaceholders { get; set; } = true;

    /// <summary>
    /// Physical cell width divided by height for bitmap rendering. Null uses the terminal's
    /// reported CellPixelSize, or 0.5 (1:2) if unknown. Independent of layout density and CellScale.
    /// </summary>
    public float? ImageCellAspectRatio { get; set; }
    public TextFormsMode Mode { get; set; } = TextFormsMode.Auto;

    /// <summary>The terminal to use in terminal mode. Defaults to the process console.</summary>
    public ITerminal? Terminal { get; set; }

    /// <summary>
    /// Minimum size of the virtual screen in cells. A smaller terminal shows a centered cut-out
    /// instead of shrinking the screen.
    /// </summary>
    public Size MinimumScreenSize { get; set; } = new(100, 30);

    /// <summary>
    /// Size of one cell relative to the average character box of the form's design font
    /// (<see cref="ContainerControl.AutoScaleDimensions"/>). Values below 1 give controls more cells.
    /// </summary>
    public SizeF CellScale { get; set; } = new(1f, 1f);

    public LayoutDensity Density { get; set; } = LayoutDensity.Auto;

    public Theme Theme { get; set; } = new();

    public TerminalColorDepth ColorDepth { get; set; } = TerminalColorDepth.Auto;

    /// <summary>
    /// How long the session waits for input before it looks for other work
    /// (timers, calls marshaled from other threads, terminal resize).
    /// </summary>
    public TimeSpan IdleInterval { get; set; } = TimeSpan.FromMilliseconds(50);
}
