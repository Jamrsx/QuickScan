using QuickScan.Core;

namespace QuickScan.App.ViewModels;

public static class Messages
{
    public static string For(ScannerProblem problem) => problem switch
    {
        ScannerProblem.NoPaper => "The feeder is empty. Load paper, then scan again.",
        ScannerProblem.PaperJam => "Paper is jammed. Open the cover, remove the paper, then continue.",
        ScannerProblem.CoverOpen => "The scanner's cover is open. Close it, then continue.",
        ScannerProblem.NotConnected => "The scanner is not connected. Check the cable and power.",
        ScannerProblem.Busy => "The scanner is busy. Wait a moment, then try again.",
        ScannerProblem.CannotStore => "The scan couldn't be stored on this PC. Check that the disk isn't full, then continue.",
        _ => "The scanner stopped working. Turn it off and on, then try again.",
    };

    /// <summary>A normal scan can't be continued: a problem partway means nothing is saved.</summary>
    public static string ForNormalScan(ScannerProblem problem) => problem switch
    {
        ScannerProblem.PaperJam => "Paper is jammed. Nothing was saved. Open the cover, remove the paper, then load the whole stack and scan again.",
        ScannerProblem.CoverOpen => "The scanner's cover is open. Nothing was saved. Close it, then load the whole stack and scan again.",
        ScannerProblem.NoPaper or ScannerProblem.NotConnected or ScannerProblem.Busy => For(problem),
        _ => "The scanner stopped working. Nothing was saved. Turn it off and on, then load the whole stack and scan again.",
    };

    public static string TypeName(FileType type) => type switch
    {
        FileType.Pdf => "PDF",
        FileType.Jpeg => "JPEG",
        FileType.Png => "PNG",
        _ => "TIFF",
    };

    public static string Pages(int count) => count == 1 ? "1 page" : $"{count} pages";
}
