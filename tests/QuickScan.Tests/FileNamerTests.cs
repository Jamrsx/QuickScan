using QuickScan.Core;

namespace QuickScan.Tests;

public class FileNamerTests
{
    static readonly DateOnly Date = new(2026, 12, 22);

    [Theory]
    [InlineData("CCF", true, "CCF_12222026")]
    [InlineData("", true, "12222026")]
    [InlineData("lrv", false, "lrv")]
    public void BaseName_AddsDate(string name, bool insertDate, string expected) =>
        Assert.Equal(expected, FileNamer.BaseName(name, insertDate, Date));

    [Theory]
    [InlineData(FileType.Jpeg, 1, "lrv.jpg")]
    [InlineData(FileType.Jpeg, 2, "lrv_p2.jpg")]
    [InlineData(FileType.Png, 1, "lrv.png")]
    [InlineData(FileType.Pdf, 1, "lrv.pdf")]
    [InlineData(FileType.Tiff, 1, "lrv.tif")]
    public void PagePath_NamesPages(FileType type, int page, string expected) =>
        Assert.Equal(Path.Combine(@"C:\x", expected), FileNamer.PagePath(@"C:\x", "lrv", type, page));

    [Theory]
    [InlineData("lrv", FileType.Pdf, '_', "", "lrv")]
    [InlineData("lrv", FileType.Pdf, '_', "lrv.pdf", "lrv_1")]
    [InlineData("lrv", FileType.Pdf, '_', "LRV.PDF", "lrv_1")]
    [InlineData("lrv", FileType.Pdf, '_', "lrv.pdf,lrv_1.pdf,lrv_3.pdf", "lrv_4")]
    [InlineData("lrv", FileType.Pdf, '_', "lrv_2.pdf", "lrv_3")]
    [InlineData("lrv", FileType.Pdf, '_', "lrv.pdf,lrv_12222026.pdf", "lrv_1")]
    [InlineData("lrv", FileType.Pdf, '_', "lrv.jpg", "lrv")]
    [InlineData("lrv", FileType.Jpeg, '_', "lrv.jpg,lrv_p2.jpg", "lrv_1")]
    [InlineData("lrv", FileType.Jpeg, '_', "lrv_1.jpg,lrv_1_p2.jpg", "lrv_2")]
    [InlineData("12222026", FileType.Pdf, '-', "12222026.pdf,12222026-1.pdf", "12222026-2")]
    public void NextFree_UsesHighestNumberPlusOne(string name, FileType type, char separator, string existing, string expected)
    {
        using var folder = new TestFolder();
        folder.Touch(existing.Split(',', StringSplitOptions.RemoveEmptyEntries));
        Assert.Equal(expected, FileNamer.NextFree(folder.Path, name, type, separator));
    }

    [Fact]
    public void NextFree_MissingFolder_ReturnsPlainName() =>
        Assert.Equal("lrv", FileNamer.NextFree(Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString()), "lrv", FileType.Pdf, '_'));

    [Fact]
    public void FilesOf_FindsOnlyPagesOfThisDocument()
    {
        using var folder = new TestFolder();
        folder.Touch("lrv.jpg", "lrv_p2.jpg", "lrv_1.jpg", "lrv_plan.jpg", "lrv.pdf");
        Assert.Equal(["lrv.jpg", "lrv_p2.jpg"], FileNamer.FilesOf(folder.Path, "lrv", FileType.Jpeg).Select(p => Path.GetFileName(p)!));
    }

    [Theory]
    [InlineData("", false)]
    [InlineData("   ", true)]
    [InlineData("CON", false)]
    [InlineData("con.x", false)]
    [InlineData("a/b", false)]
    [InlineData("x.", false)]
    [InlineData("x ", false)]
    public void Validate_RejectsBadNames(string name, bool insertDate) => Assert.NotNull(FileNamer.Validate(name, insertDate));

    [Theory]
    [InlineData("", true)]
    [InlineData("LRV 2026", false)]
    public void Validate_AcceptsGoodNames(string name, bool insertDate) => Assert.Null(FileNamer.Validate(name, insertDate));
}
