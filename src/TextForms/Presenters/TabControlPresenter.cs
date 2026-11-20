using TextForms.Interop;
using TextForms.Terminal;

namespace TextForms.Presenters;

/// <summary>
/// Tabs. The captions are set into the top edge of a frame that holds the selected page.
/// <para>
/// This control needs more than painting: without a handle, <see cref="TabControl"/> neither
/// selects a first page, nor shows and hides pages, nor raises its events when the selection
/// changes. The presenter does all of that, calling the same event methods in the same order
/// as the original (Deselecting, Deselected, Selecting, Selected, SelectedIndexChanged).
/// </para>
/// </summary>
public class TabControlPresenter : ControlPresenter
{
    public override void Prepare(Control control, CellMetrics metrics)
    {
        var tabs = (TabControl)control;
        int count = tabs.TabCount;
        if (count == 0)
        {
            return;
        }

        // The native control selects the first page when it is created.
        ref int selected = ref ControlAccess.SelectedIndex(tabs);
        if (selected < 0 || selected >= count)
        {
            selected = 0;
        }

        // The page fills the inside of the frame.
        Rectangle cells = GetCellBounds(tabs, metrics);
        var pageBounds = new Rectangle(
            metrics.ToPixelsX(1),
            metrics.ToPixelsY(1),
            metrics.ToPixelsX(Math.Max(1, cells.Width - 2)),
            metrics.ToPixelsY(Math.Max(1, cells.Height - 2)));
        ShowSelectedPage(tabs, pageBounds);
    }

    public override void Paint(Control control, Canvas canvas, PaintContext context)
    {
        var tabs = (TabControl)control;
        CellStyle style = context.StyleOf(tabs);
        canvas.Fill(' ', style);
        canvas.DrawBox(canvas.Bounds, context.Glyphs.GroupBorder, style);

        bool focused = context.IsFocused(tabs);
        int selected = tabs.SelectedIndex;
        foreach ((int index, int start, MnemonicText text) in GetCaptions(tabs))
        {
            if (start + text.Text.Length + 2 > canvas.Size.Width - 1)
            {
                break;
            }

            CellStyle captionStyle = index != selected
                ? style
                : focused
                    ? context.FocusStyleOf(tabs)
                    : style with { Foreground = context.Theme.InactiveSelectionText, Background = context.Theme.InactiveSelectionBackground };
            canvas.Set(start, 0, ' ', captionStyle);
            text.Draw(canvas, start + 1, 0, text.Text.Length, captionStyle, context.MnemonicColor(tabs, captionStyle));
            canvas.Set(start + 1 + text.Text.Length, 0, ' ', captionStyle);
        }

        context.PaintChildren(tabs, canvas);
    }

    public override bool WantsKey(Control control, Keys keyData) =>
        (keyData & Keys.KeyCode) is Keys.Left or Keys.Right or Keys.Home or Keys.End;

    public override void HandleKey(Control control, Keys keyData)
    {
        var tabs = (TabControl)control;
        int count = tabs.TabCount;
        if (count == 0 || (keyData & Keys.Modifiers) != Keys.None)
        {
            return;
        }

        int index = tabs.SelectedIndex;
        switch (keyData & Keys.KeyCode)
        {
            case Keys.Left:
                Select(tabs, Math.Max(0, index - 1));
                break;

            case Keys.Right:
                Select(tabs, Math.Min(count - 1, index + 1));
                break;

            case Keys.Home:
                Select(tabs, 0);
                break;

            case Keys.End:
                Select(tabs, count - 1);
                break;
        }
    }

    /// <summary>Ctrl+Tab and Ctrl+PageDown switch pages from anywhere inside the tab control.</summary>
    public override bool PreviewKey(Control control, Keys keyData)
    {
        var tabs = (TabControl)control;
        int count = tabs.TabCount;
        if (count == 0)
        {
            return false;
        }

        int direction = keyData switch
        {
            Keys.Control | Keys.Tab or Keys.Control | Keys.PageDown => 1,
            Keys.Control | Keys.Shift | Keys.Tab or Keys.Control | Keys.PageUp => -1,
            _ => 0,
        };
        if (direction == 0)
        {
            return false;
        }

        Select(tabs, (tabs.SelectedIndex + direction + count) % count);
        return true;
    }

    public override void HandleClick(Control control, Size size, Point cell, MouseEventArgs e)
    {
        var tabs = (TabControl)control;
        if (cell.Y == 0)
        {
            foreach ((int index, int start, MnemonicText text) in GetCaptions(tabs))
            {
                if (cell.X >= start && cell.X < start + text.Text.Length + 2)
                {
                    Select(tabs, index);
                    break;
                }
            }
        }

        if (!tabs.IsDisposed)
        {
            base.HandleClick(control, size, cell, e);
        }
    }

    /// <summary>
    /// Changes the selected page with all events. Returns false if a handler or the validation
    /// of the control that had the focus refused the change.
    /// </summary>
    public static bool Select(TabControl tabs, int index)
    {
        ref int selected = ref ControlAccess.SelectedIndex(tabs);
        int previous = selected;
        int count = tabs.TabCount;
        if (index == previous)
        {
            return true;
        }

        if (index < 0 || index >= count)
        {
            selected = Math.Max(-1, index);
            return true;
        }

        // The focus leaves the old page first, which validates the control that had it.
        bool focusWasInside = tabs.ContainsFocus && !tabs.Focused;
        if (focusWasInside && tabs.GetContainerControl() is { } container)
        {
            container.ActiveControl = tabs;
            if (!ReferenceEquals(container.ActiveControl, tabs))
            {
                return false;
            }
        }

        if (previous >= 0 && previous < count)
        {
            TabPage previousPage = tabs.TabPages[previous];
            var deselecting = new TabControlCancelEventArgs(previousPage, previous, false, TabControlAction.Deselecting);
            ControlAccess.OnDeselecting(tabs, deselecting);
            if (deselecting.Cancel)
            {
                return false;
            }

            ControlAccess.OnDeselected(tabs, new TabControlEventArgs(previousPage, previous, TabControlAction.Deselected));
        }

        TabPage page = tabs.TabPages[index];
        selected = index;
        var selecting = new TabControlCancelEventArgs(page, index, false, TabControlAction.Selecting);
        ControlAccess.OnSelecting(tabs, selecting);
        if (selecting.Cancel)
        {
            selected = previous;
            return false;
        }

        ControlAccess.OnSelected(tabs, new TabControlEventArgs(page, index, TabControlAction.Selected));
        ControlAccess.OnSelectedIndexChanged(tabs, EventArgs.Empty);

        if (!tabs.IsDisposed && tabs.Visible)
        {
            ShowSelectedPage(tabs, pageBounds: null);
            if (focusWasInside && tabs.SelectedTab is { } current)
            {
                current.SelectNextControl(null, forward: true, tabStopOnly: true, nested: true, wrap: false);
            }
        }

        return true;
    }

    private static void ShowSelectedPage(TabControl tabs, Rectangle? pageBounds)
    {
        int selected = tabs.SelectedIndex;
        for (int i = 0; i < tabs.TabCount; i++)
        {
            TabPage page = tabs.TabPages[i];
            bool show = i == selected;
            if (show)
            {
                // Same place as the page shown before, until the next Prepare knows better.
                Rectangle bounds = pageBounds ?? tabs.TabPages.Cast<TabPage>().FirstOrDefault(p => p.Visible)?.Bounds ?? page.Bounds;
                if (page.Bounds != bounds)
                {
                    page.Bounds = bounds;
                }
            }
        }

        // Hide before showing, so the focus never has two pages to choose from.
        for (int i = 0; i < tabs.TabCount; i++)
        {
            if (i != selected && tabs.TabPages[i].Visible)
            {
                tabs.TabPages[i].Visible = false;
            }
        }

        if (selected >= 0 && selected < tabs.TabCount && !tabs.TabPages[selected].Visible)
        {
            tabs.TabPages[selected].Visible = true;
        }
    }

    /// <summary>Where each caption starts on the top edge; a caption takes its text plus a space on each side.</summary>
    protected virtual string Caption(TabControl tabs, int index) => tabs.TabPages[index].Text;

    private IEnumerable<(int Index, int Start, MnemonicText Text)> GetCaptions(TabControl tabs)
    {
        int x = 2;
        for (int i = 0; i < tabs.TabCount; i++)
        {
            MnemonicText text = MnemonicText.Parse(Caption(tabs, i), useMnemonic: true);
            yield return (i, x, text);
            x += text.Text.Length + 3;
        }
    }
}
