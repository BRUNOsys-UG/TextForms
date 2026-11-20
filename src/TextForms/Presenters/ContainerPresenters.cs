using TextForms.Terminal;

namespace TextForms.Presenters;

/// <summary>Panels, user controls and any other control that only hosts children.</summary>
internal sealed class ContainerPresenter : ControlPresenter
{
    public override void HandleWheel(Control control, int delta)
    {
        if (control is not ScrollableControl { AutoScroll: true } viewport || delta == 0) return;
        var position = viewport.AutoScrollPosition;
        int maximum = Math.Max(0, viewport.DisplayRectangle.Height - viewport.ClientSize.Height);
        int step = Math.Max(1, viewport.Font.Height) * 3 * Math.Max(1, Math.Abs(delta / 120));
        viewport.AutoScrollPosition = new Point(-position.X, Math.Clamp(-position.Y - Math.Sign(delta) * step, 0, maximum));
    }

    internal static void Reveal(ScrollableControl viewport, Control child)
    {
        if (viewport.IsHandleCreated) { viewport.ScrollControlIntoView(child); return; }
        int top = child.Top;
        for (Control? parent = child.Parent; parent != null && parent != viewport; parent = parent.Parent)
        {
            top += parent.Top;
            if (parent is ScrollableControl { AutoScroll: true, IsHandleCreated: false } nested)
                top += nested.AutoScrollPosition.Y;
        }
        int current = -viewport.AutoScrollPosition.Y;
        int bottom = top + child.Height;
        int target = top < current ? top : bottom > current + viewport.ClientSize.Height ? bottom - viewport.ClientSize.Height : current;
        int maximum = Math.Max(0, viewport.DisplayRectangle.Height - viewport.ClientSize.Height);
        if (target != current)
            viewport.AutoScrollPosition = new Point(-viewport.AutoScrollPosition.X, Math.Clamp(target, 0, maximum));
    }

    public override void Paint(Control control, Canvas canvas, PaintContext context)
    {
        canvas.Fill(' ', context.StyleOf(control));
        context.PaintChildren(control, canvas);
    }
}

/// <summary>A frame: a border with the caption set into its top edge.</summary>
internal sealed class GroupBoxPresenter : ControlPresenter
{
    public override void Paint(Control control, Canvas canvas, PaintContext context)
    {
        CellStyle style = context.StyleOf(control);
        canvas.Fill(' ', style);
        canvas.DrawBox(canvas.Bounds, context.Glyphs.GroupBorder, style);

        MnemonicText caption = MnemonicText.Parse(control.Text, useMnemonic: true);
        int available = canvas.Size.Width - 6;
        if (caption.Text.Length > 0 && available > 0)
        {
            int length = Math.Min(caption.Text.Length, available);
            canvas.Set(2, 0, ' ', style);
            caption.Draw(canvas, 3, 0, length, style, context.MnemonicColor(control, style));
            canvas.Set(3 + length, 0, ' ', style);
        }

        context.PaintChildren(control, canvas);
    }
}

/// <summary>
/// Stands in for controls that have no terminal representation yet. The control itself keeps
/// working as an object; it is just not usable on screen.
/// </summary>
internal sealed class PlaceholderPresenter : ControlPresenter
{
    public override void Paint(Control control, Canvas canvas, PaintContext context)
    {
        CellStyle style = context.StyleOf(control) with { Foreground = context.Theme.DisabledText };
        canvas.Fill('░', style);

        string name = $" {control.GetType().Name} ";
        if (name.Length <= canvas.Size.Width)
        {
            CellStyle nameStyle = context.IsFocused(control) ? context.FocusStyleOf(control) : style;
            canvas.DrawText((canvas.Size.Width - name.Length) / 2, (canvas.Size.Height - 1) / 2, name, nameStyle);
        }
    }
}
