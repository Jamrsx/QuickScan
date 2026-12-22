using System.Windows.Media;
using System.Windows.Media.Imaging;
using QuickScan.Core;

namespace QuickScan.Tests;

/// <summary>A temporary folder that is deleted after the test.</summary>
public sealed class TestFolder : IDisposable
{
    public string Path { get; } = Directory.CreateTempSubdirectory("quickscan-test-").FullName;
    public string File(string name) => System.IO.Path.Combine(Path, name);
    public void Touch(params string[] names) { foreach (var n in names) System.IO.File.WriteAllText(File(n), "old " + n); }
    public string[] Names() => Directory.GetFileSystemEntries(Path).Select(p => System.IO.Path.GetFileName(p)!).Order(StringComparer.Ordinal).ToArray();
    public void Dispose() => Directory.Delete(Path, true);

    public ScannedPage[] Pages(int count, int width = 80, int height = 110, int dpi = 100, bool blackAndWhite = false)
    {
        var folder = Directory.CreateDirectory(File("pages-" + Guid.NewGuid())).FullName;
        return Enumerable.Range(1, count).Select(i =>
        {
            var format = blackAndWhite ? PixelFormats.BlackWhite : PixelFormats.Bgr24;
            var stride = (width * format.BitsPerPixel + 7) / 8;
            var pixels = Enumerable.Repeat((byte)(i * 40), stride * height).ToArray();
            var encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(BitmapSource.Create(width, height, 96, 96, format, null, pixels, stride)));
            var path = System.IO.Path.Combine(folder, $"{i}.png");
            using var stream = System.IO.File.Create(path);
            encoder.Save(stream);
            return new ScannedPage(path, dpi);
        }).ToArray();
    }
}
