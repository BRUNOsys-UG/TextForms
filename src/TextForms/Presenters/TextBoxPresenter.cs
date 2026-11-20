using System.Runtime.CompilerServices;
using TextForms.Terminal;

namespace TextForms.Presenters;

/// <summary>
/// Text input. The text and the selection live in the <see cref="TextBox"/> itself
/// (<see cref="TextBoxBase.Text"/>, <see cref="TextBoxBase.SelectionStart"/>,
/// <see cref="TextBoxBase.SelectionLength"/>), so application code sees the same values as with
/// the native edit control. The presenter adds what only the edit control knew: which end of the
/// selection the caret is on, and how far the content is scrolled.
/// </summary>
internal sealed class TextBoxPresenter : ControlPresenter
{
    private sealed class EditState
    {
        public int Caret;
        public int Anchor;
        public int ScrollX;
        public int ScrollY;
        public bool Dragging;
        public bool ManualScroll;
    }

    private readonly record struct Line(int Start, int Length);

    private static readonly ConditionalWeakTable<TextBox, EditState> s_states = new();

    internal static void ScrollTo(TextBox textBox, int firstLine, int firstColumn)
    {
        EditState state = Synchronize(textBox, textBox.Text);
        state.ScrollY = Math.Clamp(firstLine, 0, GetLines(textBox.Text, textBox.Multiline).Count - 1);
        state.ScrollX = Math.Max(0, firstColumn);
        state.ManualScroll = true;
    }

    public override Rectangle GetCellBounds(Control control, CellMetrics metrics)
    {
        var textBox = (TextBox)control;
        if (textBox.Multiline && !metrics.IsSingleLine(textBox.Height))
        {
            return metrics.ToCells(textBox.Bounds);
        }

        return metrics.ToLine(textBox.Bounds, textBox.BorderStyle == BorderStyle.None ? 1 : metrics.ControlRows);
    }

    public override void Paint(Control control, Canvas canvas, PaintContext context)
    {
        var textBox = (TextBox)control;
        CellStyle style = context.StyleOf(textBox);
        canvas.Fill(' ', style);

        // With room for it, the field gets a sunken border; a field of one or two rows is
        // set in brackets instead.
        Rectangle area = GetTextArea(textBox, canvas.Size);
        if (area.Y > 0)
        {
            context.DrawFrame(canvas, canvas.Bounds, context.Glyphs.FieldBorder, style, raised: false);
        }
        else if (area.X > 0)
        {
            for (int row = 0; row < canvas.Size.Height; row++)
            {
                canvas.Set(0, row, context.Glyphs.FieldLeft, style);
                canvas.Set(canvas.Size.Width - 1, row, context.Glyphs.FieldRight, style);
            }
        }

        canvas = canvas.Slice(area);

        string text = textBox.Text;
        EditState state = Synchronize(textBox, text);
        List<Line> lines = GetLines(text, textBox.Multiline);
        (int caretLine, int caretColumn) = Locate(lines, state.Caret);

        bool focused = context.IsFocused(textBox);
        int width = canvas.Size.Width;
        int height = canvas.Size.Height;
        if (width <= 0 || height <= 0)
        {
            return;
        }

        if (focused && !state.ManualScroll)
        {
            if (caretColumn < state.ScrollX) state.ScrollX = Math.Max(0, caretColumn - width / 2);
            else if (caretColumn >= state.ScrollX + width) state.ScrollX = caretColumn - width + 1;
            state.ScrollY = Math.Clamp(state.ScrollY, Math.Max(0, caretLine - height + 1), caretLine);
        }

        char mask = textBox.PasswordChar != '\0' ? textBox.PasswordChar : textBox.UseSystemPasswordChar ? '*' : '\0';
        int selectionStart = Math.Min(state.Caret, state.Anchor);
        int selectionEnd = Math.Max(state.Caret, state.Anchor);
        CellStyle selectionStyle = style with
        {
            Foreground = context.Theme.SelectionText,
            Background = context.Theme.SelectionBackground,
        };

        for (int row = 0; row < height && state.ScrollY + row < lines.Count; row++)
        {
            Line line = lines[state.ScrollY + row];
            int alignment = AlignmentOffset(textBox, line, width, state.ScrollX);
            for (int column = alignment; column < width; column++)
            {
                int offset = state.ScrollX + column - alignment;
                if (offset >= line.Length)
                {
                    break;
                }

                int index = line.Start + offset;
                bool selected = (focused || !textBox.HideSelection) && index >= selectionStart && index < selectionEnd;
                canvas.Set(column, row, mask != '\0' ? mask : text[index], selected ? selectionStyle : style);
            }
        }

        if (focused)
        {
            int alignment = AlignmentOffset(textBox, lines[caretLine], width, state.ScrollX);
            context.SetCursor(canvas, new Point(Math.Min(width - 1, caretColumn - state.ScrollX + alignment), caretLine - state.ScrollY));
        }
    }

    public override bool WantsKey(Control control, Keys keyData)
    {
        // TextBoxBase.IsInputKey already claims Home, End, Backspace and, depending on its
        // properties, Tab and Enter. The arrow keys were claimed by the native edit control.
        return (keyData & Keys.KeyCode) is Keys.Left or Keys.Right or Keys.Up or Keys.Down or Keys.Delete;
    }

    public override bool WantsChar(Control control, char character) => true;

    public override void HandleKey(Control control, Keys keyData)
    {
        var textBox = (TextBox)control;
        string text = textBox.Text;
        EditState state = Synchronize(textBox, text);
        bool shift = (keyData & Keys.Shift) != 0;
        bool controlKey = (keyData & Keys.Control) != 0;
        if ((keyData & Keys.Alt) != 0)
        {
            return;
        }

        switch (keyData & Keys.KeyCode)
        {
            case Keys.Left:
            case Keys.Up when !textBox.Multiline:
                MoveCaret(textBox, state, controlKey ? PreviousWord(text, state.Caret) : Previous(text, state.Caret), shift, collapseTo: Math.Min(state.Caret, state.Anchor));
                break;

            case Keys.Right:
            case Keys.Down when !textBox.Multiline:
                MoveCaret(textBox, state, controlKey ? NextWord(text, state.Caret) : Next(text, state.Caret), shift, collapseTo: Math.Max(state.Caret, state.Anchor));
                break;

            case Keys.Up:
            case Keys.Down:
            {
                List<Line> lines = GetLines(text, multiline: true);
                (int line, int column) = Locate(lines, state.Caret);
                int target = line + ((keyData & Keys.KeyCode) == Keys.Up ? -1 : 1);
                if (target >= 0 && target < lines.Count)
                {
                    MoveCaret(textBox, state, lines[target].Start + Math.Min(column, lines[target].Length), shift);
                }

                break;
            }

            case Keys.Home:
            case Keys.End:
            {
                List<Line> lines = GetLines(text, textBox.Multiline);
                Line line = controlKey ? new Line(0, text.Length) : lines[Locate(lines, state.Caret).Line];
                MoveCaret(textBox, state, (keyData & Keys.KeyCode) == Keys.Home ? line.Start : line.Start + line.Length, shift);
                break;
            }

            case Keys.Back:
                if (state.Caret == state.Anchor)
                {
                    state.Anchor = Previous(text, state.Caret);
                }

                ReplaceSelection(textBox, state, string.Empty);
                break;

            case Keys.Delete:
                if (state.Caret == state.Anchor)
                {
                    state.Anchor = Next(text, state.Caret);
                }

                ReplaceSelection(textBox, state, string.Empty);
                break;

            case Keys.A when controlKey:
                state.ManualScroll = false;
                state.Anchor = 0;
                state.Caret = text.Length;
                ApplySelection(textBox, state);
                break;

            case Keys.Enter when textBox.Multiline:
                ReplaceSelection(textBox, state, Environment.NewLine);
                break;

            case Keys.Tab when textBox.Multiline && textBox.AcceptsTab:
                ReplaceSelection(textBox, state, "\t");
                break;
        }
    }

    public override void HandleChar(Control control, char character)
    {
        if (char.IsControl(character))
        {
            return;
        }

        var textBox = (TextBox)control;
        character = textBox.CharacterCasing switch
        {
            CharacterCasing.Upper => char.ToUpper(character),
            CharacterCasing.Lower => char.ToLower(character),
            _ => character,
        };
        ReplaceSelection(textBox, Synchronize(textBox, textBox.Text), character.ToString());
    }

    private static int IndexAt(TextBox textBox, EditState state, Size size, Point cell)
    {
        Rectangle area = GetTextArea(textBox, size);
        List<Line> lines = GetLines(textBox.Text, textBox.Multiline);

        Line line = lines[Math.Clamp(cell.Y - area.Y + state.ScrollY, 0, lines.Count - 1)];
        int alignment = AlignmentOffset(textBox, line, area.Width, state.ScrollX);
        int column = Math.Clamp(cell.X - area.X + state.ScrollX - alignment, 0, line.Length);
        return line.Start + column;
    }

    public override void HandleMouseDown(Control control, Size size, Point cell)
    {
        var textBox = (TextBox)control;
        EditState state = Synchronize(textBox, textBox.Text);
        state.Dragging = true;
        MoveCaret(textBox, state, IndexAt(textBox, state, size, cell), (Control.ModifierKeys & Keys.Shift) != 0);
    }

    public override void HandleMouseMove(Control control, Size size, Point cell)
    {
        var textBox = (TextBox)control;
        EditState state = Synchronize(textBox, textBox.Text);
        if (!state.Dragging || !textBox.Enabled) return;
        MoveCaret(textBox, state, IndexAt(textBox, state, size, cell), true);
    }

    public override void HandleMouseUp(Control control, Size size, Point cell)
    {
        HandleMouseMove(control, size, cell);
        s_states.GetOrCreateValue((TextBox)control).Dragging = false;
    }

    public override void HandleDoubleClick(Control control, Size size, Point cell, MouseEventArgs e)
    {
        var textBox = (TextBox)control;
        if (textBox.PasswordChar == '\0' && !textBox.UseSystemPasswordChar)
        {
            string text = textBox.Text;
            EditState state = Synchronize(textBox, text);
            int index = IndexAt(textBox, state, size, cell);
            if (index < text.Length && text[index] is not ('\r' or '\n'))
            {
                int start = index, end = index + 1, category = WordCategory(text[index]);
                while (start > 0 && text[start - 1] is not ('\r' or '\n') && WordCategory(text[start - 1]) == category) start--;
                while (end < text.Length && text[end] is not ('\r' or '\n') && WordCategory(text[end]) == category) end++;
                state.Anchor = start; state.Caret = end;
                ApplySelection(textBox, state);
            }
        }
        s_states.GetOrCreateValue(textBox).Dragging = false;
        base.HandleDoubleClick(control, size, cell, e);
    }

    public override void HandleWheel(Control control, int delta)
    {
        var textBox = (TextBox)control;
        if (!textBox.Multiline || delta == 0) return;
        EditState state = Synchronize(textBox, textBox.Text);
        ScrollTo(textBox, state.ScrollY - Math.Sign(delta) * 3, state.ScrollX);
    }

    /// <summary>The part of the control that shows text, inside the border or the brackets.</summary>
    private static Rectangle GetTextArea(TextBox textBox, Size size)
    {
        if (textBox.BorderStyle == BorderStyle.None || size.Width < 3)
        {
            return new Rectangle(Point.Empty, size);
        }

        return size.Height >= 3
            ? new Rectangle(1, 1, size.Width - 2, size.Height - 2)
            : new Rectangle(1, 0, size.Width - 2, size.Height);
    }

    private static int AlignmentOffset(TextBox textBox, Line line, int width, int scrollX)
    {
        int spare = Math.Max(0, width - Math.Max(0, line.Length - scrollX));
        return textBox.TextAlign switch
        {
            HorizontalAlignment.Right => spare,
            HorizontalAlignment.Center => spare / 2,
            _ => 0,
        };
    }

    /// <summary>
    /// Brings the presenter's caret in line with the control. If the application changed the
    /// selection or the text, the control wins.
    /// </summary>
    private static EditState Synchronize(TextBox textBox, string text)
    {
        EditState state = s_states.GetOrCreateValue(textBox);
        int start = Math.Clamp(textBox.SelectionStart, 0, text.Length);
        int length = Math.Clamp(textBox.SelectionLength, 0, text.Length - start);
        if (Math.Min(state.Caret, state.Anchor) != start || Math.Abs(state.Caret - state.Anchor) != length)
        {
            state.ManualScroll = false;
            state.Anchor = start;
            state.Caret = start + length;
        }

        return state;
    }

    private static void ApplySelection(TextBox textBox, EditState state) =>
        textBox.Select(Math.Min(state.Caret, state.Anchor), Math.Abs(state.Caret - state.Anchor));

    private static void MoveCaret(TextBox textBox, EditState state, int position, bool extendSelection, int? collapseTo = null)
    {
        state.ManualScroll = false;
        if (extendSelection)
        {
            state.Caret = position;
        }
        else
        {
            // Without Shift, an existing selection collapses to its edge instead of moving on.
            state.Caret = state.Caret != state.Anchor && collapseTo is { } edge ? edge : position;
            state.Anchor = state.Caret;
        }

        ApplySelection(textBox, state);
    }

    private static void ReplaceSelection(TextBox textBox, EditState state, string replacement)
    {
        if (textBox.ReadOnly)
        {
            return;
        }

        state.ManualScroll = false;

        string text = textBox.Text;
        int start = Math.Min(state.Caret, state.Anchor);
        int end = Math.Max(state.Caret, state.Anchor);
        if (start == end && replacement.Length == 0)
        {
            return;
        }

        int maxLength = textBox.MaxLength;
        if (maxLength > 0)
        {
            int room = maxLength - (text.Length - (end - start));
            if (replacement.Length > room)
            {
                if (room <= 0 && start == end)
                {
                    return;
                }

                replacement = replacement[..Math.Max(0, room)];
            }
        }

        state.Caret = state.Anchor = start + replacement.Length;

        // Setting Text raises TextChanged, exactly as typing into the native control does.
        textBox.Text = string.Concat(text.AsSpan(0, start), replacement, text.AsSpan(end));
        if (textBox.IsDisposed)
        {
            return;
        }

        int length = textBox.TextLength;
        state.Caret = state.Anchor = Math.Min(state.Caret, length);
        ApplySelection(textBox, state);
        textBox.Modified = true;
    }

    private static int Previous(string text, int index)
    {
        if (index <= 0)
        {
            return 0;
        }

        return index >= 2 && text[index - 1] == '\n' && text[index - 2] == '\r' ? index - 2 : index - 1;
    }

    private static int WordCategory(char character) => char.IsWhiteSpace(character) ? 0 : char.IsLetterOrDigit(character) || character == '_' ? 1 : 2;

    private static int PreviousWord(string text, int index)
    {
        while (index > 0 && char.IsWhiteSpace(text[index - 1])) index = Previous(text, index);
        if (index == 0) return 0;
        int category = WordCategory(text[index - 1]);
        while (index > 0 && WordCategory(text[index - 1]) == category) index = Previous(text, index);
        return index;
    }

    private static int NextWord(string text, int index)
    {
        if (index == text.Length) return index;
        int category = WordCategory(text[index]);
        while (index < text.Length && WordCategory(text[index]) == category) index = Next(text, index);
        while (index < text.Length && char.IsWhiteSpace(text[index])) index = Next(text, index);
        return index;
    }

    private static int Next(string text, int index)
    {
        if (index >= text.Length)
        {
            return text.Length;
        }

        return text[index] == '\r' && index + 1 < text.Length && text[index + 1] == '\n' ? index + 2 : index + 1;
    }

    private static List<Line> GetLines(string text, bool multiline)
    {
        var lines = new List<Line>();
        int start = 0;
        if (multiline)
        {
            for (int i = 0; i < text.Length; i++)
            {
                if (text[i] == '\n')
                {
                    int end = i > start && text[i - 1] == '\r' ? i - 1 : i;
                    lines.Add(new Line(start, end - start));
                    start = i + 1;
                }
            }
        }

        lines.Add(new Line(start, text.Length - start));
        return lines;
    }

    private static (int Line, int Column) Locate(List<Line> lines, int index)
    {
        int line = lines.Count - 1;
        while (line > 0 && lines[line].Start > index)
        {
            line--;
        }

        return (line, Math.Clamp(index - lines[line].Start, 0, lines[line].Length));
    }
}
