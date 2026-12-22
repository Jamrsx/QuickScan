namespace QuickScan.Core;

public record ScannerInfo(string Id, string Name);

public record ScannerCapabilities(IReadOnlyList<int> Resolutions, bool TwoSided);

public enum ScannerProblem { NotConnected, NoPaper, PaperJam, CoverOpen, Busy, Other }

public class ScannerException(ScannerProblem problem, Exception? inner = null) : Exception(problem.ToString(), inner)
{
    public ScannerProblem Problem { get; } = problem;
}

/// <summary>How each page image is kept until the document is saved.</summary>
public enum PageFormat { Jpeg, Png }

public interface IScanner
{
    Task<IReadOnlyList<ScannerInfo>> ListAsync();

    Task<ScannerCapabilities> GetCapabilitiesAsync(string scannerId);

    /// <summary>
    /// Scans until the feeder is empty. Throws <see cref="ScannerProblem.NoPaper"/> if it was empty from the start.
    /// Two-sided scans call <paramref name="onPage"/> twice per sheet, front first.
    /// </summary>
    Task ScanAsync(string scannerId, ScanSettings settings, PageFormat format, string workFolder,
        Action<ScannedPage> onPage, CancellationToken cancel);
}
