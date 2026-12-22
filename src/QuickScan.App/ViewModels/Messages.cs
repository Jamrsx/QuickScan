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
        _ => "The scanner stopped working. Turn it off and on, then try again.",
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
