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
    public TaskCompletionSource? Hold { get; set; }

    public Task<IReadOnlyList<ScannerInfo>> ListAsync() => Task.FromResult<IReadOnlyList<ScannerInfo>>(Scanners.ToList());

    public ScannerCapabilities Capabilities { get; set; } = new([100, 150, 200, 300, 400, 600, 1200], true);
    public Task<ScannerCapabilities> GetCapabilitiesAsync(string scannerId) => Task.FromResult(Capabilities);

    public async Task ScanAsync(string scannerId, ScanSettings settings, PageFormat format, string workFolder, Action<ScannedPage> onPage, CancellationToken cancel)
    {
        Attempts++;
        LastScannerId = scannerId;
        LastFormat = format;
        WorkFolders.Add(workFolder);
        if (Hold is { } hold) await hold.Task;
        if (Sheets == 0 && FailAfterSheets is null) throw new ScannerException(ScannerProblem.NoPaper);
        var done = 0;
        while (true)
        {
            if (FailAfterSheets is { } problem && done == SheetsBeforeFailure) throw new ScannerException(problem);
            if (Sheets == 0) return;
            cancel.ThrowIfCancellationRequested();
            for (var side = 0; side < (settings.TwoSided ? 2 : 1); side++) onPage(MakePage(workFolder, settings.Dpi));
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
