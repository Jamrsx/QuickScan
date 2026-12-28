using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace QuickScan.Core;

public static class BlackAndWhite
{
    /// <summary>The same as the scanner's own setting.</summary>
    const int Threshold = 128;

    /// <param name="gray">8 bits per pixel.</param>
    public static BitmapSource From(BitmapSource gray)
    {
        var (width, height) = (gray.PixelWidth, gray.PixelHeight);
        var shades = new byte[width];
        var stride = (width + 7) / 8;
        var bits = new byte[stride * height];
        for (var y = 0; y < height; y++)
        {
            gray.CopyPixels(new System.Windows.Int32Rect(0, y, width, 1), shades, width, 0);
            for (var x = 0; x < width; x++)
                if (shades[x] >= Threshold) bits[y * stride + x / 8] |= (byte)(128 >> x % 8);
        }
        return BitmapSource.Create(width, height, gray.DpiX, gray.DpiY, PixelFormats.BlackWhite, null, bits, stride);
    }
}
