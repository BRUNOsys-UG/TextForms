using TextForms.Interop;
using TextForms.Terminal;

namespace TextForms.Presenters;

/// <summary>
/// The terminal counterpart of a native control class. The WinForms control object keeps all
/// state and raises all events; a presenter only supplies what the native window would have
/// contributed: how the control looks, which keys it wants for itself, and what keys and
/// clicks do by default. Host factories create session-owned instances, shared by matching
/// controls in that session. Keep per-control state separate and release resources in Dispose.
/// </summary>
public abstract class ControlPresenter : IDisposable
{
    /// <summary>Releases session-owned resources. A session disposes each host presenter once.</summary>
    public virtual void Dispose() { }

    /// <summary>Whether pixel-based native mouse handlers should also run. Semantic host presenters can opt out.</summary>
    public virtual bool UseNativeMouseEvents => true;
    /// <summary>The control's rectangle in cells, relative to its parent.</summary>
    public virtual Rectangle GetCellBounds(Control control, CellMetrics metrics) => metrics.ToCells(control.Bounds);

    /// <summary>
    /// Called for every visible control before input is processed and before painting. For
    /// controls that have to arrange their children themselves, as a tab control does.
    /// </summary>
    public virtual void Prepare(Control control, CellMetrics metrics)
    {
    }

    public abstract void Paint(Control control, Canvas canvas, PaintContext context);

    /// <summary>
    /// Whether the control handles this key itself instead of leaving it to dialog navigation.
    /// This is the information a native control gives in response to <c>WM_GETDLGCODE</c>.
    /// </summary>
    public virtual bool WantsKey(Control control, Keys keyData) => false;

    /// <summary>Whether the control takes typed characters instead of treating them as mnemonics.</summary>
    public virtual bool WantsChar(Control control, char character) => false;

    /// <summary>
    /// Default reaction to a key, after the application's KeyDown handlers had the chance to
    /// mark it as handled. Corresponds to the native control's window procedure.
    /// </summary>
    public virtual void HandleKey(Control control, Keys keyData)
    {
    }

    /// <summary>
    /// Offers a key to a control that contains the focused control (or is it) before KeyDown is
    /// raised. A tab control switches pages on Ctrl+Tab this way. Returns true if the key is used up.
    /// </summary>
    public virtual bool PreviewKey(Control control, Keys keyData) => false;

    /// <summary>Container commands that must precede native preprocessing, such as cancelling a grid editor.</summary>
    public virtual bool HandleCommandKey(Control control, Keys keyData) => false;

    /// <summary>
    /// Offers a key to a control regardless of where the focus is, as menu bars need for
    /// shortcuts and Alt+letter. Returns true if the key is used up.
    /// </summary>
    public virtual bool HandleFormKey(Control control, Keys keyData, char character) => false;

    /// <summary>Reaction to the mouse wheel over the control; positive is away from the user.</summary>
    public virtual void HandleWheel(Control control, int delta)
    {
    }

    /// <summary>Consumes a scrollbar press without starting an item click or double-click.</summary>
    public virtual bool HandleScrollBar(Control control, Size size, Point cell) => false;

    public virtual void HandleMouseDown(Control control, Size size, Point cell) { }
    public virtual void HandleMouseMove(Control control, Size size, Point cell) { }
    public virtual void HandleMouseUp(Control control, Size size, Point cell) { }

    /// <summary>Default reaction to a typed character, after the KeyPress handlers.</summary>
    public virtual void HandleChar(Control control, char character)
    {
    }

    /// <summary>
    /// Default reaction to a left click. <paramref name="cell"/> is relative to the control,
    /// whose size in cells is <paramref name="size"/>. Raises Click, which is all that buttons,
    /// check boxes and radio buttons need: they change their state in OnClick.
    /// </summary>
    public virtual void HandleClick(Control control, Size size, Point cell, MouseEventArgs e) =>
        ControlAccess.OnClick(control, e);

    public virtual void HandleDoubleClick(Control control, Size size, Point cell, MouseEventArgs e) =>
        ControlAccess.OnDoubleClick(control, e);
}
