using QuickScan.Core;

namespace QuickScan.Tests;

public class SheetReaderTests
{
    /// <summary>Plays a script: a letter is a page, a dot is the driver's "empty" answer, ! is a jam.</summary>
    static (List<string> Sheets, Exception? Error) Read(string script, bool twoSided, CancellationTokenSource? cancelAtFirstPage = null)
    {
        var sheets = new List<string>();
        var position = 0;
        var error = Record.Exception(() => SheetReader.ReadAll(() =>
        {
            cancelAtFirstPage?.Cancel();
            var c = position < script.Length ? script[position++] : '.';
            if (c == '!') throw new ScannerException(ScannerProblem.PaperJam);
            return c == '.' ? null : new ScannedPage(c.ToString(), 100);
        }, twoSided, s => sheets.Add(string.Concat(s.Select(p => p.ImagePath))), cancelAtFirstPage?.Token ?? default));
        return (sheets, error);
    }

    [Theory]
    [InlineData("a.b.c..", false, "a|b|c")]
    [InlineData("abc..", false, "a|b|c")]
    [InlineData("ab.cd..", true, "ab|cd")]
    [InlineData("abcd..", true, "ab|cd")]
    [InlineData("a.cd..", true, "a|cd")]
    public void Sheets_AreGrouped(string script, bool twoSided, string expected)
    {
        var (sheets, error) = Read(script, twoSided);
        Assert.Null(error);
        Assert.Equal(expected, string.Join('|', sheets));
    }

    [Fact]
    public void EmptyFeeder_IsNoPaper() =>
        Assert.Equal(ScannerProblem.NoPaper, Assert.IsType<ScannerException>(Read("..", false).Error).Problem);

    [Fact]
    public void Cancel_WaitsForTheBackOfTheSheet()
    {
        var (sheets, error) = Read("ab.cd..", true, new CancellationTokenSource());
        Assert.Equal(["ab"], sheets);
        Assert.IsType<OperationCanceledException>(error);
    }

    [Fact]
    public void Jam_DropsOnlyTheUnfinishedSheet()
    {
        var (sheets, error) = Read("ab.c!", true);
        Assert.Equal(["ab"], sheets);
        Assert.IsType<ScannerException>(error);
    }
}
