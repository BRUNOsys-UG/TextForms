using System.Drawing.Drawing2D;

namespace RetroForms;

internal sealed class BitmapDemo : UserControl
{
    private readonly PictureBox _picture;
    private readonly Label _info;

    public BitmapDemo()
    {
        var commands = new Panel { Dock = DockStyle.Top, Height = 40 };
        Button load = SampleButtons.Create("Bild laden...", new Point(8, 4), 112);
        load.Click += (_, _) => OpenImage(); commands.Controls.Add(load);
        Button test = SampleButtons.Create("Testbild", new Point(128, 4), 112);
        test.Click += (_, _) => SetImage(CreateTestImage()); commands.Controls.Add(test);
        var mode = new ComboBox { Name = "ImageMode", DropDownStyle = ComboBoxStyle.DropDownList, Bounds = new Rectangle(256, 4, 160, 28) };
        mode.Items.AddRange(["Proportional (Zoom)", "Strecken", "Zentrieren", "Originalgroesse"]);
        commands.Controls.Add(mode);
        _info = new Label { Name = "ImageInfo", Dock = DockStyle.Bottom, Height = 28, TextAlign = ContentAlignment.MiddleLeft };
        _picture = new PictureBox
        {
            Name = "BitmapPreview", Dock = DockStyle.Fill, SizeMode = PictureBoxSizeMode.Zoom,
            BorderStyle = BorderStyle.FixedSingle, BackColor = Color.FromArgb(32, 32, 40),
        };
        Controls.AddRange([_picture, _info, commands]);
        mode.SelectedIndexChanged += (_, _) => _picture.SizeMode = mode.SelectedIndex switch
        {
            1 => PictureBoxSizeMode.StretchImage, 2 => PictureBoxSizeMode.CenterImage,
            3 => PictureBoxSizeMode.Normal, _ => PictureBoxSizeMode.Zoom,
        };
        mode.SelectedIndex = 0;
        SetImage(CreateTestImage());
    }

    private void OpenImage()
    {
        using var dialog = new OpenFileDialog { Filter = "Bilder|*.png;*.jpg;*.jpeg;*.bmp;*.gif|Alle Dateien|*.*", Title = "Bild laden" };
        if (dialog.ShowDialog(FindForm()) != DialogResult.OK) return;
        try
        {
            using Image loaded = Image.FromFile(dialog.FileName);
            SetImage(new Bitmap(loaded)); // Own the copy; release the source file immediately.
        }
        catch (Exception error) when (error is IOException or ArgumentException or OutOfMemoryException or UnauthorizedAccessException)
        { MessageBox.Show(this, "Bild konnte nicht geladen werden: " + error.Message, "Bild laden"); }
    }

    private void SetImage(Image image)
    {
        Image? previous = _picture.Image; _picture.Image = image; previous?.Dispose();
        _info.Text = $"{image.Width} x {image.Height} Pixel | Kreis und Quadrat zum Pruefen der Proportionen";
    }

    internal static Bitmap CreateTestImage()
    {
        var bitmap = new Bitmap(320, 200);
        using Graphics graphics = Graphics.FromImage(bitmap);
        graphics.Clear(Color.Transparent);
        using (var gradient = new LinearGradientBrush(new Rectangle(0, 0, 320, 160), Color.RoyalBlue, Color.OrangeRed, 0f))
            graphics.FillRectangle(gradient, 0, 0, 320, 160);
        graphics.SmoothingMode = SmoothingMode.AntiAlias;
        using var white = new Pen(Color.White, 5);
        graphics.DrawEllipse(white, 28, 20, 116, 116);
        graphics.DrawRectangle(white, 178, 20, 116, 116);
        for (int index = 0; index < 8; index++)
        {
            using var brush = new SolidBrush(Color.FromArgb(40 + index * 30, Color.LimeGreen));
            graphics.FillRectangle(brush, index * 40, 168, 36, 28);
        }
        return bitmap;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) { Image? image = _picture.Image; _picture.Image = null; image?.Dispose(); }
        base.Dispose(disposing);
    }
}
