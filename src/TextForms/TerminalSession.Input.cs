using TextForms.Interop;
using TextForms.Presenters;
using TextForms.Terminal;

namespace TextForms;

// Turns terminal input into what Windows messages would have caused.
public sealed partial class TerminalSession
{
    private const int WM_KEYDOWN = 0x0100;
    private const int WM_SYSKEYDOWN = 0x0104;

    private TextWindow? _dragWindow;
    private Size _dragOffset;
    private Control? _mouseCapture;
    private Control? _secondaryMouseCapture;
    private Control? _lastClickControl;
    private Point _lastClickPosition;
    private long _lastClickTime;

    // --- Keyboard ----------------------------------------------------------------------------

    /// <summary>
    /// Delivers a key press the way Windows Forms does for a native window:
    /// command keys, then dialog keys (Tab, Enter, Escape, arrows), then KeyDown,
    /// then mnemonics, KeyPress and KeyUp. Terminals do not report key releases,
    /// so KeyUp follows immediately.
    /// </summary>
    private void DispatchKey(KeyInputEvent key)
    {
        if (_windows.Count == 0)
        {
            return;
        }

        TextWindow window = _windows[^1];
        Form form = window.Form;
        Keys keyData = ToKeys(key);

        // AltGr arrives as Ctrl+Alt. With a printable character it is ordinary text input
        // ('@', '\', '{' on a German keyboard), not a shortcut.
        if ((keyData & (Keys.Control | Keys.Alt)) == (Keys.Control | Keys.Alt) && key.KeyChar != '\0' && !char.IsControl(key.KeyChar))
        {
            keyData &= ~(Keys.Control | Keys.Alt);
        }

        Keys keyCode = keyData & Keys.KeyCode;
        bool alt = (keyData & Keys.Alt) != 0;

        if (_popups.Count > 0)
        {
            HandlePopupKey(keyData, key.KeyChar);
            return;
        }

        if (HandleWindowManagerKey(window, keyData))
        {
            return;
        }

        if (window.State == FormWindowState.Minimized)
        {
            // A minimized window only reacts to being restored.
            if (keyCode is Keys.Enter or Keys.Space)
            {
                form.WindowState = FormWindowState.Normal;
            }

            return;
        }

        Control target = GetFocusTarget(form);
        if (keyData is Keys.Apps or (Keys.Shift | Keys.F10) && target.ContextMenuStrip is { } contextMenu)
        {
            Rectangle anchor = GetScreenBounds(target) ?? new Rectangle(Point.Empty, Size.Empty);
            ContextMenuPresenter.Show(contextMenu, target, new Rectangle(anchor.Location, Size.Empty));
            return;
        }
        ControlPresenter presenter = _presenters.For(target);
        Keys previousModifiers = _modifierKeys;
        _modifierKeys = keyData & Keys.Modifiers;
        try
        {
            bool suppressKeyPress = false;
            if (keyCode != Keys.None)
            {
                var message = Message.Create(IntPtr.Zero, alt ? WM_SYSKEYDOWN : WM_KEYDOWN, (IntPtr)(int)keyCode, IntPtr.Zero);
                for (Control? container = target; container is not null; container = container.Parent)
                    if (_presenters.For(container).HandleCommandKey(container, keyData)) return;
                if (ControlAccess.ProcessCmdKey(target, ref message, keyData))
                {
                    return;
                }

                // Menu bars react to their shortcuts, F10 and Alt+letter wherever the focus is.
                if (HandleFormKey(form, keyData, key.KeyChar))
                {
                    return;
                }

                bool isInputKey = ControlAccess.IsInputKey(target, keyData) || (!alt && presenter.WantsKey(target, keyData));
                if (!isInputKey && ControlAccess.ProcessDialogKey(target, keyData))
                {
                    return;
                }

                // Containers get the key before the focused control: Ctrl+Tab in a tab control.
                for (Control? container = target; container is not null; container = container.Parent)
                {
                    if (_presenters.For(container).PreviewKey(container, keyData))
                    {
                        return;
                    }
                }

                var down = new KeyEventArgs(keyData);
                RaiseKeyEvent(form, target, down, ControlAccess.OnKeyDown);
                suppressKeyPress = down.SuppressKeyPress;
                if (!down.Handled && IsAlive(target, window))
                {
                    presenter.HandleKey(target, keyData);
                }
            }

            char character = key.KeyChar;
            if (character != '\0' && !suppressKeyPress && IsAlive(target, window))
            {
                bool isInputChar = !alt && (ControlAccess.IsInputChar(target, character) || presenter.WantsChar(target, character));
                bool handled = !isInputChar && ControlAccess.ProcessDialogChar(target, character);
                if (!handled && !alt && IsAlive(target, window))
                {
                    var press = new KeyPressEventArgs(character);
                    if (form.KeyPreview && !ReferenceEquals(form, target))
                    {
                        ControlAccess.OnKeyPress(form, press);
                    }

                    if (!press.Handled && IsAlive(target, window))
                    {
                        ControlAccess.OnKeyPress(target, press);
                    }

                    if (!press.Handled && IsAlive(target, window))
                    {
                        presenter.HandleChar(target, press.KeyChar);
                    }
                }
            }

            if (keyCode != Keys.None && IsAlive(target, window))
            {
                RaiseKeyEvent(form, target, new KeyEventArgs(keyData), ControlAccess.OnKeyUp);
            }
        }
        finally
        {
            _modifierKeys = previousModifiers;
        }
    }

    private static void RaiseKeyEvent(Form form, Control target, KeyEventArgs e, Action<Control, KeyEventArgs> raise)
    {
        if (form.KeyPreview && !ReferenceEquals(form, target))
        {
            raise(form, e);
        }

        if (!e.Handled && !target.IsDisposed)
        {
            raise(target, e);
        }
    }

    private bool IsAlive(Control target, TextWindow window) => !target.IsDisposed && IsShown(window);

    /// <summary>
    /// Keys that belong to the window manager and never reach the application. They follow the
    /// conventions of Windows and of Visual Basic for MS-DOS for document windows.
    /// </summary>
    private bool HandleWindowManagerKey(TextWindow window, Keys keyData)
    {
        switch (keyData)
        {
            // Alt+F4 often closes the terminal emulator itself, so Ctrl+F4 does the same here.
            case Keys.Control | Keys.F4:
            case Keys.Alt | Keys.F4:
                CloseForm(window.Form);
                return true;

            case Keys.Control | Keys.F6:
                ActivateNextWindow();
                return true;

            case Keys.Alt | Keys.OemMinus:
            case Keys.Alt | Keys.Subtract:
            case Keys.Alt | Keys.Space:
                OpenControlMenu(window);
                return true;

            case Keys.Control | Keys.F5:
                Execute(window, WindowCommand.Restore);
                return true;

            case Keys.Control | Keys.F9:
                Execute(window, WindowCommand.Minimize);
                return true;

            case Keys.Control | Keys.F10:
                Execute(window, window.State == FormWindowState.Maximized ? WindowCommand.Restore : WindowCommand.Maximize);
                return true;

            default:
                return false;
        }
    }

    private bool HandleFormKey(Control parent, Keys keyData, char character)
    {
        Control.ControlCollection children = parent.Controls;
        for (int i = 0; i < children.Count; i++)
        {
            Control child = children[i];
            if (child.Visible && child.Enabled
                && (_presenters.For(child).HandleFormKey(child, keyData, character) || HandleFormKey(child, keyData, character)))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>While a popup is open, it gets every key; nothing reaches the form.</summary>
    private void HandlePopupKey(Keys keyData, char character)
    {
        Popup popup = _popups[^1];
        switch (keyData)
        {
            case Keys.Up:
                popup.List.Move(-1);
                break;

            case Keys.Down:
                popup.List.Move(1);
                break;

            case Keys.Home:
                popup.List.MoveToEdge(last: false);
                break;

            case Keys.End:
                popup.List.MoveToEdge(last: true);
                break;

            case Keys.PageUp:
                popup.List.MovePage(-1);
                break;

            case Keys.PageDown:
                popup.List.MovePage(1);
                break;

            case Keys.Enter:
                if (popup.List.Selected >= 0)
                {
                    popup.Accept(this, popup.List.Selected);
                }

                break;

            case Keys.Escape:
                ClosePopup(popup, ToolStripDropDownCloseReason.Keyboard);
                break;

            default:
                popup.HandleKey(this, keyData, character);
                break;
        }
    }

    private static Keys ToKeys(KeyInputEvent key)
    {
        // ConsoleKey and Keys both use the Windows virtual-key codes.
        Keys keys = (Keys)(int)key.Key & Keys.KeyCode;
        if ((key.Modifiers & ConsoleModifiers.Shift) != 0)
        {
            keys |= Keys.Shift;
        }

        if ((key.Modifiers & ConsoleModifiers.Control) != 0)
        {
            keys |= Keys.Control;
        }

        if ((key.Modifiers & ConsoleModifiers.Alt) != 0)
        {
            keys |= Keys.Alt;
        }

        return keys;
    }

    // --- Mouse -------------------------------------------------------------------------------

    private void DispatchMouse(MouseInputEvent mouse)
    {
        // The terminal reports cells of the visible region; windows live on the virtual screen.
        var position = new Point(mouse.Position.X + _viewportOrigin.X, mouse.Position.Y + _viewportOrigin.Y);
        if (mouse.Action == MouseAction.Down && _windows.Count > 0
            && _windows[^1] is { Form: ControlDropDownForm dropDown } transient
            && !transient.Bounds.Contains(position))
        {
            dropDown.DialogResult = DialogResult.Cancel;
            _mouseCapture = _secondaryMouseCapture = _lastClickControl = null;
            return;
        }
        switch (mouse.Action)
        {
            case MouseAction.Down when mouse.Button == MouseButton.Right:
            case MouseAction.Up when mouse.Button == MouseButton.Right:
                HandleSecondaryMouse(position, mouse.Action);
                break;

            case MouseAction.Down when mouse.Button == MouseButton.Left:
                HandleMouseDown(position);
                break;

            case MouseAction.Move when mouse.Button == MouseButton.Left && _dragWindow is { } dragged:
                dragged.Location = new Point(
                    Math.Clamp(position.X - _dragOffset.Width, 2 - dragged.Bounds.Width, _screen.Width - 2),
                    Math.Clamp(position.Y - _dragOffset.Height, 0, _screen.Height - 1));
                break;

            case MouseAction.Move when mouse.Button == MouseButton.Left && _mouseCapture is { IsDisposed: false, Enabled: true } captured:
                if (GetScreenBounds(captured) is { } capturedBounds)
                    _presenters.For(captured).HandleMouseMove(captured, capturedBounds.Size,
                        new Point(position.X - capturedBounds.X, position.Y - capturedBounds.Y));
                break;

            case MouseAction.Up when mouse.Button == MouseButton.Left:
                HandleMouseUp(position);
                break;

            case MouseAction.Wheel when _popups.Count > 0:
                _popups[^1].List.Scroll(mouse.WheelDelta > 0 ? -3 : 3);
                break;

            case MouseAction.Wheel:
                if (_windows.Count > 0 && FindControlAt(_windows[^1], position) is { } wheelTarget && wheelTarget.Control.Enabled)
                {
                    _presenters.For(wheelTarget.Control).HandleWheel(wheelTarget.Control, mouse.WheelDelta);
                    if (wheelTarget.Control is ButtonBase or Label or PictureBox or Panel { AutoScroll: false })
                        for (Control? parent = wheelTarget.Control.Parent; parent != null; parent = parent.Parent)
                            if (parent is ScrollableControl { AutoScroll: true } viewport)
                            {
                                _presenters.For(viewport).HandleWheel(viewport, mouse.WheelDelta);
                                break;
                            }
                }

                break;
        }
    }

    private void HandleSecondaryMouse(Point position, MouseAction action)
    {
        if (_windows.Count == 0 || _popups.Count > 0) return;
        TextWindow window = _windows[^1];
        HitTarget? hit = FindControlAt(window, position);
        if (action == MouseAction.Down)
        {
            _secondaryMouseCapture = hit is { Control.Enabled: true } target ? target.Control : null;
            if (_secondaryMouseCapture is { } control)
            {
                FocusControl(control);
                if (_presenters.For(control).UseNativeMouseEvents && RaisesMouseButtonEvents(control))
                {
                    MouseEventArgs coordinates = CreateMouseArgs(window, hit!.Value, position);
                    ControlAccess.OnMouseDown(control, new MouseEventArgs(MouseButtons.Right, 1, coordinates.X, coordinates.Y, 0));
                }
            }
            return;
        }
        Control? captured = _secondaryMouseCapture;
        _secondaryMouseCapture = null;
        if (captured is null || captured.IsDisposed) return;
        bool clicked = hit is { } released && ReferenceEquals(released.Control, captured) && captured.Enabled;
        MouseEventArgs args = clicked ? CreateMouseArgs(window, hit!.Value, position) : new MouseEventArgs(MouseButtons.Right, 1, -1, -1, 0);
        args = new MouseEventArgs(MouseButtons.Right, 1, args.X, args.Y, 0);
        // Right-click has no Button.Click action. Applications receive MouseClick and can
        // use it for flags/context actions without activating the primary command.
        if (clicked && _presenters.For(captured).UseNativeMouseEvents) ControlAccess.OnMouseClick(captured, args);
        if (!captured.IsDisposed && _presenters.For(captured).UseNativeMouseEvents && RaisesMouseButtonEvents(captured)) ControlAccess.OnMouseUp(captured, args);
        if (clicked && !captured.IsDisposed && captured.ContextMenuStrip is { } contextMenu)
            ContextMenuPresenter.Show(contextMenu, captured, new Rectangle(position, Size.Empty));
    }

    private void HandleMouseDown(Point position)
    {
        if (_popups.Count > 0)
        {
            // A click on an item chooses it. A click anywhere else closes the popups and is
            // used up, except on a menu bar, where it may open the next menu right away.
            for (int i = _popups.Count - 1; i >= 0; i--)
            {
                Popup popup = _popups[i];
                if (popup.List.Bounds.Contains(position))
                {
                    if (popup.List.HandleScrollClick(position)) return;
                    int index = popup.List.IndexAt(position);
                    if (popup.List.Select(index))
                    {
                        popup.Accept(this, index);
                    }

                    return;
                }
            }

            CloseAllPopups();
            if (_windows.Count == 0 || FindControlAt(_windows[^1], position)?.Control is not ToolStrip)
            {
                return;
            }
        }

        if (FindWindowAt(position) is not { } window)
        {
            return;
        }

        TextWindow top = _windows[^1];
        if (!ReferenceEquals(window, top))
        {
            if (top.Modal)
            {
                return;
            }

            BringToFront(window);
            SynchronizeState();
            if (!IsShown(window))
            {
                return;
            }
        }

        Form form = window.Form;
        if (window.State == FormWindowState.Minimized)
        {
            form.WindowState = FormWindowState.Normal;
        }
        else if (window.CloseArea.Contains(position))
        {
            CloseForm(form);
        }
        else if (window.ControlBoxArea.Contains(position))
        {
            OpenControlMenu(window);
        }
        else if (window.MaximizeArea.Contains(position))
        {
            ToggleMaximized(window);
        }
        else if (window.MinimizeArea.Contains(position))
        {
            Execute(window, WindowCommand.Minimize);
        }
        else if (window.TitleArea.Contains(position))
        {
            if (window.State == FormWindowState.Normal)
            {
                _dragWindow = window;
                _dragOffset = new Size(position.X - window.Bounds.X, position.Y - window.Bounds.Y);
            }
        }
        else if (FindControlAt(window, position) is { } target && target.Control.Enabled)
        {
            Control control = target.Control;
            if (control.CanSelect)
            {
                // As with the keyboard, validation of the previous control can refuse the change.
                FocusControl(control);
                if (control.IsDisposed || !control.ContainsFocus)
                {
                    return;
                }
            }

            var cell = new Point(position.X - target.Bounds.X, position.Y - target.Bounds.Y);
            if (_presenters.For(control).HandleScrollBar(control, target.Bounds.Size, cell))
            {
                _mouseCapture = null;
                _lastClickControl = null;
                return;
            }
            _mouseCapture = control;
            _presenters.For(control).HandleMouseDown(control, target.Bounds.Size, cell);
            if (control.IsDisposed) { _mouseCapture = null; return; }
            if (_presenters.For(control).UseNativeMouseEvents && RaisesMouseButtonEvents(control))
            {
                ControlAccess.OnMouseDown(control, CreateMouseArgs(window, target, position));
            }
        }
    }

    private void HandleMouseUp(Point position)
    {
        if (_dragWindow is not null)
        {
            _dragWindow = null;
            return;
        }

        Control? control = _mouseCapture;
        _mouseCapture = null;
        if (control is null || control.IsDisposed || _windows.Count == 0)
        {
            return;
        }

        // Released over the control it was pressed on: that is a click.
        TextWindow window = _windows[^1];
        HitTarget target = FindControlAt(window, position) ?? default;
        bool clicked = ReferenceEquals(target.Control, control) && control.Enabled && control is not System.Windows.Forms.ScrollBar;
        MouseEventArgs e = clicked
            ? CreateMouseArgs(window, target, position)
            : new MouseEventArgs(MouseButtons.Left, 1, -1, -1, 0);

        if (clicked)
        {
            // The second click on the same spot within the double-click time is a double click.
            // Buttons are the exception, as in Windows: they just get clicked twice.
            long now = Environment.TickCount64;
            bool doubleClick = control is not (ButtonBase or ToolStrip)
                && ReferenceEquals(control, _lastClickControl)
                && position == _lastClickPosition
                && now - _lastClickTime <= SystemInformation.DoubleClickTime;
            _lastClickControl = doubleClick ? null : control;
            _lastClickPosition = position;
            _lastClickTime = now;

            if (doubleClick)
            {
                _presenters.For(control).HandleDoubleClick(control, target.Bounds.Size,
                    new Point(position.X - target.Bounds.X, position.Y - target.Bounds.Y), e);
                if (!control.IsDisposed && _presenters.For(control).UseNativeMouseEvents)
                {
                    ControlAccess.OnMouseDoubleClick(control, new MouseEventArgs(MouseButtons.Left, 2, e.X, e.Y, 0));
                }
            }
            else
            {
                var cell = new Point(position.X - target.Bounds.X, position.Y - target.Bounds.Y);
                _presenters.For(control).HandleClick(control, target.Bounds.Size, cell, e);
                if (!control.IsDisposed && _presenters.For(control).UseNativeMouseEvents)
                {
                    ControlAccess.OnMouseClick(control, e);
                }
            }
        }

        if (!control.IsDisposed && GetScreenBounds(control) is { } releaseBounds)
            _presenters.For(control).HandleMouseUp(control, releaseBounds.Size,
                new Point(position.X - releaseBounds.X, position.Y - releaseBounds.Y));
        if (!control.IsDisposed && _presenters.For(control).UseNativeMouseEvents && RaisesMouseButtonEvents(control))
        {
            ControlAccess.OnMouseUp(control, e);
        }
    }

    /// <summary>
    /// ButtonBase decides in OnMouseUp whether to raise Click by asking Windows which window is
    /// under the pointer. Without windows that answer is meaningless, so buttons get their
    /// Click from the presenter and no raw MouseDown/MouseUp.
    /// </summary>
    private static bool RaisesMouseButtonEvents(Control control) => control is not (ButtonBase or ToolStrip or DataGridView);

    private static MouseEventArgs CreateMouseArgs(TextWindow window, HitTarget target, Point position)
    {
        // The middle of the cell, in the control's pixel coordinates.
        int x = (int)((position.X - target.Bounds.X + 0.5f) * window.Metrics.CellWidth);
        int y = (int)((position.Y - target.Bounds.Y + 0.5f) * window.Metrics.CellHeight);
        return new MouseEventArgs(MouseButtons.Left, 1, x, y, 0);
    }

    /// <summary>The topmost window at a screen position; minimized ones lie below all others.</summary>
    private TextWindow? FindWindowAt(Point position)
    {
        for (int i = _windows.Count - 1; i >= 0; i--)
        {
            if (_windows[i].State != FormWindowState.Minimized && _windows[i].Bounds.Contains(position))
            {
                return _windows[i];
            }
        }

        return _windows.FirstOrDefault(w => w.State == FormWindowState.Minimized && w.Bounds.Contains(position));
    }

    private static HitTarget? FindControlAt(TextWindow window, Point position)
    {
        for (int i = window.HitTargets.Count - 1; i >= 0; i--)
        {
            if (window.HitTargets[i].Visible.Contains(position))
            {
                return window.HitTargets[i];
            }
        }

        return null;
    }
}
