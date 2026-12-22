using PdfSharp.Pdf.IO;
using QuickScan.Core;

namespace QuickScan.Tests;

public sealed class DocumentSaverTests : IDisposable
{
    readonly TestFolder target = new(), work = new();
    readonly DocumentSaver saver = new();
    public void Dispose() { target.Dispose(); work.Dispose(); }

    SaveRequest Request(int pages, FileType type, ExistsAction onExists, string? folder = null) =>
        new(work.Pages(pages), folder ?? target.Path, "lrv", type, onExists);

    [Fact]
    public void Replace_OverwritesOldPdf()
    {
        target.Touch("lrv.pdf");
        saver.Save(Request(2, FileType.Pdf, ExistsAction.Replace));
        Assert.Equal(["lrv.pdf"], target.Names());
        using var pdf = PdfReader.Open(target.File("lrv.pdf"), PdfDocumentOpenMode.Import);
        Assert.Equal(2, pdf.PageCount);
    }

    [Fact]
    public void Replace_ShorterJpegScan_RemovesLeftoverPages()
    {
        target.Touch("lrv.jpg", "lrv_p2.jpg", "lrv_p3.jpg");
        saver.Save(Request(1, FileType.Jpeg, ExistsAction.Replace));
        Assert.Equal(["lrv.jpg"], target.Names());
    }

    [Fact]
    public void Replace_LeavesOtherTypesAlone()
    {
        target.Touch("lrv.jpg");
        saver.Save(Request(1, FileType.Pdf, ExistsAction.Replace));
        Assert.Equal("old lrv.jpg", File.ReadAllText(target.File("lrv.jpg")));
    }

    [Fact]
    public void KeepBoth_LeavesOldFileUnchanged()
    {
        target.Touch("lrv.pdf");
        var result = saver.Save(Request(1, FileType.Pdf, ExistsAction.KeepBoth));
        Assert.Equal([target.File("lrv_1.pdf")], result.Files);
        Assert.Equal("old lrv.pdf", File.ReadAllText(target.File("lrv.pdf")));
        Assert.Equal(["lrv.pdf", "lrv_1.pdf"], target.Names());
    }

    [Fact]
    public void Replace_WhenOldFileIsOpen_ThrowsAndKeepsOldFiles()
    {
        target.Touch("lrv.jpg", "lrv_p2.jpg", "lrv_p3.jpg");
        using (File.Open(target.File("lrv_p2.jpg"), FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            var error = Assert.Throws<TargetInUseException>(() => saver.Save(Request(1, FileType.Jpeg, ExistsAction.Replace)));
            Assert.Equal(target.File("lrv_p2.jpg"), error.File);
        }
        Assert.Equal(["lrv.jpg", "lrv_p2.jpg", "lrv_p3.jpg"], target.Names());
        Assert.All(target.Names(), n => Assert.Equal("old " + n, File.ReadAllText(target.File(n))));
    }

    [Fact]
    public void Save_CreatesMissingFolder()
    {
        saver.Save(Request(1, FileType.Pdf, ExistsAction.Replace, target.File(@"new\deeper")));
        Assert.True(File.Exists(target.File(@"new\deeper\lrv.pdf")));
    }

    [Fact]
    public void Save_WhenDriveIsMissing_ThrowsFolderUnavailable()
    {
        var letter = "ZYXWVUT".First(c => !Directory.Exists($@"{c}:\"));
        var request = Request(1, FileType.Pdf, ExistsAction.Replace, $@"{letter}:\scans");
        Assert.Throws<FolderUnavailableException>(() => saver.Save(request));
        Assert.True(File.Exists(request.Pages[0].ImagePath));
    }

    [Fact]
    public void Save_WhenPageIsUnreadable_KeepsOldFileAndLeavesNoTemporaryFiles()
    {
        target.Touch("lrv.pdf");
        var request = new SaveRequest([new ScannedPage(work.File("missing.png"), 100)], target.Path, "lrv", FileType.Pdf, ExistsAction.Replace);
        Assert.ThrowsAny<Exception>(() => saver.Save(request));
        Assert.Equal(["lrv.pdf"], target.Names());
        Assert.Equal("old lrv.pdf", File.ReadAllText(target.File("lrv.pdf")));
    }
}
