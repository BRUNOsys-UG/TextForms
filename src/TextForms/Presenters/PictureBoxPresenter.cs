using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using TextForms.Terminal;

namespace TextForms.Presenters;

internal sealed class PictureBoxPresenter(bool showPlaceholder, Func<float> cellAspectRatio) : ControlPresenter
{
    private sealed class Cache
    {
        public Image? Image;
        public Size Size;
        public PictureBoxSizeMode Mode;
        public float Aspect, PixelWidth;
        public Color Background;
        public Cell[]? Cells;
        public int Generation;
        internal int Conversions;
    }
    private sealed class Revision { public int Value; }
    private static readonly ConditionalWeakTable<object, Cache> s_cache = new();
    private static readonly ConditionalWeakTable<Control, Revision> s_revisions = new();
    internal static void Invalidate(PictureBox picture) { if (s_cache.TryGetValue(picture, out Cache? cache)) cache.Cells = null; }
    internal static void InvalidateGrid(DataGridView grid) => s_revisions.GetOrCreateValue(grid).Value++;
    internal static int ConversionCount(PictureBox picture) => s_cache.TryGetValue(picture, out Cache? cache) ? cache.Conversions : 0;

    public override void Paint(Control control, Canvas canvas, PaintContext context)
    {
        var picture = (PictureBox)control;
        CellStyle style = context.StyleOf(picture);
        canvas.Fill(' ', style);
        if (picture.Image is not { } image)
        {
            if (showPlaceholder) new PlaceholderPresenter().Paint(control, canvas, context);
            return;
        }
        int border = picture.BorderStyle == BorderStyle.None ? 0 : 1;
        if (border != 0) context.DrawFrame(canvas, canvas.Bounds, context.Glyphs.FieldBorder, style, false);
        Padding padding = picture.Padding;
        int left = border + context.Metrics.ToColumns(padding.Left), top = border + context.Metrics.ToRows(padding.Top);
        var area = new Rectangle(left, top,
            Math.Max(0, canvas.Size.Width - left - border - context.Metrics.ToColumns(padding.Right)),
            Math.Max(0, canvas.Size.Height - top - border - context.Metrics.ToRows(padding.Bottom)));
        if (area.Width == 0 || area.Height == 0) return;
        Canvas target = canvas.Slice(area);
        float aspect = cellAspectRatio();
        PaintImage(picture, picture, image, target, picture.SizeMode, aspect, context.Metrics.CellWidth, style.Background);
        context.PaintChildren(control, canvas);
    }

    internal static void PaintImage(object key, Control owner, Image image, Canvas target, PictureBoxSizeMode mode, float aspect, float pixelWidth, TerminalColor backgroundColor, int revision = 0)
    {
        Color background = Resolve(backgroundColor, owner.BackColor);
        int generation = revision + (owner is DataGridView grid ? s_revisions.GetOrCreateValue(grid).Value : 0);
        Cache cache = s_cache.GetOrCreateValue(key);
        if (cache.Cells is null || !ReferenceEquals(cache.Image, image) || cache.Size != target.Size
            || cache.Mode != mode || cache.Aspect != aspect || cache.PixelWidth != pixelWidth || cache.Background != background || cache.Generation != generation)
        {
            cache.Cells = Rasterize(image, target.Size, mode, aspect, pixelWidth, background);
            cache.Image = image; cache.Size = target.Size; cache.Mode = mode;
            cache.Aspect = aspect; cache.PixelWidth = pixelWidth; cache.Background = background; cache.Generation = generation;
            cache.Conversions++;
        }
        for (int y = 0; y < target.Size.Height; y++)
            for (int x = 0; x < target.Size.Width; x++)
            {
                Cell cell = cache.Cells[y * target.Size.Width + x];
                target.Set(x, y, cell.Character, cell.Style);
            }
    }

    private static Color Resolve(TerminalColor color, Color fallback)
    {
        if (color.Kind == TerminalColorKind.Ansi16) color = TerminalColor.Vga(color.AnsiIndex);
        return color.Kind == TerminalColorKind.Rgb ? Color.FromArgb(color.R, color.G, color.B)
            : Color.FromArgb(fallback.R, fallback.G, fallback.B);
    }

    internal static RectangleF ImageRectangle(Size source, Size cells, PictureBoxSizeMode mode, float aspect, float pixelWidth)
    {
        float width = cells.Width, height = cells.Height * 2;
        if (mode == PictureBoxSizeMode.StretchImage) return new RectangleF(0, 0, width, height);
        float scale = mode == PictureBoxSizeMode.Zoom
            ? Math.Min(cells.Width * aspect / source.Width, (float)cells.Height / source.Height)
            : aspect / pixelWidth;
        float imageWidth = source.Width * scale / aspect, imageHeight = source.Height * scale * 2;
        bool center = mode is PictureBoxSizeMode.Zoom or PictureBoxSizeMode.CenterImage;
        return new RectangleF(center ? (width - imageWidth) / 2 : 0, center ? (height - imageHeight) / 2 : 0, imageWidth, imageHeight);
    }

    private static Cell[] Rasterize(Image image, Size cells, PictureBoxSizeMode mode, float aspect, float pixelWidth, Color background)
    {
        int height = checked(cells.Height * 2);
        using var bitmap = new Bitmap(cells.Width, height, PixelFormat.Format32bppArgb);
        using (Graphics graphics = Graphics.FromImage(bitmap))
        using (var attributes = new ImageAttributes())
        {
            graphics.Clear(background);
            graphics.CompositingMode = CompositingMode.SourceOver;
            graphics.CompositingQuality = CompositingQuality.HighQuality;
            graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
            graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
            attributes.SetWrapMode(WrapMode.TileFlipXY);
            RectangleF rectangle = ImageRectangle(image.Size, cells, mode, aspect, pixelWidth);
            PointF[] points = [rectangle.Location, new(rectangle.Right, rectangle.Top), new(rectangle.Left, rectangle.Bottom)];
            graphics.DrawImage(image, points, new RectangleF(0, 0, image.Width, image.Height), GraphicsUnit.Pixel, attributes);
        }
        BitmapData data = bitmap.LockBits(new Rectangle(0, 0, bitmap.Width, bitmap.Height), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
        var result = new Cell[checked(cells.Width * cells.Height)];
        try
        {
            var top = new int[cells.Width]; var bottom = new int[cells.Width];
            for (int row = 0; row < cells.Height; row++)
            {
                Marshal.Copy(IntPtr.Add(data.Scan0, row * 2 * data.Stride), top, 0, top.Length);
                Marshal.Copy(IntPtr.Add(data.Scan0, (row * 2 + 1) * data.Stride), bottom, 0, bottom.Length);
                for (int column = 0; column < cells.Width; column++)
                {
                    Color upper = Color.FromArgb(top[column]), lower = Color.FromArgb(bottom[column]);
                    var style = new CellStyle(TerminalColor.Rgb(upper.R, upper.G, upper.B), TerminalColor.Rgb(lower.R, lower.G, lower.B));
                    result[row * cells.Width + column] = new Cell('▀', style);
                }
            }
        }
        finally { bitmap.UnlockBits(data); }
        return result;
    }
}
