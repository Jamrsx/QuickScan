using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace QuickScan.Core;

/// <summary>
/// Finds the paper in a scan of the scanner's largest area. The driver fills everything outside the paper with exact
/// white, and paper is always slightly darker somewhere along its edges. See docs/scanner-findings.md.
/// </summary>
public static class PaperFinder
{
    const double Tolerance = 0.25;
    /// <summary>The feeder can stretch a page: A4 has come out 0.17 and 0.37 inch too long.</summary>
    const double MostStretchLong = 0.4, MostStretchWide = 0.15;

    static readonly (double Width, double Height)[] KnownSizes =
        [(8.27, 11.69), (8.5, 11), (8.5, 13), (8.5, 14), (5.83, 8.27), (8.27, 5.83), (5.5, 8.5), (8.5, 5.5)];

    /// <summary>
    /// The page without the area around it. A page that is slightly larger than a known size is shrunk to that size,
    /// because cutting off the extra could cut off text.
    /// </summary>
    /// <param name="scan">Color or grayscale, 8 bits per channel.</param>
    public static BitmapSource Trim(BitmapSource scan, int dpi)
    {
        var found = Find(scan, dpi);
        var page = new CroppedBitmap(scan, found);
        if (Pixels(dpi, scan).Contains((found.Width, found.Height))) return page;
        var sizes = Pixels(dpi, scan).Where(s =>
                Math.Abs(found.Width - s.Width) <= (found.Width > s.Width ? MostStretchWide : Tolerance) * dpi
                && found.Height > s.Height && found.Height - s.Height <= MostStretchLong * dpi)
            .OrderBy(s => found.Height - s.Height).ToList();
        if (sizes.Count == 0) return page;
        var shrunk = new TransformedBitmap(page, new ScaleTransform((double)sizes[0].Width / found.Width, (double)sizes[0].Height / found.Height));
        return shrunk.Format == scan.Format ? shrunk : new FormatConvertedBitmap(shrunk, scan.Format, null, 0);
    }

    static IEnumerable<(int Width, int Height)> Pixels(int dpi, BitmapSource scan) => KnownSizes.Select(s =>
        (Math.Min((int)Math.Round(s.Width * dpi), scan.PixelWidth), Math.Min((int)Math.Round(s.Height * dpi), scan.PixelHeight)));

    /// <param name="scan">Color or grayscale, 8 bits per channel.</param>
    public static Int32Rect Find(BitmapSource scan, int dpi)
    {
        var (width, height) = (scan.PixelWidth, scan.PixelHeight);
        var bytes = scan.Format.BitsPerPixel / 8;
        var row = new byte[width * bytes];
        int left = width, right = -1, top = -1, bottom = -1;
        for (var y = 0; y < height; y++)
        {
            scan.CopyPixels(new Int32Rect(0, y, width, 1), row, row.Length, 0);
            var first = row.AsSpan().IndexOfAnyExcept((byte)255);
            if (first < 0) continue;
            left = Math.Min(left, first / bytes);
            right = Math.Max(right, row.AsSpan().LastIndexOfAnyExcept((byte)255) / bytes);
            if (top < 0) top = y;
            bottom = y;
        }
        if (top < 0) return new Int32Rect(0, 0, width, height);
        var found = new Int32Rect(left, top, right - left + 1, bottom - top + 1);
        return KnownSize(found, scan, dpi) ?? found;
    }

    /// <summary>The scanner leaves out a thin edge, so paper looks a little smaller than it is. Never picks a size that would cut the paper.</summary>
    static Int32Rect? KnownSize(Int32Rect found, BitmapSource scan, int dpi)
    {
        var fits = Pixels(dpi, scan)
            .Where(s => s.Width >= found.Width && s.Height >= found.Height
                && s.Width - found.Width <= Tolerance * dpi && s.Height - found.Height <= Tolerance * dpi)
            .OrderBy(s => s.Width - found.Width + s.Height - found.Height)
            .ToList();
        if (fits.Count == 0) return null;
        var size = fits[0];
        var x = Math.Clamp(found.X - (size.Width - found.Width) / 2, 0, scan.PixelWidth - size.Width);
        return new Int32Rect(x, Math.Min(found.Y, scan.PixelHeight - size.Height), size.Width, size.Height);
    }
}
