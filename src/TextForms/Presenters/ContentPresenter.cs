using TextForms.Terminal;

namespace TextForms.Presenters;

internal sealed class ContentPresenter : ControlPresenter
{
    public override void Paint(Control control, Canvas canvas, PaintContext context)
    {
        var style = context.StyleOf(control);
        canvas.Fill(' ', style);
        bool frame = control is Button && canvas.Size.Height >= 3 && canvas.Size.Width >= 4;
        int inset = frame ? 1 : 0;
        if (frame) context.DrawFrame(canvas, canvas.Bounds, context.Glyphs.ButtonBorder, style, raised: true);
        if (context.IsFocused(control)) style = style with { Attributes = style.Attributes | TextAttributes.Underline };
        int width = Math.Max(1, canvas.Size.Width - 2 * inset), row = inset;
        foreach (string line in ((ITextFormsContent)control).TerminalText.ReplaceLineEndings("\n").Split('\n'))
        {
            string remaining = line;
            do
            {
                if (row >= canvas.Size.Height - inset) break;
                int length = Math.Min(width, remaining.Length);
                if (length < remaining.Length && remaining.LastIndexOf(' ', length - 1, length) is > 0 and var space) length = space;
                canvas.DrawText(inset, row++, remaining.AsSpan(0, length), style);
                remaining = remaining[length..].TrimStart();
            } while (remaining.Length > 0);
        }
        context.PaintChildren(control, canvas);
    }
}
