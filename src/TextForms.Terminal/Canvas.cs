using System.Drawing;

namespace TextForms.Terminal;

public enum BoxStyle
{
    Single,
    Double,

    /// <summary>Single line with rounded corners.</summary>
    Rounded,

    /// <summary>Heavy (bold) line.</summary>
    Heavy,
}

/// <summary>
/// A clipped, offset drawing surface on a <see cref="ScreenBuffer"/>.
/// Coordinates are local to the canvas; anything outside the clip is dropped.
/// </summary>
public readonly struct Canvas
{
    private readonly ScreenBuffer _buffer;

    public Canvas(ScreenBuffer buffer)
        : this(buffer, Point.Empty, buffer.Size, new Rectangle(Point.Empty, buffer.Size))
    {
    }

    private Canvas(ScreenBuffer buffer, Point origin, Size size, Rectangle clip)
    {
        _buffer = buffer;
        Origin = origin;
        Size = size;
        Clip = clip;
    }

    /// <summary>Screen position of the local point (0,0).</summary>
    public Point Origin { get; }

    public Size Size { get; }

    /// <summary>Clip rectangle in screen coordinates.</summary>
    public Rectangle Clip { get; }

    /// <summary>The whole canvas in local coordinates.</summary>
    public Rectangle Bounds => new(Point.Empty, Size);

    /// <summary>Creates a canvas for a sub-rectangle given in local coordinates.</summary>
    public Canvas Slice(Rectangle local)
    {
        var absolute = new Rectangle(Origin.X + local.X, Origin.Y + local.Y, local.Width, local.Height);
        return new Canvas(_buffer, absolute.Location, absolute.Size, Rectangle.Intersect(Clip, absolute));
    }

    public Point ToScreen(Point local) => new(Origin.X + local.X, Origin.Y + local.Y);

    /// <summary>Whether a local point survives clipping.</summary>
    public bool IsVisible(Point local) => Clip.Contains(ToScreen(local));

    public void Set(int x, int y, char character, CellStyle style)
    {
        int screenX = Origin.X + x;
        int screenY = Origin.Y + y;
        if (Clip.Contains(screenX, screenY))
        {
            _buffer.Set(screenX, screenY, new Cell(character, style));
        }
    }

    public void Fill(char character, CellStyle style) => Fill(Bounds, character, style);

    public void Fill(Rectangle local, char character, CellStyle style)
    {
        var area = Rectangle.Intersect(
            Clip,
            new Rectangle(Origin.X + local.X, Origin.Y + local.Y, local.Width, local.Height));
        var cell = new Cell(character, style);
        for (int y = area.Top; y < area.Bottom; y++)
        {
            for (int x = area.Left; x < area.Right; x++)
            {
                _buffer.Set(x, y, cell);
            }
        }
    }

    public void DrawText(int x, int y, ReadOnlySpan<char> text, CellStyle style)
    {
        for (int i = 0; i < text.Length; i++)
        {
            Set(x + i, y, text[i], style);
        }
    }

    public void DrawBox(Rectangle local, BoxStyle box, CellStyle style) => DrawBox(local, box, style, style);

    /// <summary>
    /// Draws a box whose top and left edges use one style and whose bottom and right edges use
    /// another. With a dark and a light color this gives the raised or sunken look of text-mode
    /// "3D" controls.
    /// </summary>
    public void DrawBox(Rectangle local, BoxStyle box, CellStyle topLeft, CellStyle bottomRight)
    {
        if (local.Width < 2 || local.Height < 2)
        {
            return;
        }

        (char horizontal, char vertical, char cornerTopLeft, char cornerTopRight, char cornerBottomLeft, char cornerBottomRight) =
            GetBoxCharacters(box);

        int right = local.Right - 1;
        int bottom = local.Bottom - 1;
        for (int x = local.Left + 1; x < right; x++)
        {
            Set(x, local.Top, horizontal, topLeft);
            Set(x, bottom, horizontal, bottomRight);
        }

        for (int y = local.Top + 1; y < bottom; y++)
        {
            Set(local.Left, y, vertical, topLeft);
            Set(right, y, vertical, bottomRight);
        }

        Set(local.Left, local.Top, cornerTopLeft, topLeft);
        Set(local.Left, bottom, cornerBottomLeft, topLeft);
        Set(right, local.Top, cornerTopRight, bottomRight);
        Set(right, bottom, cornerBottomRight, bottomRight);
    }

    /// <summary>
    /// Darkens an area without erasing it: the characters stay, only their style changes.
    /// Used for the shadow that a window casts on whatever is behind it.
    /// </summary>
    public void Shade(Rectangle local, CellStyle style)
    {
        var area = Rectangle.Intersect(
            Clip,
            new Rectangle(Origin.X + local.X, Origin.Y + local.Y, local.Width, local.Height));
        for (int y = area.Top; y < area.Bottom; y++)
        {
            for (int x = area.Left; x < area.Right; x++)
            {
                _buffer.Set(x, y, new Cell(_buffer[x, y].Character, style));
            }
        }
    }

    /// <summary>Horizontal, vertical, top-left, top-right, bottom-left, bottom-right.</summary>
    public static (char Horizontal, char Vertical, char TopLeft, char TopRight, char BottomLeft, char BottomRight)
        GetBoxCharacters(BoxStyle box) => box switch
        {
            BoxStyle.Double => ('═', '║', '╔', '╗', '╚', '╝'),
            BoxStyle.Rounded => ('─', '│', '╭', '╮', '╰', '╯'),
            BoxStyle.Heavy => ('━', '┃', '┏', '┓', '┗', '┛'),
            _ => ('─', '│', '┌', '┐', '└', '┘'),
        };
}
