using System.Windows;
using System.Windows.Media.Imaging;

namespace QuickScan.Core;

/// <summary>
/// Finds the paper in a scan of the scanner's largest area. The driver fills everything outside the paper with exact
/// white, and paper is always slightly darker somewhere along its edges. See docs/scanner-findings.md.
/// </summary>
public static class PaperFinder
{
    const double Tolerance = 0.25;

    static readonly (double Width, double Height)[] KnownSizes =
        [(8.27, 11.69), (8.5, 11), (8.5, 13), (8.5, 14), (5.83, 8.27), (8.27, 5.83), (5.5, 8.5), (8.5, 5.5)];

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
        return KnownSize(found, width, height, dpi) ?? found;
    }

    /// <summary>The scanner leaves out a thin edge, so paper looks a little smaller than it is. Never picks a size that would cut the paper.</summary>
    static Int32Rect? KnownSize(Int32Rect found, int width, int height, int dpi)
    {
        var fits = KnownSizes
            .Select(s => (Width: Math.Min((int)Math.Round(s.Width * dpi), width), Height: Math.Min((int)Math.Round(s.Height * dpi), height)))
            .Where(s => s.Width >= found.Width && s.Height >= found.Height
                && s.Width - found.Width <= Tolerance * dpi && s.Height - found.Height <= Tolerance * dpi)
            .OrderBy(s => s.Width - found.Width + s.Height - found.Height)
            .ToList();
        if (fits.Count == 0) return null;
        var size = fits[0];
        var x = Math.Clamp(found.X - (size.Width - found.Width) / 2, 0, width - size.Width);
        return new Int32Rect(x, Math.Min(found.Y, height - size.Height), size.Width, size.Height);
    }
}
