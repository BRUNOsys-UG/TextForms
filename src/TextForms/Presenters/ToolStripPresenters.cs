using System.Runtime.CompilerServices;
using TextForms.Interop;
using TextForms.Terminal;

namespace TextForms.Presenters;

/// <summary>
/// The menu bar. Its items, their shortcuts, check marks and events are those of the
/// <see cref="MenuStrip"/>; only the way a menu is shown differs: the original would open a
/// drop-down window, here it is a popup of the session.
/// </summary>
internal sealed class MenuStripPresenter : ControlPresenter
{
    private static readonly ConditionalWeakTable<ToolStrip, MenuState> s_states = new();
    private static readonly KeysConverter s_keysConverter = new();

    private sealed class MenuState
    {
        /// <summary>The top-level item whose menu is open.</summary>
        public ToolStripItem? Open;
    }

    public override Rectangle GetCellBounds(Control control, CellMetrics metrics)
    {
        // One row, at the top of the area the strip occupies in pixels.
        Rectangle bounds = metrics.ToCells(control.Bounds);
        return new Rectangle(bounds.X, bounds.Y, bounds.Width, 1);
    }

    public override void Paint(Control control, Canvas canvas, PaintContext context)
    {
        var menu = (ToolStrip)control;
        var style = new CellStyle(context.Theme.MenuText, context.Theme.MenuBackground);
        canvas.Fill(' ', style);

        ToolStripItem? open = s_states.TryGetValue(menu, out MenuState? state) ? state.Open : null;
        foreach ((ToolStripItem item, int start, int length) in ToolStripLayout.Arrange(menu, canvas.Size.Width))
        {
            CellStyle itemStyle = !item.Enabled || !menu.Enabled
                ? style with { Foreground = context.Theme.DisabledText }
                : ReferenceEquals(item, open)
                    ? new CellStyle(context.Theme.FocusText, context.Theme.FocusBackground)
                    : style;
            canvas.Fill(new Rectangle(start, 0, length, 1), ' ', itemStyle);

            MnemonicText text = MnemonicText.Parse(item.Text, useMnemonic: true);
            TerminalColor mnemonic = !item.Enabled || !menu.Enabled
                ? itemStyle.Foreground
                : ReferenceEquals(item, open) ? context.Theme.ControlBackground : context.Theme.MenuMnemonicText;
            text.Draw(canvas, start + 1, 0, length - 2, itemStyle, mnemonic);
        }
    }

    public override void HandleClick(Control control, Size size, Point cell, MouseEventArgs e)
    {
        var menu = (ToolStrip)control;
        foreach ((ToolStripItem item, int start, int length) in ToolStripLayout.Arrange(menu, size.Width))
        {
            if (cell.X >= start && cell.X < start + length && item.Enabled)
            {
                Open(menu, item);
                return;
            }
        }
    }

    /// <summary>F10, Alt+letter and the shortcuts of all items work wherever the focus is.</summary>
    public override bool HandleFormKey(Control control, Keys keyData, char character)
    {
        var menu = (ToolStrip)control;
        if (!menu.Enabled)
        {
            return false;
        }

        if (keyData == Keys.F10)
        {
            ToolStripItem? first = GetTopLevelItems(menu).FirstOrDefault();
            if (first is not null)
            {
                Open(menu, first);
                return true;
            }
        }

        if ((keyData & Keys.Modifiers) == Keys.Alt && character != '\0')
        {
            ToolStripItem? item = GetTopLevelItems(menu).FirstOrDefault(i => Control.IsMnemonic(character, i.Text));
            if (item is not null)
            {
                Open(menu, item);
                return true;
            }
        }

        if (ToolStripManager.IsValidShortcut(keyData) && FindShortcut(menu.Items, keyData) is { } target)
        {
            target.PerformClick();
            return true;
        }

        return false;
    }

    /// <summary>Opens the menu of a top-level item, or clicks the item if it has none.</summary>
    internal static void Open(ToolStrip menu, ToolStripItem item)
    {
        if (TerminalSession.Current is not { } session)
        {
            return;
        }

        session.CloseAllPopups();
        if (item is not ToolStripDropDownItem dropDown)
        {
            item.PerformClick();
            return;
        }

        Rectangle? anchor = null;
        if (session.GetScreenBounds(menu) is { } bounds)
        {
            if (menu is not MenuStrip) anchor = ToolStripPresenter.ItemBounds(menu, item, bounds);
            else
            foreach ((ToolStripItem candidate, int start, int length) in ToolStripLayout.Arrange(menu, bounds.Width))
            {
                if (ReferenceEquals(candidate, item))
                {
                    anchor = new Rectangle(bounds.X + start, bounds.Y, length, 1);
                }
            }
        }

        if (anchor is null || !OpenDropDown(session, menu, dropDown, dropDown, anchor.Value, PopupPlacement.Below, level: 0))
        {
            // No items even after DropDownOpening: an item that is just a command.
            item.PerformClick();
        }
    }

    private static bool OpenDropDown(
        TerminalSession session,
        ToolStrip menu,
        ToolStripDropDownItem topLevel,
        ToolStripDropDownItem owner,
        Rectangle anchor,
        PopupPlacement placement,
        int level)
    {
        // Applications enable, check and even create menu items in this event.
        ControlAccess.OnDropDownShow(owner, EventArgs.Empty);
        ToolStripItem[] entries = owner.DropDownItems.Cast<ToolStripItem>().Where(item => item.Available).ToArray();
        if (entries.Length == 0)
        {
            return false;
        }

        PopupItem[] items = Array.ConvertAll(entries, ToPopupItem);
        var list = new PopupList(
            items,
            anchor,
            placement: placement,
            useMnemonics: true,
            checkColumn: entries.Any(item => item is ToolStripMenuItem { Checked: true } or ToolStripMenuItem { CheckOnClick: true }));

        if (level == 0)
        {
            s_states.GetOrCreateValue(menu).Open = topLevel;
        }

        session.OpenPopup(new MenuPopup(menu, topLevel, owner, list, level));
        ControlAccess.OnDropDownOpened(owner, EventArgs.Empty);
        return true;
    }

    internal static PopupItem ToPopupItem(ToolStripItem item)
    {
        if (item is ToolStripSeparator)
        {
            return PopupItem.Separator;
        }

        string shortcut = string.Empty;
        bool isChecked = false;
        if (item is ToolStripMenuItem menuItem)
        {
            isChecked = menuItem.Checked;
            if (menuItem.ShowShortcutKeys && menuItem.ShortcutKeys != Keys.None)
            {
                shortcut = menuItem.ShortcutKeyDisplayString ?? s_keysConverter.ConvertToString(menuItem.ShortcutKeys) ?? string.Empty;
            }
        }

        return new PopupItem(
            item.Text ?? string.Empty,
            shortcut,
            item.Enabled,
            isChecked,
            HasSubmenu: item is ToolStripDropDownItem { HasDropDownItems: true },
            Tag: item);
    }

    private static IEnumerable<ToolStripItem> GetTopLevelItems(ToolStrip menu) =>
        menu.Items.Cast<ToolStripItem>().Where(item => item.Available && item.Enabled);

    private static ToolStripMenuItem? FindShortcut(ToolStripItemCollection items, Keys shortcut)
    {
        foreach (ToolStripItem item in items)
        {
            if (!item.Enabled || !item.Available || item is not ToolStripDropDownItem dropDown)
            {
                continue;
            }

            if (item is ToolStripMenuItem menuItem && menuItem.ShortcutKeys == shortcut)
            {
                return menuItem;
            }

            if (FindShortcut(dropDown.DropDownItems, shortcut) is { } nested)
            {
                return nested;
            }
        }

        return null;
    }

    private sealed class MenuPopup(
        ToolStrip menu,
        ToolStripDropDownItem topLevel,
        ToolStripDropDownItem owner,
        PopupList list,
        int level) : Popup(list)
    {
        public override void Accept(TerminalSession session, int index)
        {
            if (List.Items[index].Tag is not ToolStripItem item)
            {
                return;
            }

            if (item is ToolStripDropDownItem { HasDropDownItems: true } submenu)
            {
                OpenDropDown(session, menu, topLevel, submenu, List.GetRowBounds(index), PopupPlacement.Right, level + 1);
                return;
            }

            // The menu is gone before the command runs: the command may open a dialog.
            session.CloseAllPopups();
            item.PerformClick();
        }

        public override bool HandleKey(TerminalSession session, Keys keyData, char character)
        {
            switch (keyData)
            {
                case Keys.Left when level > 0:
                    session.ClosePopup(this);
                    return true;

                case Keys.Left:
                    OpenNeighbor(-1);
                    return true;

                case Keys.Right when List.Selected >= 0 && List.Items[List.Selected].HasSubmenu:
                    Accept(session, List.Selected);
                    return true;

                case Keys.Right:
                    OpenNeighbor(1);
                    return true;

                case Keys.F10:
                    session.CloseAllPopups();
                    return true;
            }

            if (character != '\0' && !char.IsControl(character) && List.Select(List.FindMnemonic(character)))
            {
                Accept(session, List.Selected);
                return true;
            }

            return false;
        }

        public override void OnClosed()
        {
            ControlAccess.OnDropDownClosed(owner, EventArgs.Empty);
            if (level == 0 && s_states.TryGetValue(menu, out MenuState? state) && ReferenceEquals(state.Open, topLevel))
            {
                state.Open = null;
            }
        }

        private void OpenNeighbor(int direction)
        {
            ToolStripItem[] items = GetTopLevelItems(menu).ToArray();
            int index = Array.IndexOf(items, topLevel);
            if (index >= 0 && items.Length > 1)
            {
                Open(menu, items[(index + direction + items.Length) % items.Length]);
            }
        }
    }
}

/// <summary>The status bar: one row at the bottom, with its labels side by side.</summary>
internal sealed class StatusStripPresenter : ControlPresenter
{
    public override Rectangle GetCellBounds(Control control, CellMetrics metrics)
    {
        // One row, at the bottom of the area the strip occupies in pixels.
        Rectangle bounds = metrics.ToCells(control.Bounds);
        return new Rectangle(bounds.X, bounds.Bottom - 1, bounds.Width, 1);
    }

    public override void Paint(Control control, Canvas canvas, PaintContext context)
    {
        var strip = (ToolStrip)control;
        var style = new CellStyle(context.Theme.MenuText, context.Theme.MenuBackground);
        canvas.Fill(' ', style);

        foreach ((ToolStripItem item, int start, int length) in ToolStripLayout.Arrange(strip, canvas.Size.Width))
        {
            CellStyle itemStyle = item.Enabled ? style : style with { Foreground = context.Theme.DisabledText };
            switch (item)
            {
                case ToolStripSeparator:
                    canvas.Set(start, 0, '│', itemStyle);
                    break;

                case ToolStripProgressBar progress:
                {
                    int range = progress.Maximum - progress.Minimum;
                    double fraction = range <= 0 ? 0 : (double)(progress.Value - progress.Minimum) / range;
                    int width = length - 2;
                    int done = (int)Math.Round(width * Math.Clamp(fraction, 0, 1));
                    canvas.Fill(new Rectangle(start + 1, 0, width, 1), context.Glyphs.ProgressRemaining, itemStyle);
                    canvas.Fill(new Rectangle(start + 1, 0, done, 1), context.Glyphs.ProgressDone, itemStyle);
                    break;
                }

                default:
                {
                    string text = MnemonicText.Parse(item.Text, useMnemonic: false).Text;
                    int available = length - 2;
                    if (text.Length > available)
                    {
                        text = text[..Math.Max(0, available)];
                    }

                    int offset = item.TextAlign switch
                    {
                        ContentAlignment.TopRight or ContentAlignment.MiddleRight or ContentAlignment.BottomRight => available - text.Length,
                        ContentAlignment.TopCenter or ContentAlignment.MiddleCenter or ContentAlignment.BottomCenter => (available - text.Length) / 2,
                        _ => 0,
                    };
                    canvas.DrawText(start + 1 + offset, 0, text, itemStyle);
                    break;
                }
            }
        }
    }

    public override void HandleClick(Control control, Size size, Point cell, MouseEventArgs e)
    {
        var strip = (ToolStrip)control;
        foreach ((ToolStripItem item, int start, int length) in ToolStripLayout.Arrange(strip, size.Width))
        {
            if (cell.X >= start && cell.X < start + length && item.Enabled)
            {
                item.PerformClick();
                return;
            }
        }
    }
}

/// <summary>
/// Arranges the items of a strip in one row of cells: an item takes its text plus a space on
/// each side, right-aligned items start from the right, and items that spring share what is left.
/// </summary>
internal static class ToolStripLayout
{
    private const int ProgressBarWidth = 14;

    public static List<(ToolStripItem Item, int Start, int Length)> Arrange(ToolStrip strip, int width)
    {
        ToolStripItem[] items = strip.Items.Cast<ToolStripItem>().Where(item => item.Available).ToArray();
        int[] lengths = Array.ConvertAll(items, GetLength);
        int[] springs = Enumerable.Range(0, items.Length).Where(i => items[i] is ToolStripStatusLabel { Spring: true }).ToArray();

        int free = width - lengths.Sum();
        for (int i = 0; i < springs.Length && free > 0; i++)
        {
            int share = free / (springs.Length - i);
            lengths[springs[i]] += share;
            free -= share;
        }

        var result = new List<(ToolStripItem, int, int)>(items.Length);
        int left = 0;
        int right = width;
        for (int i = 0; i < items.Length; i++)
        {
            if (items[i].Alignment == ToolStripItemAlignment.Right)
            {
                right -= lengths[i];
                result.Add((items[i], right, lengths[i]));
            }
            else
            {
                result.Add((items[i], left, lengths[i]));
                left += lengths[i];
            }
        }

        return result;
    }

    private static int GetLength(ToolStripItem item) => item switch
    {
        ToolStripSeparator => 1,
        ToolStripProgressBar => ProgressBarWidth,
        _ => MnemonicText.Parse(item.Text, useMnemonic: item is not ToolStripStatusLabel).Text.Length + 2,
    };
}
