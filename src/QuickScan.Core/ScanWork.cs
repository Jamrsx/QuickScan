namespace QuickScan.Core;

/// <summary>Choices shared by normal and automatic scans.</summary>
static class ScanWork
{
    public static string NewFolder() => Path.Combine(Path.GetTempPath(), "QuickScan", Guid.NewGuid().ToString("N"));

    /// <summary>JPEG is small and goes into PDF and JPEG files as it is. Everything else needs exact pixels.</summary>
    public static PageFormat FormatFor(ScanButton button) =>
        button.Scan.Color != ColorMode.BlackAndWhite && (button.FileType is FileType.Pdf or FileType.Jpeg)
            ? PageFormat.Jpeg
            : PageFormat.Png;

    public static DateOnly Today(TimeProvider time) => DateOnly.FromDateTime(time.GetLocalNow().DateTime);
}
