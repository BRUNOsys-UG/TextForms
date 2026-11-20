using System.Globalization;
using TextForms.Interop;
using TextForms.Presenters;
using TextForms.Terminal;

namespace TextForms;

// The virtual window manager: which forms are shown, their order, state and position,
// and how a window is drawn around a form.
public sealed partial class TerminalSession
{
    private const int MaxIconWidth = 24;

    private readonly List<Popup> _popups = [];
    private int _windowSequence;

    // --- Showing, hiding, closing ------------------------------------------------------------

    internal void SetFormVisible(Form form, bool visible)
    {
        if (visible)
        {
            ShowCore(form, modal: false);
        }
        else
        {
            HideCore(form);
        }
    }

    /// <summary>
    /// Closes a form that the session shows. Returns false for forms the session does not know,
    /// which then take the original WinForms path.
    /// </summary>
    internal bool CloseForm(Form form)
    {
        if (FindWindow(form) is not { } window)
        {
            return false;
        }

        window.CloseReason = CloseReason.UserClosing;
        if (window.Modal)
        {
            // As in WinForms: closing a modal form only sets the result. The modal loop then
            // raises the closing events and ends.
            if (form.DialogResult == DialogResult.None)
            {
                form.DialogResult = DialogResult.Cancel;
            }

            return true;
        }

        var closing = new FormClosingEventArgs(CloseReason.UserClosing, cancel: false);
        ControlAccess.OnClosing(form, closing);
        ControlAccess.OnFormClosing(form, closing);
        if (closing.Cancel)
        {
            window.CloseReason = CloseReason.None;
            return true;
        }

        var closed = new FormClosedEventArgs(CloseReason.UserClosing);
        ControlAccess.OnClosed(form, closed);
        ControlAccess.OnFormClosed(form, closed);
        form.Dispose();
        return true;
    }

    internal void Activate(Form form)
    {
        if (FindWindow(form) is { } window)
        {
            BringToFront(window);
            SynchronizeState();
        }
    }

    private TextWindow? FindWindow(Form form)
    {
        foreach (TextWindow window in _windows)
        {
            if (ReferenceEquals(window.Form, form))
            {
                return window;
            }
        }

        return null;
    }

    private TextWindow ShowCore(Form form, bool modal)
    {
        ObjectDisposedException.ThrowIf(form.IsDisposed, form);

        if (FindWindow(form) is { } existing)
        {
            BringToFront(existing);
            SynchronizeState();
            return existing;
        }

        CloseAllPopups();
        var window = new TextWindow(form, _windowSequence++)
        {
            Modal = modal,
            NormalClientSize = form.ClientSize,
        };
        _windows.Add(window);
        UpdateFormSnapshot();
        form.Disposed += OnFormDisposed;

        // From here on the form and its children report Visible = true, without any window.
        ControlAccess.SetVisibleState(form, true);

        bool firstShow = !s_loadedForms.TryGetValue(form, out _);
        if (firstShow)
        {
            s_loadedForms.Add(form, form);

            // Runs the regular creation logic for the whole control tree (OnCreateControl,
            // UserControl.Load, binding contexts). The handle creation itself is hooked away.
            form.CreateControl();
            ControlAccess.OnLoad(form, EventArgs.Empty);
        }

        if (IsShown(window))
        {
            ControlAccess.OnVisibleChanged(form, EventArgs.Empty);
        }

        ApplyWindowStates();
        SynchronizeState();

        if (firstShow && IsShown(window))
        {
            ControlAccess.OnShown(form, EventArgs.Empty);
            SynchronizeState();
        }

        return window;
    }

    private void HideCore(Form form)
    {
        if (FindWindow(form) is not { } window)
        {
            return;
        }

        RemoveWindow(window);
        ControlAccess.SetVisibleState(form, false);
        ControlAccess.OnVisibleChanged(form, EventArgs.Empty);
        SynchronizeState();
    }

    private bool IsShown(TextWindow window) => !window.Form.IsDisposed && _windows.Contains(window);

    private void RemoveWindow(TextWindow window)
    {
        window.Form.Disposed -= OnFormDisposed;
        _windows.Remove(window);
        CloseAllPopups();
        if (ReferenceEquals(_dragWindow, window))
        {
            _dragWindow = null;
        }

        UpdateFormSnapshot();
    }

    private void UpdateFormSnapshot() => _forms = _windows.Select(window => window.Form).ToArray();

    private void BringToFront(TextWindow window)
    {
        int index = _windows.IndexOf(window);
        if (index < 0 || index == _windows.Count - 1)
        {
            return;
        }

        // A modal dialog keeps everything below it inactive.
        for (int i = index + 1; i < _windows.Count; i++)
        {
            if (_windows[i].Modal)
            {
                return;
            }
        }

        CloseAllPopups();
        _windows.RemoveAt(index);
        _windows.Add(window);
    }

    private void ActivateNextWindow()
    {
        if (_windows.Count > 1 && !_windows[^1].Modal)
        {
            BringToFront(_windows[0]);
        }
    }

    private void OnFormDisposed(object? sender, EventArgs e)
    {
        if (sender is Form form && FindWindow(form) is { } window)
        {
            RemoveWindow(window);
            SynchronizeState();
        }
    }

    /// <summary>
    /// The modal counterpart of closing: decides after every event whether the dialog is done.
    /// Mirrors Form.CheckCloseDialog.
    /// </summary>
    private bool CheckCloseDialog(TextWindow window)
    {
        Form form = window.Form;
        if (!IsShown(window))
        {
            return true;
        }

        if (form.DialogResult == DialogResult.None)
        {
            return false;
        }

        var closing = new FormClosingEventArgs(window.CloseReason, cancel: false);
        ControlAccess.OnClosing(form, closing);
        ControlAccess.OnFormClosing(form, closing);
        if (closing.Cancel)
        {
            form.DialogResult = DialogResult.None;
            window.CloseReason = CloseReason.None;
            return false;
        }

        var closed = new FormClosedEventArgs(window.CloseReason);
        ControlAccess.OnClosed(form, closed);
        ControlAccess.OnFormClosed(form, closed);
        return true;
    }

    // --- Minimized, maximized, restored ------------------------------------------------------

    /// <summary>
    /// Brings every window in line with its form: the <see cref="Form.WindowState"/>, whoever
    /// changed it, the position on the screen, and the arrangement of controls that depend on
    /// their presenter for it. A maximized form is resized to fill the screen, so anchored and
    /// docked controls rearrange themselves.
    /// </summary>
    private void ApplyWindowStates()
    {
        EnsureScreenSize();
        bool orderChanged = false;
        foreach (TextWindow window in _windows.ToArray())
        {
            Form form = window.Form;
            if (form.IsDisposed || !_windows.Contains(window))
            {
                continue;
            }

            FormWindowState state = form.WindowState;
            if (state != window.State)
            {
                if (window.State == FormWindowState.Normal)
                {
                    window.RestoreBounds = form.Bounds;
                }

                window.State = state;
                if (state == FormWindowState.Normal)
                {
                    SetPixelBounds(form, window.RestoreBounds);
                }
                else if (state == FormWindowState.Minimized && !window.Modal && _windows.Count > 1 && _windows[^1] == window)
                {
                    // The next window takes over; the minimized one waits at the back.
                    CloseAllPopups();
                    _windows.Remove(window);
                    _windows.Insert(0, window);
                    orderChanged = true;
                }
            }

            window.Metrics = GetMetrics(window);
            if (state == FormWindowState.Normal)
            {
                window.NormalClientSize = form.ClientSize;
            }
            else if (state == FormWindowState.Maximized)
            {
                int frame = form.FormBorderStyle == FormBorderStyle.None ? 0 : 2;
                var client = new Size(
                    window.Metrics.ToPixelsX(Math.Max(1, _screen.Width - frame)),
                    window.Metrics.ToPixelsY(Math.Max(1, _screen.Height - frame)));
                if (form.ClientSize != client)
                {
                    Size chrome = form.Size - form.ClientSize;
                    SetPixelBounds(form, new Rectangle(form.Location, client + chrome));
                }
            }

            if (state != FormWindowState.Minimized)
            {
                LayoutWindow(window);
                PrepareControls(form, window.Metrics);
            }
        }

        if (orderChanged)
        {
            UpdateFormSnapshot();
            SynchronizeState();
        }
    }

    private void PrepareControls(Control parent, CellMetrics metrics)
    {
        Control.ControlCollection children = parent.Controls;
        for (int i = 0; i < children.Count; i++)
        {
            Control child = children[i];
            if (child.Visible)
            {
                _presenters.For(child).Prepare(child, metrics);
                PrepareControls(child, metrics);
            }
        }
    }

    private static void SetPixelBounds(Form form, Rectangle bounds)
    {
        Size chrome = form.Size - form.ClientSize;
        ControlAccess.UpdateBounds(
            form,
            bounds.X,
            bounds.Y,
            bounds.Width,
            bounds.Height,
            bounds.Width - chrome.Width,
            bounds.Height - chrome.Height);
    }

    private void ToggleMaximized(TextWindow window) =>
        window.Form.WindowState = window.Form.WindowState == FormWindowState.Maximized
            ? FormWindowState.Normal
            : FormWindowState.Maximized;

    private static bool CanMinimize(TextWindow window) =>
        window.Form is { ControlBox: true, MinimizeBox: true } && !window.Modal && !IsToolWindow(window.Form);

    private static bool CanMaximize(TextWindow window) =>
        window.Form is { ControlBox: true, MaximizeBox: true } && !IsToolWindow(window.Form);

    private static bool IsToolWindow(Form form) =>
        form.FormBorderStyle is FormBorderStyle.FixedToolWindow or FormBorderStyle.SizableToolWindow;

    // --- Layout ------------------------------------------------------------------------------

    private void EnsureScreenSize()
    {
        Size virtualSize = Viewport.GetVirtualSize(_terminal.Size, _options.MinimumScreenSize);
        if (_screen.Size != virtualSize)
        {
            _screen.Resize(virtualSize.Width, virtualSize.Height);
        }
    }

    /// <summary>
    /// The pixel-to-cell mapping for a form. In automatic density a form is laid out roomy if
    /// it then still fits on the screen together with its frame and shadow.
    /// </summary>
    private CellMetrics GetMetrics(TextWindow window)
    {
        Form form = window.Form;
        bool roomy = _options.Density switch
        {
            LayoutDensity.Roomy => true,
            LayoutDensity.Compact => false,
            _ => FitsRoomy(),
        };
        return CellMetrics.Create(form, _options.CellScale, roomy);

        bool FitsRoomy()
        {
            CellMetrics metrics = CellMetrics.Create(form, _options.CellScale, roomy: true);
            Size client = window.NormalClientSize.IsEmpty ? form.ClientSize : window.NormalClientSize;
            return metrics.ToColumns(client.Width) + 4 <= _screen.Width
                && metrics.ToRows(client.Height) + 3 <= _screen.Height;
        }
    }

    /// <summary>Determines where on the screen a window is and how large its client area is.</summary>
    private void LayoutWindow(TextWindow window)
    {
        Form form = window.Form;
        if (form is ControlDropDownForm dropDown && GetScreenBounds(dropDown.OwnerControl) is { } anchor)
        {
            Size size = dropDown.CellSize;
            int x = Math.Clamp(anchor.Left, 0, Math.Max(0, _screen.Width - size.Width));
            int y = anchor.Bottom + size.Height <= _screen.Height ? anchor.Bottom : anchor.Top - size.Height;
            y = Math.Clamp(y, 0, Math.Max(0, _screen.Height - size.Height));
            window.Bounds = window.ClientArea = new Rectangle(new Point(x, y), size);
            return;
        }
        CellMetrics metrics = window.Metrics;
        bool maximized = window.State == FormWindowState.Maximized;
        int frame = form.FormBorderStyle == FormBorderStyle.None ? 0 : 2;
        Size client = maximized
            ? new Size(Math.Max(1, _screen.Width - frame), Math.Max(1, _screen.Height - frame))
            : new Size(Math.Max(1, metrics.ToColumns(form.ClientSize.Width)), Math.Max(1, metrics.ToRows(form.ClientSize.Height)));
        var outer = new Size(client.Width + frame, client.Height + frame);

        Point location;
        if (maximized)
        {
            location = Point.Empty;
        }
        else if (window.Location is { } moved)
        {
            location = moved;
        }
        else if (form.StartPosition == FormStartPosition.Manual)
        {
            location = new Point(Math.Max(0, metrics.ToColumns(form.Left)), Math.Max(0, metrics.ToRows(form.Top)));
        }
        else
        {
            // Screen coordinates of a desktop have no meaning here, so windows are centered
            // unless the application or the user positions them.
            location = new Point(Math.Max(0, (_screen.Width - outer.Width) / 2), Math.Max(0, (_screen.Height - outer.Height) / 2));
        }

        window.Bounds = new Rectangle(location, outer);
        window.ClientArea = new Rectangle(location.X + frame / 2, location.Y + frame / 2, client.Width, client.Height);
    }

    /// <summary>The cells a control occupies on the virtual screen, or null if it is not shown.</summary>
    internal Rectangle? GetScreenBounds(Control control)
    {
        if (control.FindForm() is not { } form || FindWindow(form) is not { } window || window.State == FormWindowState.Minimized)
        {
            return null;
        }

        Rectangle bounds = _presenters.BoundsOf(control, window.Metrics);
        for (Control? parent = control.Parent; parent is not null && !ReferenceEquals(parent, form); parent = parent.Parent)
        {
            bounds.Offset(_presenters.BoundsOf(parent, window.Metrics).Location);
        }

        bounds.Offset(window.ClientArea.Location);
        return bounds;
    }

    internal Point ToScreenCells(Control control, Point point)
    {
        if (control.FindForm() is { } form && FindWindow(form) is { } window && GetScreenBounds(control) is { } bounds)
            return new Point(bounds.X + window.Metrics.ToColumns(point.X), bounds.Y + window.Metrics.ToRows(point.Y));
        return Point.Empty;
    }
    internal Point ToScreenCells(Point point)
    {
        if (ActiveForm is { } form && FindWindow(form) is { } window)
            return new Point(window.Metrics.ToColumns(point.X), window.Metrics.ToRows(point.Y));
        return point;
    }

    // --- Painting ----------------------------------------------------------------------------

    /// <summary>Paints all windows into the virtual screen and updates the terminal.</summary>
    public void Render()
    {
        VerifyAccess();
        ApplyWindowStates();

        Theme theme = _options.Theme;
        var canvas = new Canvas(_screen);
        canvas.Fill(theme.DesktopFill, theme.DesktopStyle);

        TextWindow? active = _windows.Count > 0 ? _windows[^1] : null;
        PaintIcons(canvas, active);

        Point? cursor = null;
        foreach (TextWindow window in _windows)
        {
            if (window.State != FormWindowState.Minimized)
            {
                Point? windowCursor = PaintWindow(canvas, window, ReferenceEquals(window, active));
                cursor = ReferenceEquals(window, active) ? windowCursor : null;
            }
        }

        foreach (Popup popup in _popups)
        {
            popup.List.Paint(canvas, theme);
            cursor = null;
        }

        Rectangle visible = Viewport.GetVisibleRegion(_screen.Size, _terminal.Size);
        _viewportOrigin = visible.Location;
        _renderer.Present(_screen, visible.Location, cursor);
    }

    /// <summary>Minimized windows line up as small title bars along the bottom of the screen.</summary>
    private void PaintIcons(Canvas canvas, TextWindow? active)
    {
        Theme theme = _options.Theme;
        int x = 1;
        int y = _screen.Height - 1;
        foreach (TextWindow window in _windows.Where(w => w.State == FormWindowState.Minimized).OrderBy(w => w.Sequence))
        {
            string caption = window.Form.Text;
            if (caption.Length > MaxIconWidth - 4)
            {
                caption = caption[..(MaxIconWidth - 4)];
            }

            string text = $" {theme.Glyphs.ControlBox} {caption} ";
            window.Bounds = new Rectangle(x, y, text.Length, 1);
            window.ClearAreas();
            canvas.DrawText(x, y, text, GetTitleStyle(ReferenceEquals(window, active)));
            x += text.Length + 1;
        }
    }

    private CellStyle GetTitleStyle(bool active)
    {
        Theme theme = _options.Theme;
        return active
            ? new CellStyle(theme.TitleBarText, theme.TitleBarBackground)
            : new CellStyle(theme.InactiveTitleBarText, theme.InactiveTitleBarBackground);
    }

    private Point? PaintWindow(Canvas screen, TextWindow window, bool active)
    {
        Form form = window.Form;
        Theme theme = _options.Theme;
        window.ClearAreas();

        Canvas canvas = screen.Slice(window.Bounds);
        CellStyle style = StyleMapper.GetStyle(form, theme) with { Attributes = TextAttributes.None };
        canvas.Fill(' ', style);
        if (form.FormBorderStyle != FormBorderStyle.None)
        {
            PaintFrame(canvas, window, active, style);
        }

        if (active && theme.Shadow && window.State != FormWindowState.Maximized)
        {
            // Two columns to the right, one row below: cells are about twice as high as wide.
            Rectangle bounds = window.Bounds;
            screen.Shade(new Rectangle(bounds.Right, bounds.Top + 1, 2, bounds.Height), theme.ShadowStyle);
            screen.Shade(new Rectangle(bounds.Left + 2, bounds.Bottom, bounds.Width - 2, 1), theme.ShadowStyle);
        }

        window.HitTargets.Clear();
        var context = new PaintContext(_presenters, theme, window.Metrics, active ? _focused : null, window.HitTargets, ImageCellAspectRatio);
        context.PaintChildren(form, screen.Slice(window.ClientArea));
        return context.Cursor;
    }

    /// <summary>
    /// The frame with the title row, arranged as on a form of Visual Basic for MS-DOS:
    /// control-menu box on the left, caption centered on a bar, window buttons on the right.
    /// </summary>
    private void PaintFrame(Canvas canvas, TextWindow window, bool active, CellStyle style)
    {
        Form form = window.Form;
        GlyphSet glyphs = _options.Theme.Glyphs;
        Point origin = window.Bounds.Location;
        int width = window.Bounds.Width;

        BoxStyle box = form.FormBorderStyle == FormBorderStyle.FixedDialog ? glyphs.DialogBorder : glyphs.WindowBorder;
        canvas.DrawBox(canvas.Bounds, box, style);

        int left = 1;
        int right = width - 1;
        if (form.ControlBox && right - left >= 3)
        {
            window.ControlBoxArea = DrawTitleButton(left, glyphs.ControlBox);
            left += 3;

            // The buttons on the right share their separators: │▁│□│×│
            if (glyphs.Close is { } close)
            {
                window.CloseArea = AddRightButton(close);
            }

            if (CanMaximize(window))
            {
                window.MaximizeArea = AddRightButton(window.State == FormWindowState.Maximized ? glyphs.Restore : glyphs.Maximize);
            }

            if (CanMinimize(window))
            {
                window.MinimizeArea = AddRightButton(glyphs.Minimize);
            }
        }

        if (right > left)
        {
            CellStyle titleStyle = GetTitleStyle(active);
            canvas.Fill(new Rectangle(left, 0, right - left, 1), ' ', titleStyle);

            string caption = form.Text;
            int available = right - left - 2;
            if (available > 0 && caption.Length > 0)
            {
                if (caption.Length > available)
                {
                    caption = caption[..available];
                }

                canvas.DrawText(left + (right - left - caption.Length) / 2, 0, caption, titleStyle);
            }

            window.TitleArea = new Rectangle(origin.X + left, origin.Y, right - left, 1);
        }

        Rectangle DrawTitleButton(int x, char glyph)
        {
            canvas.Set(x, 0, '│', style);
            canvas.Set(x + 1, 0, glyph, style);
            canvas.Set(x + 2, 0, '│', style);
            return new Rectangle(origin.X + x, origin.Y, 3, 1);
        }

        Rectangle AddRightButton(char glyph)
        {
            bool first = right == width - 1;
            int needed = first ? 3 : 2;
            if (right - left < needed + 2)
            {
                return Rectangle.Empty;
            }

            right -= needed;
            return DrawTitleButton(right, glyph);
        }
    }

    // --- Popups ------------------------------------------------------------------------------

    /// <summary>Shows a popup above everything else. It receives all keys until it is closed.</summary>
    internal void OpenPopup(Popup popup) => _popups.Add(popup);
    internal bool HasPopups => _popups.Count > 0;

    /// <summary>Closes a popup and the ones that were opened from it.</summary>
    internal void ClosePopup(Popup popup, ToolStripDropDownCloseReason reason = ToolStripDropDownCloseReason.AppFocusChange)
    {
        int index = _popups.IndexOf(popup);
        if (index < 0)
        {
            return;
        }

        Popup[] closing = _popups.Skip(index).Reverse().ToArray();
        if (closing.Any(p => !p.CanClose(reason))) return;
        _popups.RemoveRange(index, _popups.Count - index);
        foreach (Popup closed in closing)
        {
            closed.OnClosed();
        }
    }

    internal void CloseAllPopups(ToolStripDropDownCloseReason reason = ToolStripDropDownCloseReason.AppFocusChange)
    {
        if (_popups.Count > 0)
        {
            ClosePopup(_popups[0], reason);
        }
    }

    private void OpenControlMenu(TextWindow window)
    {
        if (!window.Form.ControlBox)
        {
            return;
        }

        CloseAllPopups();
        bool minimized = window.State == FormWindowState.Minimized;
        bool maximized = window.State == FormWindowState.Maximized;
        PopupItem[] items =
        [
            Item("Wiederherstellen", "Restore", "F5", WindowCommand.Restore, minimized || maximized),
            Item("Minimieren", "Minimize", "F9", WindowCommand.Minimize, CanMinimize(window) && !minimized),
            Item("Maximieren", "Maximize", "F10", WindowCommand.Maximize, CanMaximize(window) && !maximized),
            PopupItem.Separator,
            Item("Schließen", "Close", "F4", WindowCommand.Close, true),
            Item("Nächstes Fenster", "Next Window", "F6", WindowCommand.Next, _windows.Count > 1 && !window.Modal),
        ];

        // Below the control-menu box; above it for a minimized window at the bottom.
        var anchor = new Rectangle(window.Bounds.X, window.Bounds.Y, 3, 1);
        OpenPopup(new WindowMenuPopup(window, new PopupList(items, anchor)));

        static PopupItem Item(string german, string english, string key, WindowCommand command, bool enabled) =>
            new(Localize(german, english), Localize("Strg+", "Ctrl+") + key, enabled, Tag: command);
    }

    private void Execute(TextWindow window, WindowCommand command)
    {
        CloseAllPopups();
        if (!IsShown(window))
        {
            return;
        }

        switch (command)
        {
            case WindowCommand.Restore:
                window.Form.WindowState = FormWindowState.Normal;
                BringToFront(window);
                break;

            case WindowCommand.Minimize when CanMinimize(window):
                window.Form.WindowState = FormWindowState.Minimized;
                break;

            case WindowCommand.Maximize when CanMaximize(window):
                window.Form.WindowState = FormWindowState.Maximized;
                break;

            case WindowCommand.Close:
                CloseForm(window.Form);
                break;

            case WindowCommand.Next:
                ActivateNextWindow();
                break;
        }
    }

    private static string Localize(string german, string english) =>
        CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "de" ? german : english;

    // --- Nested types ------------------------------------------------------------------------

    private enum WindowCommand
    {
        Restore,
        Minimize,
        Maximize,
        Close,
        Next,
    }

    private sealed class TextWindow(Form form, int sequence)
    {
        public Form Form { get; } = form;

        /// <summary>Order of creation; keeps minimized windows in a stable order.</summary>
        public int Sequence { get; } = sequence;

        public bool Modal { get; init; }

        public CloseReason CloseReason { get; set; }

        /// <summary>The window state that has been applied; compared with the form's own state.</summary>
        public FormWindowState State { get; set; }

        /// <summary>Pixel bounds of the form before it was minimized or maximized.</summary>
        public Rectangle RestoreBounds { get; set; }

        /// <summary>Client size of the form in its normal state; decides the layout density.</summary>
        public Size NormalClientSize { get; set; }

        /// <summary>Where the user moved the window to, if they did.</summary>
        public Point? Location { get; set; }

        /// <summary>Position and size on the virtual screen.</summary>
        public Rectangle Bounds { get; set; }

        /// <summary>The part of <see cref="Bounds"/> inside the frame.</summary>
        public Rectangle ClientArea { get; set; }

        public CellMetrics Metrics { get; set; }

        // Parts of the title row, in screen coordinates, as of the last paint.
        public Rectangle ControlBoxArea { get; set; }

        public Rectangle MinimizeArea { get; set; }

        public Rectangle MaximizeArea { get; set; }

        public Rectangle CloseArea { get; set; }

        public Rectangle TitleArea { get; set; }

        /// <summary>The controls of the form as painted last, for locating mouse clicks.</summary>
        public List<HitTarget> HitTargets { get; } = [];

        public void ClearAreas() =>
            ControlBoxArea = MinimizeArea = MaximizeArea = CloseArea = TitleArea = Rectangle.Empty;
    }

    /// <summary>The menu behind the control-menu box of a window.</summary>
    private sealed class WindowMenuPopup(TextWindow window, PopupList list) : Popup(list)
    {
        public override void Accept(TerminalSession session, int index)
        {
            if (List.Items[index].Tag is WindowCommand command)
            {
                session.Execute(window, command);
            }
        }

        public override bool HandleKey(TerminalSession session, Keys keyData, char character)
        {
            if (keyData is (Keys.Alt | Keys.OemMinus) or (Keys.Alt | Keys.Subtract) or (Keys.Alt | Keys.Space))
            {
                session.ClosePopup(this);
                return true;
            }

            return false;
        }
    }
}
