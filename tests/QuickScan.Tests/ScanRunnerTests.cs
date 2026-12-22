using Microsoft.Extensions.Time.Testing;
using PdfSharp.Pdf.IO;
using QuickScan.Core;

namespace QuickScan.Tests;

public sealed class ScanRunnerTests : IDisposable
{
    readonly TestFolder folder = new();
    readonly FakeScanner scanner = new();
    readonly FakeTimeProvider time = new(new DateTimeOffset(2026, 12, 22, 9, 0, 0, TimeSpan.Zero));
    readonly ScanRunner runner;
    readonly ScanButton button;

    public ScanRunnerTests()
    {
        time.SetLocalTimeZone(TimeZoneInfo.Utc);
        runner = new ScanRunner(scanner, new DocumentSaver(), time);
        button = ScanButton.CreateDefault(ButtonType.Normal) with { Name = "LRV", FileName = "lrv", Folder = folder.Path, OnExists = ExistsAction.Replace };
    }

    public void Dispose() => folder.Dispose();

    Task<SaveResult> Run(string? name = null, IProgress<int>? progress = null, CancellationToken cancel = default) =>
        runner.RunAsync("fake", button, name, progress, cancel);

    void AssertWorkFilesGone() => Assert.All(scanner.WorkFolders, f => Assert.False(Directory.Exists(f)));

    [Fact]
    public async Task Stack_BecomesOnePdf()
    {
        scanner.Sheets = 3;
        var result = await Run();
        using var pdf = PdfReader.Open(folder.File("lrv.pdf"), PdfDocumentOpenMode.Import);
        Assert.Equal(3, pdf.PageCount);
        Assert.NotNull(result.Preview);
        Assert.Null(runner.Unsaved);
        AssertWorkFilesGone();
    }

    [Fact]
    public async Task OneTimeName_IsUsedInsteadOfSavedName()
    {
        scanner.Sheets = 1;
        await Run("other");
        Assert.Equal(["other.pdf"], folder.Names());
        Assert.Equal("lrv", button.FileName);
    }

    [Fact]
    public async Task Jam_SavesNothingAndKeepsOldFile()
    {
        folder.Touch("lrv.pdf");
        (scanner.Sheets, scanner.FailAfterSheets, scanner.SheetsBeforeFailure) = (3, ScannerProblem.PaperJam, 1);
        var error = await Assert.ThrowsAsync<ScannerException>(() => Run());
        Assert.Equal(ScannerProblem.PaperJam, error.Problem);
        Assert.Equal("old lrv.pdf", File.ReadAllText(folder.File("lrv.pdf")));
        AssertWorkFilesGone();
    }

    [Fact]
    public async Task Cancel_SavesNothing()
    {
        using var cancel = new CancellationTokenSource();
        scanner.Sheets = 3;
        scanner.AfterSheet = cancel.Cancel;
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Run(cancel: cancel.Token));
        Assert.Empty(folder.Names());
        AssertWorkFilesGone();
    }

    [Fact]
    public async Task EmptyFeeder_ReportsNoPaper() =>
        Assert.Equal(ScannerProblem.NoPaper, (await Assert.ThrowsAsync<ScannerException>(() => Run())).Problem);

    [Fact]
    public async Task OldFileOpen_CanBeSavedAsCopyWithoutScanningAgain()
    {
        folder.Touch("lrv.pdf");
        scanner.Sheets = 2;
        using (File.Open(folder.File("lrv.pdf"), FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            await Assert.ThrowsAsync<TargetInUseException>(() => Run());
            var result = await runner.RetrySaveAsync(null, asCopy: true);
            Assert.Equal([folder.File("lrv_1.pdf")], result.Files);
        }
        Assert.Equal(1, scanner.Attempts);
        Assert.Null(runner.Unsaved);
        AssertWorkFilesGone();
    }

    [Fact]
    public async Task MissingFolder_CanBeSavedElsewhere()
    {
        var letter = "ZYXWVUT".First(c => !Directory.Exists($@"{c}:\"));
        scanner.Sheets = 1;
        await Assert.ThrowsAsync<FolderUnavailableException>(() => runner.RunAsync("fake", button with { Folder = $@"{letter}:\x" }, null, null, default));
        await runner.RetrySaveAsync(folder.Path, asCopy: false);
        Assert.Equal(["lrv.pdf"], folder.Names());
    }

    [Theory]
    [InlineData(FileType.Pdf, ColorMode.Color, PageFormat.Jpeg)]
    [InlineData(FileType.Jpeg, ColorMode.Grayscale, PageFormat.Jpeg)]
    [InlineData(FileType.Pdf, ColorMode.BlackAndWhite, PageFormat.Png)]
    [InlineData(FileType.Tiff, ColorMode.Color, PageFormat.Png)]
    public async Task PageFormat_FitsTheFinalFile(FileType type, ColorMode color, PageFormat expected)
    {
        scanner.Sheets = 1;
        await runner.RunAsync("fake", button with { FileType = type, Scan = button.Scan with { Color = color } }, null, null, default);
        Assert.Equal(expected, scanner.LastFormat);
    }
}
