using System.Drawing;
using System.Text;

namespace TextForms.Terminal;

/// <summary>
/// The virtual screen: a grid of character cells that everything is painted into
/// before the renderer sends the differences to the terminal.
/// </summary>
public sealed class ScreenBuffer
{
    private Cell[] _cells;

    public ScreenBuffer(int width, int height)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(width);
        ArgumentOutOfRangeException.ThrowIfNegative(height);
        Width = width;
        Height = height;
        _cells = new Cell[width * height];
        Clear(Cell.Blank);
    }

    public int Width { get; private set; }
    public int Height { get; private set; }
    public Size Size => new(Width, Height);

    /// <summary>Reads a cell. Positions outside the buffer read as blank.</summary>
    public Cell this[int x, int y] =>
        (uint)x < (uint)Width && (uint)y < (uint)Height ? _cells[y * Width + x] : Cell.Blank;

    /// <summary>Writes a cell. Positions outside the buffer are ignored.</summary>
    public void Set(int x, int y, Cell cell)
    {
        if ((uint)x < (uint)Width && (uint)y < (uint)Height)
        {
            _cells[y * Width + x] = cell;
        }
    }

    public void Clear(Cell cell) => Array.Fill(_cells, cell);

    /// <summary>Changes the size and clears the content.</summary>
    public void Resize(int width, int height)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(width);
        ArgumentOutOfRangeException.ThrowIfNegative(height);
        Width = width;
        Height = height;
        _cells = new Cell[width * height];
        Clear(Cell.Blank);
    }

    /// <summary>The characters of one row, without styles.</summary>
    public string GetLine(int y)
    {
        if ((uint)y >= (uint)Height)
        {
            return string.Empty;
        }

        return string.Create(Width, (Cells: _cells, Offset: y * Width), static (span, state) =>
        {
            for (int i = 0; i < span.Length; i++)
            {
                span[i] = state.Cells[state.Offset + i].Character;
            }
        });
    }

    /// <summary>Finds the first occurrence of <paramref name="text"/> within a single row.</summary>
    public Point? Find(string text)
    {
        for (int y = 0; y < Height; y++)
        {
            int x = GetLine(y).IndexOf(text, StringComparison.Ordinal);
            if (x >= 0)
            {
                return new Point(x, y);
            }
        }

        return null;
    }

    /// <summary>All rows as plain text, one line per row.</summary>
    public override string ToString()
    {
        var builder = new StringBuilder((Width + 1) * Height);
        for (int y = 0; y < Height; y++)
        {
            builder.Append(GetLine(y)).Append('\n');
        }

        return builder.ToString();
    }
}
