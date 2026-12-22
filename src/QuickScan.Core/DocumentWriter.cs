using System.Windows.Media;
using System.Windows.Media.Imaging;
using PdfSharp.Drawing;
using PdfSharp.Pdf;

namespace QuickScan.Core;

/// <summary>Turns page images into the file or files of one document.</summary>
public static class DocumentWriter
{
    const int JpegQuality = 90;

    public static IReadOnlyList<string> Write(IReadOnlyList<ScannedPage> pages, string folder, string baseName, FileType type)
    {
        if (pages.Count == 0) throw new ArgumentException("A document needs at least one page.", nameof(pages));
        if (type is FileType.Jpeg or FileType.Png)
        {
            return pages.Select((page, i) =>
            {
                var path = FileNamer.PagePath(folder, baseName, type, i + 1);
                WriteImage(page, path, type);
                return path;
            }).ToList();
        }

        var file = FileNamer.PagePath(folder, baseName, type, 1);
        if (type == FileType.Pdf) WritePdf(pages, file);
        else WriteTiff(pages, file);
        return [file];
    }

    static void WritePdf(IReadOnlyList<ScannedPage> pages, string file)
    {
        using var document = new PdfDocument();
        foreach (var source in pages)
        {
            using var stream = OpenForPdf(source);
            using var image = XImage.FromStream(stream);
            var page = document.AddPage();
            page.Width = XUnit.FromInch((double)image.PixelWidth / source.Dpi);
            page.Height = XUnit.FromInch((double)image.PixelHeight / source.Dpi);
            using var graphics = XGraphics.FromPdfPage(page);
            graphics.DrawImage(image, 0, 0, page.Width.Point, page.Height.Point);
        }
        document.Save(file);
    }

    static Stream OpenForPdf(ScannedPage page)
    {
        if (Path.GetExtension(page.ImagePath).Equals(".jpg", StringComparison.OrdinalIgnoreCase)) return File.OpenRead(page.ImagePath);
        // PDFsharp can't read one-bit PNG files, but it reads the same image as a bitmap.
        var encoder = new BmpBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(Load(page)));
        var stream = new MemoryStream();
        encoder.Save(stream);
        stream.Position = 0;
        return stream;
    }

    static void WriteTiff(IReadOnlyList<ScannedPage> pages, string file)
    {
        var encoder = new TiffBitmapEncoder { Compression = TiffCompressOption.Zip };
        foreach (var page in pages) encoder.Frames.Add(BitmapFrame.Create(WithDpi(Load(page), page.Dpi)));
        Save(encoder, file);
    }

    static void WriteImage(ScannedPage page, string file, FileType type)
    {
        var image = Load(page);
        var sameType = Path.GetExtension(page.ImagePath).Equals(Path.GetExtension(file), StringComparison.OrdinalIgnoreCase);
        if (sameType && Math.Abs(image.DpiX - page.Dpi) < 1)
        {
            File.Copy(page.ImagePath, file);
            return;
        }
        BitmapEncoder encoder = type == FileType.Jpeg ? new JpegBitmapEncoder { QualityLevel = JpegQuality } : new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(WithDpi(image, page.Dpi)));
        Save(encoder, file);
    }

    static BitmapSource Load(ScannedPage page)
    {
        using var stream = File.OpenRead(page.ImagePath);
        return BitmapFrame.Create(stream, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad);
    }

    static BitmapSource WithDpi(BitmapSource image, int dpi)
    {
        var stride = (image.PixelWidth * image.Format.BitsPerPixel + 7) / 8;
        var pixels = new byte[stride * image.PixelHeight];
        image.CopyPixels(pixels, stride, 0);
        return BitmapSource.Create(image.PixelWidth, image.PixelHeight, dpi, dpi, image.Format, image.Palette, pixels, stride);
    }

    static void Save(BitmapEncoder encoder, string file)
    {
        using var stream = File.Create(file);
        encoder.Save(stream);
    }
}
