using System.Runtime.CompilerServices;
using TextForms.Terminal;

namespace TextForms.Presenters;

internal sealed class ToolStripPresenter : ControlPresenter
{
    private sealed class StripState { public int Selected; }
    private readonly ConditionalWeakTable<ToolStrip, StripState> _states = new();
    public override Rectangle GetCellBounds(Control control, CellMetrics metrics)
    { Rectangle bounds = metrics.ToCells(control.Bounds); return new Rectangle(bounds.X, bounds.Y, bounds.Width, 1); }
    private static string Caption(ToolStripItem item) => !string.IsNullOrEmpty(item.Text) ? item.Text
        : !string.IsNullOrEmpty(item.ToolTipText) ? item.ToolTipText : !string.IsNullOrEmpty(item.AccessibleName) ? item.AccessibleName : !string.IsNullOrEmpty(item.Name) ? item.Name : "?";
    private static List<(ToolStripItem Item, int X, int Width)> Items(ToolStrip strip)
    {
        var items = new List<(ToolStripItem, int, int)>();
        int x = 0;
        foreach (ToolStripItem item in strip.Items)
        {
            if (!item.Available) continue;
            int width = item is ToolStripSeparator ? 2 : item is ToolStripControlHost ? 16 : MnemonicText.Parse(Caption(item), true).Text.Length + 4;
            items.Add((item, x, width)); x += width;
        }
        return items;
    }
    public override void Paint(Control control, Canvas canvas, PaintContext context)
    {
        var strip = (ToolStrip)control;
        CellStyle style = new(context.Theme.MenuText, context.Theme.MenuBackground);
        canvas.Fill(' ', style);
        var items = Items(strip);
        int selected = _states.GetOrCreateValue(strip).Selected;
        for (int i = 0; i < items.Count; i++)
        {
            var (item, x, width) = items[i];
            CellStyle cell = !item.Enabled ? style with { Foreground = context.Theme.DisabledText } : style;
            if (context.IsFocused(strip) && selected == i) cell = cell with { Attributes = cell.Attributes | TextAttributes.Underline };
            if (item is ToolStripSeparator) { canvas.Set(x, 0, '│', cell); continue; }
            if (item is ToolStripLabel) { canvas.DrawText(x + 1, 0, Caption(item), cell); continue; }
            bool check = item is ToolStripButton { Checked: true };
            string text = item is ToolStripControlHost host ? host.Control.Text : Caption(item);
            MnemonicText caption = MnemonicText.Parse(text, item is not ToolStripControlHost);
            canvas.Set(x, 0, '[', cell); canvas.Set(x + width - 2, 0, ']', cell);
            if (check) canvas.Set(x + 1, 0, context.Glyphs.CheckMark, cell);
            caption.Draw(canvas, x + (check ? 2 : 1), 0, width - (check ? 4 : 3), cell, item.Enabled ? context.Theme.MenuMnemonicText : cell.Foreground);
            if (item is ToolStripDropDownItem { HasDropDownItems: true }) canvas.Set(x + width - 3, 0, context.Glyphs.DropDownArrow, cell);
        }
    }
    internal static Rectangle? ItemBounds(ToolStrip strip, ToolStripItem item, Rectangle bounds)
    {
        var entry = Items(strip).FirstOrDefault(i => ReferenceEquals(i.Item, item));
        return entry.Item is null ? null : new Rectangle(bounds.X + entry.X, bounds.Y, entry.Width, 1);
    }
    private static void Activate(ToolStrip strip, ToolStripItem item, bool dropdown = false)
    {
        if (!item.Enabled || !item.Available || item is ToolStripSeparator or ToolStripLabel) return;
        if (item is ToolStripControlHost host) { host.Control.Focus(); return; }
        if (item is ToolStripSplitButton split && !dropdown) { split.PerformButtonClick(); return; }
        if (item is ToolStripDropDownItem { HasDropDownItems: true }) MenuStripPresenter.Open(strip, item); else item.PerformClick();
    }
    public override bool WantsKey(Control control, Keys keyData) => (keyData & Keys.KeyCode) is Keys.Left or Keys.Right or Keys.Enter or Keys.Space or Keys.Down;
    public override void HandleKey(Control control, Keys keyData)
    {
        var strip = (ToolStrip)control;
        var items = Items(strip);
        if (items.Count == 0) return;
        StripState state = _states.GetOrCreateValue(strip);
        state.Selected = Math.Clamp(state.Selected, 0, items.Count - 1);
        if (keyData is Keys.Left or Keys.Right)
        {
            int direction = keyData == Keys.Right ? 1 : -1;
            for (int step = 1; step <= items.Count; step++)
            {
                int next = (state.Selected + direction * step + items.Count) % items.Count;
                if (items[next].Item is not (ToolStripSeparator or ToolStripLabel) && items[next].Item.Enabled) { state.Selected = next; break; }
            }
        }
        else if (keyData is Keys.Enter or Keys.Space or Keys.Down) Activate(strip, items[state.Selected].Item, keyData == Keys.Down);
    }
    public override bool HandleFormKey(Control control, Keys keyData, char character)
    {
        if ((keyData & Keys.Modifiers) != Keys.Alt || character == '\0') return false;
        var strip = (ToolStrip)control;
        ToolStripItem? item = strip.Items.Cast<ToolStripItem>().FirstOrDefault(i => i.Enabled && i.Available && Control.IsMnemonic(character, i.Text));
        if (item is null) return false;
        Activate(strip, item); return true;
    }
    public override void HandleClick(Control control, Size size, Point cell, MouseEventArgs e)
    {
        var strip = (ToolStrip)control;
        var items = Items(strip);
        int index = items.FindIndex(i => cell.X >= i.X && cell.X < i.X + i.Width);
        if (index < 0) return;
        _states.GetOrCreateValue(strip).Selected = index;
        Activate(strip, items[index].Item, cell.X >= items[index].X + items[index].Width - 3);
    }
}
