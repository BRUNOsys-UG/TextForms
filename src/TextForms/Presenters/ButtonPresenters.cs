using TextForms.Interop;
using TextForms.Terminal;

namespace TextForms.Presenters;

// Buttons, check boxes and radio buttons need no key handling of their own: ButtonBase reacts
// to the space bar in its managed OnKeyDown/OnKeyUp and raises Click, and CheckBox/RadioButton
// change their state in OnClick. The session only has to deliver the key events.

/// <summary>
/// A command button. With three rows or more it is a box with a raised border; with fewer it
/// is its caption in square brackets. The focused button underlines its caption, the
/// default button has a stronger border.
/// </summary>
internal sealed class ButtonPresenter : ControlPresenter
{
    public override Rectangle GetCellBounds(Control control, CellMetrics metrics)
    {
        int rows = BlockFont.RowsFor(control);
        if (rows > 1)
        {
            Rectangle bounds = metrics.ToCells(control.Bounds);
            if (control.AutoSize)
            {
                var button = (Button)control;
                Size caption = BlockFont.Measure(MnemonicText.Parse(button.Text, button.UseMnemonic).Text, rows);
                bounds.Size = new Size(Math.Max(bounds.Width, caption.Width + 2), Math.Max(bounds.Height, caption.Height + 2));
            }
            return bounds;
        }
        return metrics.IsSingleLine(control.Height)
            ? metrics.ToLine(control.Bounds, metrics.ControlRows)
            : metrics.ToCells(control.Bounds);
    }

    public override void Paint(Control control, Canvas canvas, PaintContext context)
    {
        var button = (Button)control;
        CellStyle style = context.StyleOf(button);
        canvas.Fill(' ', style);

        int width = canvas.Size.Width;
        int height = canvas.Size.Height;
        int row = (height - 1) / 2;
        int fontRows = BlockFont.RowsFor(button);
        bool isDefault = button.Enabled && ControlAccess.IsDefault(button);

        bool frame = height >= (fontRows > 1 ? fontRows + 2 : 3) && width >= 4;
        if (frame)
        {
            BoxStyle box = isDefault ? context.Glyphs.DefaultButtonBorder : context.Glyphs.ButtonBorder;
            context.DrawFrame(canvas, canvas.Bounds, box, style, raised: true);
        }
        else
        {
            CellStyle bracketStyle = isDefault ? style with { Foreground = context.Theme.BorderLight } : style;
            canvas.Set(0, row, context.Glyphs.ButtonLeft, bracketStyle);
            canvas.Set(width - 1, row, context.Glyphs.ButtonRight, bracketStyle);
        }

        MnemonicText text = MnemonicText.Parse(button.Text, button.UseMnemonic);
        // Focus must not replace the button's surface or its application-defined state colors.
        CellStyle captionStyle = context.IsFocused(button)
            ? style with { Attributes = style.Attributes | TextAttributes.Underline }
            : style;
        if (fontRows > 1)
        {
            Canvas caption = canvas.Slice(new Rectangle(1, frame ? 1 : 0, Math.Max(0, width - 2), Math.Max(0, height - (frame ? 2 : 0))));
            BlockFont.Draw(caption, text, fontRows, button.TextAlign, captionStyle, button.Enabled ? context.Theme.MnemonicText : captionStyle.Foreground);
            return;
        }
        int available = Math.Max(0, width - 2);
        int x = 1 + Math.Max(0, (available - text.Text.Length) / 2);
        text.Draw(canvas, x, row, available, captionStyle, button.Enabled ? context.Theme.MnemonicText : captionStyle.Foreground);
    }
}

internal abstract class CheckablePresenter : ControlPresenter
{
    public override Rectangle GetCellBounds(Control control, CellMetrics metrics)
    {
        Rectangle bounds = metrics.IsSingleLine(control.Height)
            ? metrics.ToLine(control.Bounds, 1)
            : metrics.ToCells(control.Bounds);
        if (control.AutoSize)
        {
            bounds.Width = 4 + MnemonicText.Parse(control.Text, useMnemonic: true).Text.Length;
        }

        return bounds;
    }

    public override void Paint(Control control, Canvas canvas, PaintContext context)
    {
        var button = (ButtonBase)control;
        bool focused = context.IsFocused(button);
        CellStyle style = context.StyleOf(button);
        canvas.Fill(' ', style);

        int row = (canvas.Size.Height - 1) / 2;
        canvas.DrawText(0, row, GetGlyph(button, context.Glyphs), style);

        MnemonicText text = MnemonicText.Parse(button.Text, button.UseMnemonic);
        CellStyle captionStyle = focused ? context.FocusStyleOf(button) : style;
        text.Draw(canvas, 4, row, canvas.Size.Width - 4, captionStyle, context.MnemonicColor(button, captionStyle));

        if (focused)
        {
            context.SetCursor(canvas, new Point(1, row));
        }
    }

    protected abstract string GetGlyph(ButtonBase button, GlyphSet glyphs);
}

internal sealed class CheckBoxPresenter : CheckablePresenter
{
    protected override string GetGlyph(ButtonBase button, GlyphSet glyphs) => ((CheckBox)button).CheckState switch
    {
        CheckState.Checked => $"[{glyphs.CheckMark}]",
        CheckState.Indeterminate => "[-]",
        _ => "[ ]",
    };
}

internal sealed class RadioButtonPresenter : CheckablePresenter
{
    protected override string GetGlyph(ButtonBase button, GlyphSet glyphs) =>
        ((RadioButton)button).Checked ? $"({glyphs.RadioMark})" : "( )";
}
