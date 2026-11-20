using System.ComponentModel;
using System.Reflection;
using HarmonyLib;

namespace TextForms.Interop;

/// <summary>
/// The intervention point in the unmodified Windows Forms runtime.
/// <para>
/// A small number of WinForms methods are detoured at run time. Each detour first asks whether the
/// call belongs to a terminal session. If not, the original method runs untouched, so native forms
/// in the same process (and the whole application in native mode, where the hooks are never even
/// installed) behave exactly as before.
/// </para>
/// <para>
/// The central hook is <c>Control.CreateHandle</c>: in a terminal session it does nothing, which
/// guarantees that no native window can come into existence. WinForms controls keep their complete
/// state in managed fields while they have no handle, so they stay fully functional as the model
/// that the terminal renders. The remaining hooks redirect the few operations that inherently need
/// the window system: showing and closing forms, modal loops, focus, and cross-thread calls.
/// </para>
/// </summary>
internal static class RuntimeHooks
{
    private const BindingFlags Declared =
        BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;

    private static readonly object s_gate = new();
    private static bool s_installed;

    public static void EnsureInstalled()
    {
        lock (s_gate)
        {
            if (s_installed)
            {
                return;
            }

            var harmony = new Harmony("TextForms.RuntimeHooks");

            // Control.CreateHandle and every override in WinForms itself (Form, for example,
            // continues to work with the handle after calling the base method).
            foreach (MethodInfo createHandle in FindCreateHandleMethods())
            {
                Patch(harmony, createHandle, nameof(CreateHandle));
            }

            Patch(harmony, Method(typeof(Form), "SetVisibleCore", typeof(bool)), nameof(FormSetVisibleCore));
            Patch(harmony, Method(typeof(Form), nameof(Form.Show), typeof(IWin32Window)), nameof(FormShow));
            Patch(harmony, Method(typeof(Form), nameof(Form.ShowDialog), typeof(IWin32Window)), nameof(FormShowDialog));
            Patch(harmony, Method(typeof(Form), nameof(Form.Close)), nameof(FormClose));
            Patch(harmony, Method(typeof(Form), nameof(Form.Activate)), nameof(FormActivate));
            Patch(harmony, Getter(typeof(Form), nameof(Form.ActiveForm)), nameof(FormActiveForm));
            Patch(harmony, Method(typeof(CommonDialog), nameof(CommonDialog.ShowDialog), typeof(IWin32Window)), nameof(CommonDialogShowDialog));

            foreach (MethodInfo showCore in typeof(MessageBox).GetMethods(Declared).Where(m => m.Name == "ShowCore"))
            {
                Patch(harmony, showCore, nameof(MessageBoxShowCore));
            }

            Patch(harmony, Method(typeof(Control), nameof(Control.Focus)), nameof(ControlFocus));
            Patch(harmony, Getter(typeof(Control), nameof(Control.Focused)), nameof(ControlFocused));
            Patch(harmony, Getter(typeof(Control), nameof(Control.ContainsFocus)), nameof(ControlContainsFocus));
            Patch(harmony, Getter(typeof(Control), nameof(Control.ModifierKeys)), nameof(ControlModifierKeys));
            Patch(harmony, Getter(typeof(Control), nameof(Control.MouseButtons)), nameof(ControlMouseButtons));

            Patch(harmony, Getter(typeof(Control), nameof(Control.InvokeRequired)), nameof(ControlInvokeRequired));
            Patch(
                harmony,
                Method(typeof(Control), "MarshaledInvoke", typeof(Control), typeof(Delegate), typeof(object[]), typeof(bool)),
                nameof(ControlMarshaledInvoke));
            Patch(harmony, Method(typeof(Control), nameof(Control.EndInvoke), typeof(IAsyncResult)), nameof(ControlEndInvoke));

            Patch(harmony, Method(typeof(Application), nameof(Application.Exit), typeof(CancelEventArgs)), nameof(ApplicationExit));

            // Properties whose getter queries the native control although the value is also
            // kept in a managed field.
            Patch(harmony, Getter(typeof(TextBox), nameof(TextBox.PasswordChar)), nameof(TextBoxPasswordChar));

            // Without a handle the setter only stores the index; the presenter performs the
            // complete change of the page, with the events an application expects.
            Patch(harmony, Setter(typeof(TabControl), nameof(TabControl.SelectedIndex)), nameof(TabControlSetSelectedIndex));

            ItemControlHooks.Install(harmony);
            foreach (MethodInfo invalidate in typeof(Control).GetMethods(Declared).Where(m => m.Name == nameof(Control.Invalidate)))
                Patch(harmony, invalidate, nameof(ControlInvalidate));
            ContextMenuHooks.Install(harmony);
            s_installed = true;
        }
    }

    // --- Prefixes: return true to run the original method ------------------------------------

    private static bool CreateHandle(Control __instance) => TerminalSession.FindFor(__instance) is null;

    private static void ControlInvalidate(Control __instance)
    {
        if (TerminalSession.FindFor(__instance) is not null) Presenters.ControlInvalidation.Touch(__instance);
        if (__instance is PictureBox picture && TerminalSession.FindFor(picture) is not null)
            Presenters.PictureBoxPresenter.Invalidate(picture);
        else if (__instance is DataGridView grid && TerminalSession.FindFor(grid) is not null)
            Presenters.PictureBoxPresenter.InvalidateGrid(grid);
    }

    private static bool FormShow(Form __instance, IWin32Window? owner)
    {
        if (TerminalSession.Current is not { } session) return true;
        if (owner is Control control && control.FindForm() is { } parent) __instance.Owner = parent;
        session.Show(__instance);
        return false;
    }

    private static bool FormSetVisibleCore(Form __instance, bool value)
    {
        // Forms that are embedded as child controls (TopLevel = false, MDI children) are not windows
        // of the session; for them the original, handle-less code path is right.
        if (TerminalSession.Current is not { } session || !__instance.TopLevel)
        {
            return true;
        }

        session.SetFormVisible(__instance, value);
        return false;
    }

    private static bool FormShowDialog(Form __instance, ref DialogResult __result)
    {
        if (TerminalSession.Current is not { } session)
        {
            return true;
        }

        __result = session.ShowDialog(__instance);
        return false;
    }

    private static bool CommonDialogShowDialog(CommonDialog __instance, ref DialogResult __result)
    {
        if (TerminalSession.Current is not { } session || __instance is not (FileDialog or FolderBrowserDialog))
            return true;

        __result = TextFileDialog.Show(session, __instance);
        return false;
    }

    private static bool FormClose(Form __instance) =>
        TerminalSession.Current is not { } session || !session.CloseForm(__instance);

    private static bool FormActivate(Form __instance)
    {
        if (TerminalSession.Current is not { } session)
        {
            return true;
        }

        session.Activate(__instance);
        return false;
    }

    private static bool FormActiveForm(ref Form? __result)
    {
        if (TerminalSession.Current is not { } session)
        {
            return true;
        }

        __result = session.ActiveForm;
        return false;
    }

    private static bool MessageBoxShowCore(
        string? text,
        string? caption,
        MessageBoxButtons buttons,
        MessageBoxDefaultButton defaultButton,
        ref DialogResult __result)
    {
        if (TerminalSession.Current is not { } session)
        {
            return true;
        }

        __result = TextMessageBox.Show(session, text, caption, buttons, defaultButton);
        return false;
    }

    private static bool ControlFocus(Control __instance, ref bool __result)
    {
        if (TerminalSession.Current is not { } session)
        {
            return true;
        }

        __result = session.FocusControl(__instance);
        return false;
    }

    private static bool ControlFocused(Control __instance, ref bool __result)
    {
        if (TerminalSession.Current is not { } session)
        {
            return true;
        }

        __result = ReferenceEquals(session.FocusedControl, __instance);
        return false;
    }

    private static bool ControlContainsFocus(Control __instance, ref bool __result)
    {
        if (TerminalSession.Current is not { } session)
        {
            return true;
        }

        Control? focused = session.FocusedControl;
        __result = focused is not null && (ReferenceEquals(focused, __instance) || __instance.Contains(focused));
        return false;
    }

    private static bool ControlModifierKeys(ref Keys __result)
    {
        // The physical keyboard of the machine says nothing about a terminal that may be remote.
        if (TerminalSession.Current is not { } session)
        {
            return true;
        }

        __result = session.ModifierKeys;
        return false;
    }

    private static bool ControlMouseButtons(ref MouseButtons __result)
    {
        if (TerminalSession.Current is null)
        {
            return true;
        }

        __result = MouseButtons.None;
        return false;
    }

    private static bool ControlInvokeRequired(Control __instance, ref bool __result)
    {
        if (TerminalSession.FindFor(__instance) is not { } session)
        {
            return true;
        }

        __result = !session.IsUiThread;
        return false;
    }

    private static bool ControlMarshaledInvoke(
        Control caller,
        Delegate method,
        object?[]? args,
        bool synchronous,
        ref object? __result)
    {
        if (TerminalSession.FindFor(caller) is not { } session)
        {
            return true;
        }

        Func<object?> work = () => InvokeDelegate(caller, method, args);
        if (synchronous)
        {
            __result = session.IsUiThread ? work() : session.Post(work, rethrowOnUiThread: false).GetAwaiter().GetResult();
        }
        else
        {
            // Task implements IAsyncResult, which is what BeginInvoke hands to the caller.
            __result = session.Post(work, rethrowOnUiThread: true);
        }

        return false;
    }

    private static bool ControlEndInvoke(IAsyncResult asyncResult, ref object? __result)
    {
        if (asyncResult is not Task<object?> task)
        {
            return true;
        }

        __result = task.GetAwaiter().GetResult();
        return false;
    }

    private static bool ApplicationExit() => !TerminalSession.RequestExitAll();

    private static bool TabControlSetSelectedIndex(TabControl __instance, int value)
    {
        if (TerminalSession.FindFor(__instance) is null)
        {
            return true;
        }

        ArgumentOutOfRangeException.ThrowIfLessThan(value, -1);
        Presenters.TabControlPresenter.Select(__instance, value);
        return false;
    }

    private static bool TextBoxPasswordChar(TextBox __instance, ref char __result)
    {
        if (TerminalSession.FindFor(__instance) is null)
        {
            return true;
        }

        __result = ControlAccess.PasswordChar(__instance);
        return false;
    }

    // --- Helpers -----------------------------------------------------------------------------

    private static object? InvokeDelegate(Control caller, Delegate method, object?[]? args)
    {
        switch (method)
        {
            case Action action when args is null or { Length: 0 }:
                action();
                return null;

            case System.Windows.Forms.MethodInvoker invoker when args is null or { Length: 0 }:
                invoker();
                return null;

            case EventHandler handler when args is null or { Length: 0 }:
                handler(caller, EventArgs.Empty);
                return null;

            default:
                try
                {
                    return method.DynamicInvoke(args);
                }
                catch (TargetInvocationException e) when (e.InnerException is not null)
                {
                    System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(e.InnerException).Throw();
                    throw;
                }
        }
    }

    private static IEnumerable<MethodInfo> FindCreateHandleMethods()
    {
        Type[] types;
        try
        {
            types = typeof(Control).Assembly.GetTypes();
        }
        catch (ReflectionTypeLoadException e)
        {
            types = e.Types.Where(t => t is not null).ToArray()!;
        }

        yield return Method(typeof(Control), "CreateHandle");
        foreach (Type type in types)
        {
            if (type != typeof(Control)
                && typeof(Control).IsAssignableFrom(type)
                && type.GetMethod("CreateHandle", Declared, Type.EmptyTypes) is { IsAbstract: false } method)
            {
                yield return method;
            }
        }
    }

    private static MethodInfo Method(Type type, string name, params Type[] parameters) =>
        type.GetMethod(name, Declared, parameters) ?? throw NotSupported($"{type.Name}.{name}");

    private static MethodInfo Getter(Type type, string property) =>
        type.GetProperty(property, Declared)?.GetMethod ?? throw NotSupported($"{type.Name}.{property}");

    private static MethodInfo Setter(Type type, string property) =>
        type.GetProperty(property, Declared)?.SetMethod ?? throw NotSupported($"{type.Name}.{property}");

    private static void Patch(Harmony harmony, MethodInfo original, string prefix)
    {
        MethodInfo hook = typeof(RuntimeHooks).GetMethod(prefix, BindingFlags.Static | BindingFlags.NonPublic)!;
        try
        {
            harmony.Patch(original, prefix: new HarmonyMethod(hook));
        }
        catch (Exception e) when (e is not PlatformNotSupportedException)
        {
            throw NotSupported($"{original.DeclaringType?.Name}.{original.Name}", e);
        }
    }

    private static PlatformNotSupportedException NotSupported(string member, Exception? inner = null) =>
        new(
            $"This version of Windows Forms ({typeof(Control).Assembly.GetName().Version}) is not supported by " +
            $"TextForms: '{member}' could not be redirected.",
            inner);
}
