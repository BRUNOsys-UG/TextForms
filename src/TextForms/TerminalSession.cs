using System.Collections.Concurrent;
using System.Runtime.CompilerServices;
using TextForms.Interop;
using TextForms.Presenters;
using TextForms.Terminal;

namespace TextForms;

/// <summary>
/// One user at one terminal: the virtual screen, the windows shown on it, the input focus and
/// the message loop. A session belongs to the thread that created it; that thread is the UI
/// thread of all forms shown in the session.
/// <para>
/// The forms are ordinary Windows Forms objects. They never get a window handle; the session
/// renders them into the terminal and turns terminal input into the same method calls and
/// events that Windows messages would have caused.
/// </para>
/// </summary>
public sealed partial class TerminalSession : IDisposable
{
    private static readonly List<TerminalSession> s_sessions = [];
    private static readonly ConditionalWeakTable<Form, object> s_loadedForms = new();
    private static int s_sessionCount;

    [ThreadStatic]
    private static TerminalSession? t_current;

    private readonly ITerminal _terminal;
    private readonly TextFormsOptions _options;
    private readonly AnsiRenderer _renderer;
    private readonly PresenterRegistry _presenters;
    private readonly List<TextWindow> _windows = [];
    private readonly ConcurrentQueue<PostedWork> _posted = new();
    private readonly object _postGate = new();
    private readonly SynchronizationContext? _previousContext;
    private readonly int _uiThreadId;
    private readonly ScreenBuffer _screen = new(0, 0);

    private volatile Form[] _forms = [];
    private Form? _activeForm;
    private Control? _focused;
    private Keys _modifierKeys;
    private Point _viewportOrigin;
    private bool _synchronizing;
    private bool _exitRequested;
    private bool _disposed;

    /// <summary>
    /// Starts a session on the calling thread and switches the terminal to full-screen mode.
    /// </summary>
    public TerminalSession(ITerminal terminal, TextFormsOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(terminal);
        if (t_current is not null)
        {
            throw new InvalidOperationException("This thread already runs a TextForms session.");
        }

        _terminal = terminal;
        _options = options ?? new TextFormsOptions();
        _presenters = new PresenterRegistry(_options.ShowImagePlaceholders, () => ImageCellAspectRatio, _options.Presenters);
        _renderer = new AnsiRenderer(terminal) { ColorDepth = _options.ColorDepth };
        _uiThreadId = Environment.CurrentManagedThreadId;

        RuntimeHooks.EnsureInstalled();

        _previousContext = SynchronizationContext.Current;
        SynchronizationContext.SetSynchronizationContext(new TextFormsSynchronizationContext(this));
        lock (s_sessions)
        {
            s_sessions.Add(this);
            s_sessionCount = s_sessions.Count;
        }

        t_current = this;
        try
        {
            _terminal.Enter();
            EnsureScreenSize();
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    /// <summary>The virtual screen as it was last rendered.</summary>
    public ScreenBuffer Screen => _screen;

    /// <summary>Features advertised by this session's terminal client.</summary>
    public TerminalCapabilities Capabilities => _terminal.Capabilities;

    /// <summary>Requests a bell at the client; audibility depends on the client's settings.</summary>
    public bool RequestBell() => _terminal.RequestBell();

    /// <summary>The form that receives keyboard input.</summary>
    public Form? ActiveForm => _windows.Count > 0 ? _windows[^1].Form : null;

    /// <summary>The control that has the input focus.</summary>
    public Control? FocusedControl => _focused;

    internal static TerminalSession? Current => t_current;

    internal TextFormsOptions Options => _options;

    internal float ImageCellAspectRatio
    {
        get
        {
            float ratio = _options.ImageCellAspectRatio ??
                (_terminal.CellPixelSize is { Width: > 0, Height: > 0 } pixels ? (float)pixels.Width / pixels.Height : 0.5f);
            return float.IsFinite(ratio) && ratio > 0 ? ratio : 0.5f;
        }
    }

    internal bool IsUiThread => Environment.CurrentManagedThreadId == _uiThreadId;

    /// <summary>Modifier keys of the key press that is being processed.</summary>
    internal Keys ModifierKeys => _modifierKeys;

    /// <summary>
    /// Shows <paramref name="mainForm"/> and processes input until it is closed.
    /// The terminal counterpart of <see cref="Application.Run(Form)"/>.
    /// </summary>
    public void Run(Form mainForm)
    {
        ArgumentNullException.ThrowIfNull(mainForm);
        VerifyAccess();
        Show(mainForm);
        RunLoop(() => !mainForm.IsDisposed);
    }

    /// <summary>Runs an application's own context, including its ThreadExit and main-form callbacks.</summary>
    internal void RunContext(ApplicationContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        VerifyAccess();
        bool exited = false;
        Form? main = null;
        void OnExit(object? sender, EventArgs e) => exited = true;
        void OnClosed(object? sender, FormClosedEventArgs e)
        {
            if (ReferenceEquals(sender, context.MainForm))
                ControlAccess.OnContextMainFormClosed(context, sender, e);
        }
        void TrackMainForm()
        {
            if (ReferenceEquals(main, context.MainForm)) return;
            if (main is not null) main.FormClosed -= OnClosed;
            main = context.MainForm;
            if (main is not null)
            {
                main.FormClosed += OnClosed;
                Show(main);
            }
        }
        context.ThreadExit += OnExit;
        try
        {
            RunLoop(() =>
            {
                TrackMainForm();
                return !exited;
            });
        }
        finally
        {
            context.ThreadExit -= OnExit;
            if (main is not null) main.FormClosed -= OnClosed;
        }
    }

    internal void RequestExit() => _exitRequested = true;

    /// <summary>Shows a form without blocking. Same as calling <see cref="Control.Show"/> on it.</summary>
    public void Show(Form form)
    {
        ArgumentNullException.ThrowIfNull(form);
        VerifyAccess();
        ShowCore(form, modal: false);
    }

    /// <summary>
    /// Shows a form as a modal dialog and returns when it is closed.
    /// Same as calling <see cref="Form.ShowDialog()"/> on it.
    /// </summary>
    public DialogResult ShowDialog(Form form)
    {
        ArgumentNullException.ThrowIfNull(form);
        VerifyAccess();
        if (FindWindow(form) is not null)
        {
            throw new InvalidOperationException("A form that is already visible cannot be displayed as a modal dialog box.");
        }

        form.DialogResult = DialogResult.None;
        ControlAccess.SetModalState(form, true);
        try
        {
            TextWindow window = ShowCore(form, modal: true);
            RunLoop(() => !CheckCloseDialog(window));
        }
        finally
        {
            if (!form.IsDisposed)
            {
                ControlAccess.SetModalState(form, false);
                HideCore(form);
            }
        }

        return form.DialogResult;
    }

    /// <summary>Handles one input event as if the user had just produced it.</summary>
    public void ProcessInput(InputEvent input)
    {
        ArgumentNullException.ThrowIfNull(input);
        VerifyAccess();
        switch (input)
        {
            case KeyInputEvent key:
                DispatchKey(key);
                break;

            case MouseInputEvent mouse:
                DispatchMouse(mouse);
                break;
        }

        ApplyWindowStates();
        SynchronizeState();
    }

    /// <summary>
    /// Handles everything that is waiting right now (terminal input, timers, calls marshaled
    /// from other threads) and returns without waiting for more.
    /// </summary>
    public void ProcessPendingInput()
    {
        VerifyAccess();
        RunPendingWork();
        while (!_exitRequested && _terminal.TryReadInput(TimeSpan.Zero, out InputEvent? input))
        {
            ProcessInput(input);
            RunPendingWork();
        }
    }

    public void Dispose()
    {
        lock (_postGate)
        {
            if (_disposed)
                return;
            _disposed = true;
        }

        try
        {
            try { _presenters.Dispose(); }
            finally { _terminal.Leave(); }
        }
        finally
        {
            // Forms that outlive the session must not keep the forced "visible" state:
            // without the session nothing prevents WinForms from creating real windows for them.
            foreach (TextWindow window in _windows.ToArray())
            {
                window.Form.Disposed -= OnFormDisposed;
                if (!window.Form.IsDisposed)
                {
                    ControlAccess.SetVisibleState(window.Form, false);
                }
            }

            _windows.Clear();
            _forms = [];
            _activeForm = null;
            _focused = null;
            _popups.Clear();

            lock (s_sessions)
            {
                s_sessions.Remove(this);
                s_sessionCount = s_sessions.Count;
            }

            if (IsUiThread)
            {
                t_current = null;
                SynchronizationContext.SetSynchronizationContext(_previousContext);
            }

            while (_posted.TryDequeue(out PostedWork? work))
            {
                work.Cancel();
            }
        }
    }

    // --- Called by the runtime hooks ---------------------------------------------------------

    /// <summary>
    /// The session responsible for a control: the session of the calling thread, otherwise the
    /// one that shows the control's form. Callable from any thread.
    /// </summary>
    internal static TerminalSession? FindFor(Control? control)
    {
        if (Volatile.Read(ref s_sessionCount) == 0)
        {
            return null;
        }

        if (t_current is { } current)
        {
            return current;
        }

        lock (s_sessions)
        {
            if (s_sessions.Count == 1)
            {
                return s_sessions[0];
            }

            if (control is null)
            {
                return null;
            }

            Control root = control;
            while (root.Parent is { } parent)
            {
                root = parent;
            }

            foreach (TerminalSession session in s_sessions)
            {
                if (Array.IndexOf(session._forms, root) >= 0)
                {
                    return session;
                }
            }
        }

        return null;
    }

    internal static bool RequestExitAll()
    {
        lock (s_sessions)
        {
            foreach (TerminalSession session in s_sessions)
            {
                session._exitRequested = true;
            }

            return s_sessions.Count > 0;
        }
    }

    internal bool FocusControl(Control control)
    {
        if (control is Form { TopLevel: true } form)
        {
            Activate(form);
            return ReferenceEquals(ActiveForm, form);
        }

        if (!control.CanSelect)
        {
            return false;
        }

        // Select() makes the control the ActiveControl of its containers, which raises
        // Leave/Validating/Validated/Enter with the original WinForms logic.
        Control active = control;
        for (Control? parent = control.Parent; parent != null; parent = parent.Parent)
            if (parent is ContainerControl container)
            {
                if (!ReferenceEquals(container.ActiveControl, active)) container.ActiveControl = active;
                active = container;
            }
        control.Select();
        SynchronizeState();
        return ReferenceEquals(_focused, control);
    }

    /// <summary>Queues work for the UI thread. Callable from any thread.</summary>
    internal Task<object?> Post(Func<object?> work, bool rethrowOnUiThread)
    {
        var posted = new PostedWork(work, rethrowOnUiThread);
        lock (_postGate)
        {
            if (_disposed)
            {
                posted.Cancel();
                return posted.Completion.Task;
            }
            _posted.Enqueue(posted);
        }

        return posted.Completion.Task;
    }

    // --- Activation and focus ----------------------------------------------------------------

    /// <summary>
    /// Compares the window stack and the forms' ActiveControl with what was last announced and
    /// raises Activated/Deactivate and GotFocus/LostFocus for the differences. Everything that
    /// changes windows or focus just changes the data and then calls this method.
    /// </summary>
    private void SynchronizeState()
    {
        if (_synchronizing)
        {
            return;
        }

        _synchronizing = true;
        try
        {
            // Event handlers may change windows and focus again; repeat until stable.
            for (int pass = 0; pass < 16; pass++)
            {
                Form? active = ActiveForm;
                if (!ReferenceEquals(active, _activeForm))
                {
                    Form? previous = _activeForm;
                    _activeForm = active;
                    if (previous is { IsDisposed: false })
                    {
                        ControlAccess.OnDeactivate(previous, EventArgs.Empty);
                    }

                    if (active is { IsDisposed: false } && ReferenceEquals(active, ActiveForm))
                    {
                        ControlAccess.OnActivated(active, EventArgs.Empty);
                        if (!active.IsDisposed && active.ActiveControl is null)
                        {
                            active.SelectNextControl(null, forward: true, tabStopOnly: true, nested: true, wrap: false);
                        }
                    }

                    continue;
                }

                Control? focus = active is { IsDisposed: false } ? GetFocusTarget(active) : null;
                if (!ReferenceEquals(focus, _focused))
                {
                    Control? previous = _focused;
                    _focused = focus;
                    if (previous is { IsDisposed: false })
                    {
                        ControlAccess.OnLostFocus(previous, EventArgs.Empty);
                    }

                    if (focus is { IsDisposed: false } && ReferenceEquals(focus, _focused))
                    {
                        for (Control? parent = focus.Parent; parent != null; parent = parent.Parent)
                            if (parent is ScrollableControl { AutoScroll: true } viewport)
                                ContainerPresenter.Reveal(viewport, focus);
                        ControlAccess.OnGotFocus(focus, EventArgs.Empty);
                    }

                    continue;
                }

                break;
            }
        }
        finally
        {
            _synchronizing = false;
        }
    }

    /// <summary>The innermost active control of a form, or the form itself if it has none.</summary>
    private static Control GetFocusTarget(Form form)
    {
        Control target = form;
        while (target is ContainerControl { ActiveControl: { } inner } && target is not NumericUpDown)
        {
            target = inner;
        }

        return target;
    }

    // --- Message loop ------------------------------------------------------------------------

    private void RunLoop(Func<bool> keepRunning)
    {
        while (!_exitRequested && keepRunning())
        {
            Render();
            if (_terminal.TryReadInput(_options.IdleInterval, out InputEvent? input))
            {
                ProcessInput(input);
            }

            RunPendingWork();
        }
    }

    private void RunPendingWork()
    {
        // WinForms timers and a few other components use hidden message-only windows.
        // Dispatching the thread's Windows messages keeps them working.
        Application.DoEvents();

        while (_posted.TryDequeue(out PostedWork? work))
        {
            work.Run();
        }

        SynchronizeState();
    }

    private void VerifyAccess()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (!IsUiThread)
        {
            throw new InvalidOperationException("A TextForms session can only be used on the thread that created it.");
        }
    }

    private sealed class PostedWork(Func<object?> work, bool rethrowOnUiThread)
    {
        public TaskCompletionSource<object?> Completion { get; } =
            new(TaskCreationOptions.RunContinuationsAsynchronously);

        public void Run()
        {
            try
            {
                Completion.TrySetResult(work());
            }
            catch (Exception e)
            {
                Completion.TrySetException(e);
                if (rethrowOnUiThread)
                {
                    // Like an unhandled exception in a posted WinForms callback: it surfaces
                    // on the UI thread instead of disappearing in a task nobody awaits.
                    _ = Completion.Task.Exception;
                    throw;
                }
            }
        }

        public void Cancel() => Completion.TrySetException(new ObjectDisposedException(nameof(TerminalSession)));
    }
}
