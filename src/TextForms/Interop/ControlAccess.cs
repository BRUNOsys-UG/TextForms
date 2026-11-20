using System.ComponentModel;
using System.Linq.Expressions;
using System.Reflection;
using System.Runtime.CompilerServices;

namespace TextForms.Interop;

/// <summary>
/// Access to the parts of Windows Forms that the terminal runtime has to drive directly.
/// <para>
/// Almost everything here is the <em>protected</em> API of <see cref="Control"/> and <see cref="Form"/>,
/// which is part of the documented, stable surface. In native mode these methods are called by the
/// window procedure in response to Windows messages; in terminal mode there are no messages, so the
/// session calls them itself. All calls dispatch virtually, so overrides in application code run.
/// </para>
/// <para>
/// The only dependency on WinForms internals is the state bit field of <see cref="Control"/>
/// (<c>Control.States</c> and <c>SetState</c>), which is needed to mark a form as visible or modal
/// without creating a window.
/// </para>
/// </summary>
internal static class ControlAccess
{
    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "OnMainFormClosed")]
    public static extern void OnContextMainFormClosed(ApplicationContext context, object? sender, EventArgs e);
    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "OnScroll")]
    public static extern void OnScroll(ScrollBar bar, ScrollEventArgs e);
    private static readonly Lazy<FieldInfo> s_trackBarValue = new(() => typeof(TrackBar)
        .GetFields(BindingFlags.Instance | BindingFlags.NonPublic)
        .Single(f => f.FieldType == typeof(int) && f.Name.TrimStart('_') == "value"));
    public static void SetTrackBarValue(TrackBar track, int value) => s_trackBarValue.Value.SetValue(track, value);
    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "OnScroll")]
    public static extern void OnScroll(TrackBar track, EventArgs e);
    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "OnValueChanged")]
    public static extern void OnValueChanged(TrackBar track, EventArgs e);
    // The public CancelEdit resets the buffer but leaves the managed editor active.
    // Escape must also end editing, without running CellValidating again.
    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "CancelEdit")]
    public static extern bool CancelEdit(DataGridView grid, bool endEdit);
    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "OnCellClick")]
    public static extern void OnCellClick(DataGridView grid, DataGridViewCellEventArgs e);
    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "OnCellContentClick")]
    public static extern void OnCellContentClick(DataGridView grid, DataGridViewCellEventArgs e);
    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "OnColumnHeaderMouseClick")]
    public static extern void OnColumnHeaderMouseClick(DataGridView grid, DataGridViewCellMouseEventArgs e);
    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "OnOpening")]
    public static extern void OnOpening(ToolStripDropDown menu, CancelEventArgs e);
    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "OnOpened")]
    public static extern void OnOpened(ToolStripDropDown menu, EventArgs e);
    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "OnClosing")]
    public static extern void OnClosing(ToolStripDropDown menu, ToolStripDropDownClosingEventArgs e);
    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "OnClosed")]
    public static extern void OnClosed(ToolStripDropDown menu, ToolStripDropDownClosedEventArgs e);
    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "OnDropDown")]
    public static extern void OnDropDown(DateTimePicker picker, EventArgs e);
    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "OnCloseUp")]
    public static extern void OnCloseUp(DateTimePicker picker, EventArgs e);
    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "OnDateSelected")]
    public static extern void OnDateSelected(MonthCalendar calendar, DateRangeEventArgs e);
    private static readonly Lazy<Action<Control, bool>> s_setVisible = new(() => BuildStateSetter("Visible"));
    private static readonly Lazy<Action<Control, bool>> s_setModal = new(() => BuildStateSetter("Modal"));

    // --- Control: events ---------------------------------------------------------------------

    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "OnClick")]
    public static extern void OnClick(Control control, EventArgs e);

    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "OnKeyDown")]
    public static extern void OnKeyDown(Control control, KeyEventArgs e);

    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "OnKeyPress")]
    public static extern void OnKeyPress(Control control, KeyPressEventArgs e);

    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "OnKeyUp")]
    public static extern void OnKeyUp(Control control, KeyEventArgs e);

    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "OnGotFocus")]
    public static extern void OnGotFocus(Control control, EventArgs e);

    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "OnLostFocus")]
    public static extern void OnLostFocus(Control control, EventArgs e);

    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "OnVisibleChanged")]
    public static extern void OnVisibleChanged(Control control, EventArgs e);

    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "OnMouseDown")]
    public static extern void OnMouseDown(Control control, MouseEventArgs e);

    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "OnMouseClick")]
    public static extern void OnMouseClick(Control control, MouseEventArgs e);

    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "OnMouseUp")]
    public static extern void OnMouseUp(Control control, MouseEventArgs e);

    /// <summary>
    /// Tells the control its new bounds, the way the window procedure does after Windows moved
    /// or resized the window. Raises Resize and runs the layout. Unlike the Size property, this
    /// also works while a form is maximized.
    /// </summary>
    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "UpdateBounds")]
    public static extern void UpdateBounds(Control control, int x, int y, int width, int height, int clientWidth, int clientHeight);

    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "OnDoubleClick")]
    public static extern void OnDoubleClick(Control control, EventArgs e);

    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "OnMouseDoubleClick")]
    public static extern void OnMouseDoubleClick(Control control, MouseEventArgs e);

    // --- Control: keyboard preprocessing (what PreProcessMessage does in native mode) ---------

    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "ProcessCmdKey")]
    public static extern bool ProcessCmdKey(Control control, ref Message msg, Keys keyData);

    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "IsInputKey")]
    public static extern bool IsInputKey(Control control, Keys keyData);

    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "IsInputChar")]
    public static extern bool IsInputChar(Control control, char charCode);

    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "ProcessDialogKey")]
    public static extern bool ProcessDialogKey(Control control, Keys keyData);

    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "ProcessDialogChar")]
    public static extern bool ProcessDialogChar(Control control, char charCode);

    // --- Form: life cycle --------------------------------------------------------------------

    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "OnLoad")]
    public static extern void OnLoad(Form form, EventArgs e);

    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "OnShown")]
    public static extern void OnShown(Form form, EventArgs e);

    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "OnActivated")]
    public static extern void OnActivated(Form form, EventArgs e);

    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "OnDeactivate")]
    public static extern void OnDeactivate(Form form, EventArgs e);

    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "OnClosing")]
    public static extern void OnClosing(Form form, CancelEventArgs e);

    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "OnFormClosing")]
    public static extern void OnFormClosing(Form form, FormClosingEventArgs e);

    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "OnClosed")]
    public static extern void OnClosed(Form form, EventArgs e);

    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "OnFormClosed")]
    public static extern void OnFormClosed(Form form, FormClosedEventArgs e);

    // --- ButtonBase --------------------------------------------------------------------------

    /// <summary>Whether the button is the one that Enter activates right now.</summary>
    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "get_IsDefault")]
    public static extern bool IsDefault(ButtonBase button);

    // --- ComboBox ----------------------------------------------------------------------------
    // Raised by the native combo box through notifications; here the presenter raises them.

    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "OnDropDown")]
    public static extern void OnDropDown(ComboBox comboBox, EventArgs e);

    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "OnDropDownClosed")]
    public static extern void OnDropDownClosed(ComboBox comboBox, EventArgs e);

    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "OnSelectionChangeCommitted")]
    public static extern void OnSelectionChangeCommitted(ComboBox comboBox, EventArgs e);

    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "OnTextUpdate")]
    public static extern void OnTextUpdate(ComboBox comboBox, EventArgs e);

    // --- TabControl --------------------------------------------------------------------------
    // Without a handle, TabControl only stores the selected index: no page becomes visible and
    // no event is raised. The presenter performs the selection with the original event methods.

    [UnsafeAccessor(UnsafeAccessorKind.Field, Name = "_selectedIndex")]
    public static extern ref int SelectedIndex(TabControl tabControl);

    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "OnDeselecting")]
    public static extern void OnDeselecting(TabControl tabControl, TabControlCancelEventArgs e);

    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "OnDeselected")]
    public static extern void OnDeselected(TabControl tabControl, TabControlEventArgs e);

    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "OnSelecting")]
    public static extern void OnSelecting(TabControl tabControl, TabControlCancelEventArgs e);

    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "OnSelected")]
    public static extern void OnSelected(TabControl tabControl, TabControlEventArgs e);

    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "OnSelectedIndexChanged")]
    public static extern void OnSelectedIndexChanged(TabControl tabControl, EventArgs e);

    // --- Menus -------------------------------------------------------------------------------

    /// <summary>Raises DropDownOpening.</summary>
    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "OnDropDownShow")]
    public static extern void OnDropDownShow(ToolStripDropDownItem item, EventArgs e);

    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "OnDropDownOpened")]
    public static extern void OnDropDownOpened(ToolStripDropDownItem item, EventArgs e);

    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "OnDropDownClosed")]
    public static extern void OnDropDownClosed(ToolStripDropDownItem item, EventArgs e);

    // --- TextBox -----------------------------------------------------------------------------

    /// <summary>
    /// The password character as set by the application. The public getter cannot be used:
    /// it is one of the few properties that ask the native control instead of the managed field.
    /// </summary>
    [UnsafeAccessor(UnsafeAccessorKind.Field, Name = "_passwordChar")]
    public static extern ref char PasswordChar(TextBox textBox);

    // --- Internal state ----------------------------------------------------------------------

    /// <summary>
    /// Sets the control's own visibility flag without creating or showing a window.
    /// Raises no events.
    /// </summary>
    public static void SetVisibleState(Control control, bool value) => s_setVisible.Value(control, value);

    /// <summary>Sets what <see cref="Form.Modal"/> reports.</summary>
    public static void SetModalState(Form form, bool value) => s_setModal.Value(form, value);

    private static Action<Control, bool> BuildStateSetter(string flagName)
    {
        const BindingFlags NonPublicInstance = BindingFlags.Instance | BindingFlags.NonPublic;

        Type? states = typeof(Control).GetNestedType("States", BindingFlags.NonPublic);
        MethodInfo? setState = states is null
            ? null
            : typeof(Control).GetMethod("SetState", NonPublicInstance, [states, typeof(bool)]);
        if (states is null || setState is null || !Enum.TryParse(states, flagName, out object? flag))
        {
            throw new PlatformNotSupportedException(
                $"This version of Windows Forms ({typeof(Control).Assembly.GetName().Version}) is not supported by " +
                $"TextForms: the internal control state '{flagName}' was not found.");
        }

        ParameterExpression control = Expression.Parameter(typeof(Control));
        ParameterExpression value = Expression.Parameter(typeof(bool));
        return Expression
            .Lambda<Action<Control, bool>>(
                Expression.Call(control, setState, Expression.Constant(flag, states), value),
                control,
                value)
            .Compile();
    }
}
