using TextForms;
using TextForms.Terminal;

namespace RetroForms;

internal static class Program
{
    internal static readonly (string Id, string Title, Func<Form> Create)[] Samples =
    [
        ("calculator", "Taschenrechner", () => new CalculatorForm()),
        ("notepad", "Notepad", () => new NotepadForm()),
        ("cardfile", "Cardfile", () => new CardfileForm()),
        ("calendar", "Calendar", () => new CalendarForm()),
        ("clock", "Clock", () => new ClockForm()),
        ("filemanager", "File Manager", () => new FileManagerForm()),
        ("charmap", "Character Map", () => new CharmapForm()),
        ("minesweeper", "Minesweeper", () => new MinesweeperForm()),
        ("solitaire", "Solitaer", () => new SolitaireForm()),
        ("controls", "Standardcontrols", () => new ControlsForm()),
    ];

    [STAThread]
    private static void Main(string[] args)
    {
        string? id = args.FirstOrDefault(a => !a.StartsWith("--", StringComparison.Ordinal));
        if (args.Contains("--help") || (id is not null && !Samples.Any(s => s.Id.Equals(id, StringComparison.OrdinalIgnoreCase))))
        {
            Console.WriteLine("RetroForms [" + string.Join('|', Samples.Select(s => s.Id)) + "] [--tui|--gui]");
            Environment.ExitCode = id is not null && !args.Contains("--help") ? 1 : 0;
            return;
        }
        ApplicationConfiguration.Initialize();
        using Form form = id is null ? new ProgramManagerForm() : Samples.First(s => s.Id.Equals(id, StringComparison.OrdinalIgnoreCase)).Create();
        TextFormsApplication.Run(form, new TextFormsOptions { Theme = RetroTheme() });
    }

    internal static Theme RetroTheme() => new()
    {
        DesktopBackground = TerminalColor.Rgb(0, 96, 96),
        DesktopForeground = TerminalColor.Rgb(0, 128, 128),
        TitleBarBackground = TerminalColor.Rgb(0, 0, 128),
        TitleBarText = TerminalColor.Rgb(255, 255, 255),
        WindowBackground = TerminalColor.Rgb(255, 255, 255),
        WindowText = TerminalColor.Rgb(0, 0, 0),
        ControlBackground = TerminalColor.Rgb(192, 192, 192),
        MenuBackground = TerminalColor.Rgb(192, 192, 192),
        FocusBackground = TerminalColor.Rgb(255, 215, 0),
        FocusText = TerminalColor.Rgb(0, 0, 0),
        SelectionBackground = TerminalColor.Rgb(0, 0, 128),
        SelectionText = TerminalColor.Rgb(255, 255, 255),
        MnemonicText = TerminalColor.Rgb(0, 0, 128),
    };
}

internal sealed class ProgramManagerForm : SampleForm
{
    public ProgramManagerForm() : base("Program Manager", 600, 384)
    {
        AddLabel("TextForms / Windows 3.1 Accessories", 16, 12, 560);
        for (int i = 0; i < Program.Samples.Length; i++)
        {
            var sample = Program.Samples[i];
            AddButton(sample.Title, 16 + i % 2 * 280, 48 + i / 2 * 58, 264, () => OpenSample(sample.Create));
        }
        AddLabel("Tab: wechseln   Enter: starten   Alt+F4: schliessen", 16, 344, 560);
        var programs = new ToolStripMenuItem("&Programme");
        foreach (var sample in Program.Samples)
            programs.DropDownItems.Add(Command(sample.Title, () => OpenSample(sample.Create)));
        AddMenuBar(true, FileMenu(), programs);
    }

    private void OpenSample(Func<Form> create)
    {
        // Show returns immediately. A using block here would dispose the visible window
        // at the end of this handler. Modeless forms are disposed when they close.
        Form child = create();
        try { child.Show(this); }
        catch { child.Dispose(); throw; }
    }
}

internal class SampleForm : Form
{
    protected SampleForm(string title, int width = 720, int height = 440)
    {
        Text = title;
        // Coordinates are authored at 96 DPI. Enable scaling only after construction,
        // otherwise WinForms consumes the scale factor before child controls exist.
        AutoScaleMode = AutoScaleMode.None;
        ClientSize = new Size(width, height);
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = SystemColors.Control;
        ForeColor = SystemColors.ControlText;
    }

    protected Button AddButton(string text, int x, int y, int width, Action click)
    {
        Button button = SampleButtons.Create(text, new Point(x, y), width);
        button.Click += (_, _) => click();
        Controls.Add(button);
        return button;
    }

    protected static ToolStripMenuItem Command(string text, Action action, Keys shortcut = Keys.None)
    {
        var item = new ToolStripMenuItem(text) { ShortcutKeys = shortcut };
        item.Click += (_, _) => action();
        return item;
    }

    protected ToolStripMenuItem FileMenu(params ToolStripItem[] actions)
    {
        var file = new ToolStripMenuItem("&Datei");
        file.DropDownItems.AddRange(actions);
        if (actions.Length > 0) file.DropDownItems.Add(new ToolStripSeparator());
        file.DropDownItems.Add(Command("&Beenden", Close, Keys.Alt | Keys.F4));
        return file;
    }

    protected void AddMenuBar(bool reserveSpace, params ToolStripMenuItem[] menus)
    {
        SuspendLayout();
        if (reserveSpace)
        {
            // Resize before shifting so bottom-anchored controls receive the offset once.
            var positions = Controls.Cast<Control>().Select(c => (Control: c, Top: c.Top)).ToArray();
            ClientSize = new Size(ClientSize.Width, ClientSize.Height + 24);
            foreach (var position in positions) position.Control.Top = position.Top + 24;
        }
        var help = new ToolStripMenuItem("&Hilfe");
        help.DropDownItems.Add(Command("&Bedienung", () => MessageBox.Show(this,
            "F10 oder Alt+Buchstabe: Menue oeffnen\r\nPfeile: Menuepunkt waehlen\r\nEnter: ausfuehren | Esc: zurueck\r\nTab / Umschalt+Tab: Feld wechseln", Text)));
        var menu = new MenuStrip { AutoSize = false, Height = 24, BackColor = BackColor, ForeColor = ForeColor, Renderer = new ToolStripSystemRenderer(), TabStop = false };
        menu.Items.AddRange(menus);
        menu.Items.Add(help);
        Controls.Add(menu);
        MainMenuStrip = menu;
        menu.BringToFront();
        AutoScaleMode = AutoScaleMode.Dpi;
        AutoScaleDimensions = new SizeF(DeviceDpi, DeviceDpi);
        // These samples construct their controls incrementally. Apply the initial design
        // scale once to the completed tree; DPI mode handles subsequent monitor changes.
        if (DeviceDpi != 96) Scale(new SizeF(DeviceDpi / 96f, DeviceDpi / 96f));
        ResumeLayout();
    }

    protected Label AddLabel(string text, int x, int y, int width, int height = 24)
    {
        var label = new Label { Text = text, UseMnemonic = false, Location = new Point(x, y), Size = new Size(width, height) };
        Controls.Add(label);
        return label;
    }

    protected TextBox AddText(int x, int y, int width, int height = 28, bool multiline = false)
    {
        var box = new TextBox { BackColor = Color.White, ForeColor = Color.Black, Location = new Point(x, y), Size = new Size(width, height), Multiline = multiline, AcceptsReturn = multiline, ScrollBars = multiline ? ScrollBars.Vertical : ScrollBars.None };
        Controls.Add(box);
        return box;
    }

    protected void TryFile(Action action)
    {
        try { action(); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Text.Json.JsonException or ArgumentException or NotSupportedException)
        {
            MessageBox.Show(this, ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    protected bool ConfirmDiscard() => MessageBox.Show(this, "Ungespeicherte Aenderungen verwerfen?", Text,
        MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes;

    internal static string DataPath(string name) => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "TextForms", "RetroForms", name);

    internal static void WriteFile(string path, string content)
    {
        string fullPath = Path.GetFullPath(path);
        Directory.CreateDirectory(Path.GetDirectoryName(fullPath)!);
        // Write beside the destination first so a failed save preserves its old contents.
        string temporary = fullPath + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            File.WriteAllText(temporary, content);
            File.Move(temporary, fullPath, overwrite: true);
        }
        finally { if (File.Exists(temporary)) File.Delete(temporary); }
    }
}
