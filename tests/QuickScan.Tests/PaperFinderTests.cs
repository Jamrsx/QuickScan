using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using QuickScan.Core;

namespace QuickScan.Tests;

public class PaperFinderTests
{
    const int Dpi = 100;

    /// <summary>What the scanner sends for the largest area: exact white, with paper that is a little darker.</summary>
    static BitmapSource Scan(PixelFormat format, Int32Rect paper, byte shade = 254, int width = 850, int height = 1400)
    {
        var bytes = format.BitsPerPixel / 8;
        var pixels = new byte[width * bytes * height];
        Array.Fill(pixels, (byte)255);
        for (var y = paper.Y; y < paper.Y + paper.Height; y++) Array.Fill(pixels, shade, (y * width + paper.X) * bytes, paper.Width * bytes);
        return BitmapSource.Create(width, height, Dpi, Dpi, format, null, pixels, width * bytes);
    }

    [Theory]
    [InlineData(8, 0, 834, 1296, 850, 1300)]  // measured on the ADS-1100W with 8.5 x 13 inch paper
    [InlineData(19, 2, 812, 1163, 827, 1169)] // A4
    [InlineData(8, 0, 834, 1098, 850, 1100)]  // Letter
    [InlineData(8, 0, 834, 1400, 850, 1400)]  // Legal
    public void KnownPaper_GetsItsExactSize(int x, int y, int width, int height, int paperWidth, int paperHeight)
    {
        var found = PaperFinder.Find(Scan(PixelFormats.Bgr24, new(x, y, width, height)), Dpi);
        Assert.Equal((paperWidth, paperHeight), (found.Width, found.Height));
        Assert.True(found.X <= x && found.Y <= y && found.X + found.Width >= x + width && found.Y + found.Height >= y + height);
        Assert.True(found.X >= 0 && found.X + found.Width <= 850 && found.Y + found.Height <= 1400);
    }

    [Fact]
    public void OtherPaper_KeepsItsOwnSize()
    {
        var receipt = new Int32Rect(275, 0, 300, 640);
        Assert.Equal(receipt, PaperFinder.Find(Scan(PixelFormats.Gray8, receipt), Dpi));
    }

    [Fact]
    public void CrookedPaper_IsNeverCut()
    {
        var paper = new Int32Rect(0, 0, 850, 1310);
        Assert.Equal(paper, PaperFinder.Find(Scan(PixelFormats.Bgr24, paper), Dpi));
    }

    [Fact]
    public void NothingFound_KeepsTheWholeScan() =>
        Assert.Equal(new Int32Rect(0, 0, 850, 1400), PaperFinder.Find(Scan(PixelFormats.Gray8, new(0, 0, 0, 0)), Dpi));

    [Fact]
    public void BlackAndWhite_SplitsAtTheMiddle()
    {
        var gray = BitmapSource.Create(10, 1, Dpi, Dpi, PixelFormats.Gray8, null, new byte[] { 0, 127, 128, 255, 0, 0, 0, 0, 0, 200 }, 10);
        var bits = new byte[2];
        BlackAndWhite.From(gray).CopyPixels(bits, 2, 0);
        Assert.Equal([0b0011_0000, 0b0100_0000], bits);
    }
}
