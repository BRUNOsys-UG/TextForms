using TextForms.Terminal;

namespace TextForms.Presenters;

internal sealed class LabelPresenter : ControlPresenter
{
    public override Rectangle GetCellBounds(Control control, CellMetrics metrics)
    {
        var label = (Label)control;
        string[] lines = GetLines(label);
        int fontRows = BlockFont.RowsFor(label);
        if (fontRows > 1)
        {
            Rectangle large = metrics.ToCells(label.Bounds);
            if (label.AutoSize)
            {
                Size size = BlockFont.Measure(MnemonicText.Parse(label.Text, label.UseMnemonic).Text, fontRows);
                large.Size = new Size(Math.Max(1, size.Width), size.Height);
            }
            return large;
        }
        if (!label.AutoSize && !metrics.IsSingleLine(label.Height))
        {
            return metrics.ToCells(label.Bounds);
        }

        Rectangle bounds = metrics.ToLine(label.Bounds, lines.Length);
        if (label.AutoSize)
        {
            // The pixel width was measured for a proportional font. In the cell grid an
            // auto-sized label is simply as wide as its text.
            bounds.Width = Math.Max(1, lines.Max(line => MnemonicText.Parse(line, label.UseMnemonic).Text.Length));
        }

        return bounds;
    }

    public override void Paint(Control control, Canvas canvas, PaintContext context)
    {
        var label = (Label)control;
        CellStyle style = context.StyleOf(label);
        canvas.Fill(' ', style);

        int fontRows = BlockFont.RowsFor(label);
        if (fontRows > 1)
        {
            BlockFont.Draw(canvas, MnemonicText.Parse(label.Text, label.UseMnemonic), fontRows, label.TextAlign, style, context.MnemonicColor(label, style));
            return;
        }

        string[] lines = GetLines(label);
        int width = canvas.Size.Width;
        int height = canvas.Size.Height;
        int top = label.TextAlign switch
        {
            ContentAlignment.MiddleLeft or ContentAlignment.MiddleCenter or ContentAlignment.MiddleRight
                => Math.Max(0, (height - lines.Length) / 2),
            ContentAlignment.BottomLeft or ContentAlignment.BottomCenter or ContentAlignment.BottomRight
                => Math.Max(0, height - lines.Length),
            _ => 0,
        };

        for (int i = 0; i < lines.Length && top + i < height; i++)
        {
            MnemonicText text = MnemonicText.Parse(lines[i], label.UseMnemonic);
            int x = label.TextAlign switch
            {
                ContentAlignment.TopCenter or ContentAlignment.MiddleCenter or ContentAlignment.BottomCenter
                    => Math.Max(0, (width - text.Text.Length) / 2),
                ContentAlignment.TopRight or ContentAlignment.MiddleRight or ContentAlignment.BottomRight
                    => Math.Max(0, width - text.Text.Length),
                _ => 0,
            };
            text.Draw(canvas, x, top + i, width - x, style, context.MnemonicColor(label, style));
        }
    }

    private static string[] GetLines(Label label) => (label.Text ?? string.Empty).ReplaceLineEndings("\n").Split('\n');
}
