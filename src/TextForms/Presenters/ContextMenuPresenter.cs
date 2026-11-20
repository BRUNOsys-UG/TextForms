using System.ComponentModel;
using System.Runtime.CompilerServices;
using TextForms.Interop;

namespace TextForms.Presenters;

internal static class ContextMenuPresenter
{
    private sealed class MenuState { public Control? Source; public ContextPopup? Popup; public ToolStripDropDownCloseReason Reason; }
    private static readonly ConditionalWeakTable<ContextMenuStrip, MenuState> States = new();
    internal static Control? Source(ContextMenuStrip menu) => States.GetOrCreateValue(menu).Source;
    internal static void Show(ContextMenuStrip menu, Control? source, Rectangle anchor)
    {
        if (TerminalSession.Current is not { } session || menu.IsDisposed) return;
        session.CloseAllPopups();
        if (session.HasPopups) return;
        MenuState state = States.GetOrCreateValue(menu);
        state.Source = source;
        var opening = new CancelEventArgs();
        ControlAccess.OnOpening(menu, opening);
        if (opening.Cancel || menu.IsDisposed) return;
        ToolStripItem[] entries = menu.Items.Cast<ToolStripItem>().Where(i => i.Available).ToArray();
        if (entries.Length == 0) return;
        var list = new PopupList(entries.Select(MenuStripPresenter.ToPopupItem).ToArray(), anchor, useMnemonics: true,
            checkColumn: entries.OfType<ToolStripMenuItem>().Any(i => i.Checked || i.CheckOnClick));
        state.Popup = new ContextPopup(menu, null, list);
        ControlAccess.SetVisibleState(menu, true);
        session.OpenPopup(state.Popup);
        ControlAccess.OnOpened(menu, EventArgs.Empty);
    }
    internal static void Close(ContextMenuStrip menu, ToolStripDropDownCloseReason reason)
    {
        if (TerminalSession.Current is { } session && States.GetOrCreateValue(menu).Popup is { } popup) session.ClosePopup(popup, reason);
    }
    private sealed class ContextPopup(ContextMenuStrip menu, ToolStripDropDownItem? owner, PopupList list) : Popup(list)
    {
        public override bool CanClose(ToolStripDropDownCloseReason reason)
        {
            if (owner is not null || menu.IsDisposed || menu.Disposing || Source(menu)?.IsDisposed == true) return true;
            var closing = new ToolStripDropDownClosingEventArgs(reason);
            ControlAccess.OnClosing(menu, closing);
            States.GetOrCreateValue(menu).Reason = reason;
            return !closing.Cancel;
        }
        public override void Accept(TerminalSession session, int index)
        {
            if (List.Items[index].Tag is not ToolStripItem item || !item.Enabled) return;
            if (item is ToolStripDropDownItem { HasDropDownItems: true } child)
            {
                ControlAccess.OnDropDownShow(child, EventArgs.Empty);
                ToolStripItem[] entries = child.DropDownItems.Cast<ToolStripItem>().Where(i => i.Available).ToArray();
                if (entries.Length == 0) return;
                var nested = new PopupList(entries.Select(MenuStripPresenter.ToPopupItem).ToArray(), List.GetRowBounds(index), placement: PopupPlacement.Right, useMnemonics: true,
                    checkColumn: entries.OfType<ToolStripMenuItem>().Any(i => i.Checked || i.CheckOnClick));
                session.OpenPopup(new ContextPopup(menu, child, nested));
                ControlAccess.OnDropDownOpened(child, EventArgs.Empty);
                return;
            }
            ContextMenuPresenter.Close(menu, ToolStripDropDownCloseReason.ItemClicked);
            if (States.GetOrCreateValue(menu).Popup is null) item.PerformClick();
        }
        public override bool HandleKey(TerminalSession session, Keys keyData, char character)
        {
            if (keyData == Keys.Left && owner is not null) { session.ClosePopup(this, ToolStripDropDownCloseReason.Keyboard); return true; }
            if (keyData == Keys.Right && List.Selected >= 0 && List.Items[List.Selected].HasSubmenu) { Accept(session, List.Selected); return true; }
            int index = character == '\0' || char.IsControl(character) ? -1 : List.FindMnemonic(character);
            if (index < 0) return false;
            List.Select(index); Accept(session, index); return true;
        }
        public override void OnClosed()
        {
            if (owner is not null) { ControlAccess.OnDropDownClosed(owner, EventArgs.Empty); return; }
            MenuState state = States.GetOrCreateValue(menu);
            state.Popup = null;
            ControlAccess.SetVisibleState(menu, false);
            if (!menu.IsDisposed) ControlAccess.OnClosed(menu, new ToolStripDropDownClosedEventArgs(state.Reason));
        }
    }
}
