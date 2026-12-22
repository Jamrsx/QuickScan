using System.Windows.Media.Imaging;
using PdfSharp.Pdf.IO;
using QuickScan.Core;

namespace QuickScan.Tests;

public class DocumentWriterTests
{
    static BitmapFrame[] Frames(string path)
    {
        using var stream = File.OpenRead(path);
        return BitmapDecoder.Create(stream, BitmapCreateOptions.None, BitmapCacheOption.OnLoad).Frames.ToArray();
    }

    [Fact]
    public void Pdf_HoldsAllPagesAtPaperSize()
    {
        using var folder = new TestFolder();
        var files = DocumentWriter.Write(folder.Pages(3, 2481, 3507, 300), folder.Path, "lrv", FileType.Pdf);
        Assert.Equal([folder.File("lrv.pdf")], files);
        using var pdf = PdfReader.Open(files[0], PdfDocumentOpenMode.Import);
        Assert.Equal(3, pdf.PageCount);
        Assert.InRange(pdf.Pages[0].Width.Point, 594, 596);
        Assert.InRange(pdf.Pages[0].Height.Point, 841, 843);
    }

    [Fact]
    public void Tiff_HoldsAllPages()
    {
        using var folder = new TestFolder();
        var files = DocumentWriter.Write(folder.Pages(3), folder.Path, "lrv", FileType.Tiff);
        Assert.Equal(3, Frames(Assert.Single(files)).Length);
    }

    [Theory]
    [InlineData(FileType.Jpeg, "jpg")]
    [InlineData(FileType.Png, "png")]
    public void Images_GetOneFilePerPageWithScanDpi(FileType type, string extension)
    {
        using var folder = new TestFolder();
        var files = DocumentWriter.Write(folder.Pages(3, dpi: 300), folder.Path, "lrv", type);
        Assert.Equal(new[] { "lrv", "lrv_p2", "lrv_p3" }.Select(n => folder.File($"{n}.{extension}")), files);
        Assert.All(files, f => Assert.InRange(Frames(f)[0].DpiX, 299, 301));
    }

    [Theory]
    [InlineData(FileType.Pdf)]
    [InlineData(FileType.Jpeg)]
    [InlineData(FileType.Png)]
    [InlineData(FileType.Tiff)]
    public void BlackAndWhitePages_CanBeWritten(FileType type)
    {
        using var folder = new TestFolder();
        var files = DocumentWriter.Write(folder.Pages(1, blackAndWhite: true), folder.Path, "bw", type);
        Assert.True(new FileInfo(Assert.Single(files)).Length > 0);
    }

    [Fact]
    public void Pdf_StoresJpegPagesWithoutRecompressing()
    {
        using var folder = new TestFolder();
        var jpeg = DocumentWriter.Write(folder.Pages(1, 800, 1100), folder.Path, "page", FileType.Jpeg)[0];
        var pdf = DocumentWriter.Write([new ScannedPage(jpeg, 100)], folder.Path, "doc", FileType.Pdf)[0];
        var pdfBytes = File.ReadAllBytes(pdf);
        Assert.True(pdfBytes.AsSpan().IndexOf(File.ReadAllBytes(jpeg)) >= 0);
    }
}
