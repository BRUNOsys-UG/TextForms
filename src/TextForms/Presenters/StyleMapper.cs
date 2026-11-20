using System.Text;
using TextForms.Terminal;

namespace TextForms.Presenters;

/// <summary>Maps WinForms colors and fonts to terminal styles.</summary>
internal static class StyleMapper
{
    public static CellStyle GetStyle(Control control, Theme theme)
    {
        TerminalColor foreground = control.Enabled
            ? MapColor(control.ForeColor, theme, theme.ControlText)
            : theme.DisabledText;
        TerminalColor background = MapColor(GetOpaqueBackColor(control), theme, theme.ControlBackground);
        return new CellStyle(foreground, background, GetAttributes(control.Font));
    }

    /// <summary>
    /// System colors follow the theme, so an unstyled application gets a consistent text-mode look.
    /// Colors that the application chose explicitly are kept.
    /// </summary>
    public static TerminalColor MapColor(Color color, Theme theme, TerminalColor fallback)
    {
        if (color.IsEmpty || color.A == 0)
        {
            return fallback;
        }

        if (color.IsSystemColor)
        {
            return theme.MapSystemColor(color.ToKnownColor()) ?? fallback;
        }

        return TerminalColor.Rgb(color.R, color.G, color.B);
    }

    /// <summary>Maps style flags; enlarged Label/Button font sizes are handled separately by BlockFont.</summary>
    public static TextAttributes GetAttributes(Font font)
    {
        var attributes = TextAttributes.None;
        if (font.Bold)
        {
            attributes |= TextAttributes.Bold;
        }

        if (font.Italic)
        {
            attributes |= TextAttributes.Italic;
        }

        if (font.Underline)
        {
            attributes |= TextAttributes.Underline;
        }

        if (font.Strikeout)
        {
            attributes |= TextAttributes.Strikeout;
        }

        return attributes;
    }

    private static Color GetOpaqueBackColor(Control control)
    {
        // A transparent control shows what is behind it, which in a cell grid is its parent.
        Control? current = control;
        while (current is not null)
        {
            Color color = current.BackColor;
            if (color.A != 0)
            {
                return color;
            }

            current = current.Parent;
        }

        return Color.Empty;
    }
}

/// <summary>
/// A caption with its mnemonic marker resolved: "&amp;Save" becomes "Save" with index 0.
/// </summary>
internal readonly record struct MnemonicText(string Text, int MnemonicIndex)
{
    public static MnemonicText Parse(string? raw, bool useMnemonic)
    {
        if (string.IsNullOrEmpty(raw))
        {
            return new MnemonicText(string.Empty, -1);
        }

        if (!useMnemonic || !raw.Contains('&'))
        {
            return new MnemonicText(raw, -1);
        }

        var text = new StringBuilder(raw.Length);
        int mnemonicIndex = -1;
        for (int i = 0; i < raw.Length; i++)
        {
            char character = raw[i];
            if (character == '&' && i + 1 < raw.Length)
            {
                i++;
                if (raw[i] != '&' && mnemonicIndex < 0)
                {
                    mnemonicIndex = text.Length;
                }

                text.Append(raw[i]);
            }
            else if (character != '&')
            {
                text.Append(character);
            }
        }

        return new MnemonicText(text.ToString(), mnemonicIndex);
    }

    /// <summary>Draws at most <paramref name="maxWidth"/> characters and highlights the mnemonic.</summary>
    public void Draw(Canvas canvas, int x, int y, int maxWidth, CellStyle style, TerminalColor mnemonicColor)
    {
        int length = Math.Min(Text.Length, Math.Max(0, maxWidth));
        canvas.DrawText(x, y, Text.AsSpan(0, length), style);
        if (MnemonicIndex >= 0 && MnemonicIndex < length)
        {
            canvas.Set(x + MnemonicIndex, y, Text[MnemonicIndex], style with { Foreground = mnemonicColor });
        }
    }
}
