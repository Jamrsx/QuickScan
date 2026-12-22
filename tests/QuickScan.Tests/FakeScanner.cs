using QuickScan.Core;

namespace QuickScan.Tests;

/// <summary>A feeder that holds a number of sheets and can jam.</summary>
public sealed class FakeScanner : IScanner
{
    public List<ScannerInfo> Scanners { get; } = [new("fake", "Fake scanner")];
    public int Sheets { get; set; }
    public ScannerProblem? FailAfterSheets { get; set; }
    public int SheetsBeforeFailure { get; set; }
    public int Attempts { get; private set; }
    public string? LastScannerId { get; private set; }
    public PageFormat? LastFormat { get; private set; }
    public List<string> WorkFolders { get; } = [];
    public Action? AfterSheet { get; set; }
    /// <summary>Acts like a sheet that was already moving when the user cancelled.</summary>
    public bool IgnoreCancel { get; set; }
    public Exception? Crash { get; set; }
    public TaskCompletionSource? Hold { get; set; }

    public Task<IReadOnlyList<ScannerInfo>> ListAsync() => Task.FromResult<IReadOnlyList<ScannerInfo>>(Scanners.ToList());

    public ScannerCapabilities Capabilities { get; set; } = new([100, 150, 200, 300, 400, 600, 1200], true);
    public Task<ScannerCapabilities> GetCapabilitiesAsync(string scannerId) => Task.FromResult(Capabilities);

    public async Task ScanAsync(string scannerId, ScanSettings settings, PageFormat format, string workFolder, Action<IReadOnlyList<ScannedPage>> onSheet, CancellationToken cancel)
    {
        Attempts++;
        LastScannerId = scannerId;
        LastFormat = format;
        WorkFolders.Add(workFolder);
        if (Hold is { } hold) await hold.Task;
        if (Crash is { } crash) throw crash;
        if (Sheets == 0 && FailAfterSheets is null) throw new ScannerException(ScannerProblem.NoPaper);
        var done = 0;
        while (true)
        {
            if (FailAfterSheets is { } problem && done == SheetsBeforeFailure) throw new ScannerException(problem);
            if (Sheets == 0) return;
            if (!IgnoreCancel) cancel.ThrowIfCancellationRequested();
            onSheet(Enumerable.Range(0, settings.TwoSided ? 2 : 1).Select(_ => MakePage(workFolder, settings.Dpi)).ToList());
            Sheets--;
            done++;
            AfterSheet?.Invoke();
        }
    }

    static ScannedPage MakePage(string folder, int dpi)
    {
        Directory.CreateDirectory(folder);
        using var source = new TestFolder();
        var path = Path.Combine(folder, Guid.NewGuid() + ".png");
        File.Copy(source.Pages(1)[0].ImagePath, path);
        return new ScannedPage(path, dpi);
    }
}
