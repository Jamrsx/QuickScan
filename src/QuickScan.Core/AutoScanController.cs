namespace QuickScan.Core;

public enum AutoState { Off, WaitingForPaper, Scanning, FinishCountdown, Saving, Paused }

/// <summary>
/// Scans by itself while it is on. The scanner can't report that paper was loaded, so this tries to scan
/// every few seconds; an empty feeder answers quickly and nothing happens.
/// Events can arrive on any thread.
/// </summary>
public class AutoScanController(IScanner scanner, DocumentSaver saver, TimeProvider time)
{
    // Held during a scan or save, so that ticks are skipped and user actions wait their turn.
    readonly SemaphoreSlim gate = new(1, 1);
    readonly List<ScannedPage> pages = [];
    CancellationTokenSource stop = new();
    string scannerId = "";
    DateOnly documentDate;
    DateTimeOffset nextTry, finishAt;

    public AutoState State { get; private set; }
    public ScanButton? Active { get; private set; }
    /// <summary>Pages in the open document, or files saved by an individual scan since it was turned on.</summary>
    public int PageCount { get; private set; }
    public int SecondsLeft { get; private set; }
    public ScannerProblem? Problem { get; private set; }
    public Exception? SaveError { get; private set; }
    public UnsavedScan? Unsaved { get; private set; }
    public bool HasUnsavedPages => pages.Count > 0 || Unsaved is not null;

    public event Action? Changed;
    public event Action<SaveResult>? Saved;

    bool Individual => Active?.Type == ButtonType.AutoIndividual;

    /// <summary>Turns the active button off first. Does nothing if that button's pages could not be saved.</summary>
    public async Task TurnOnAsync(string scanner, ScanButton button)
    {
        if (button.Type == ButtonType.Normal) throw new ArgumentException("Not an automatic button.", nameof(button));
        await TurnOffAsync();
        if (State != AutoState.Off) return;
        stop = new CancellationTokenSource();
        scannerId = scanner;
        Active = button;
        PageCount = 0;
        nextTry = Now + StartWait;
        Set(AutoState.WaitingForPaper);
    }

    /// <summary>Turns off. Pages of an open document are saved, not lost.</summary>
    public async Task TurnOffAsync()
    {
        if (!Individual) { await FinishAsync(); return; }
        stop.Cancel();
        await gate.WaitAsync();
        try
        {
            if (Unsaved is not null) return;
            TurnOff();
        }
        finally { gate.Release(); }
    }

    /// <summary>Saves the open document, after any scan in progress, and turns off.</summary>
    public async Task FinishAsync()
    {
        await gate.WaitAsync();
        try
        {
            if (Active is null) return;
            if (Unsaved is not null) await SaveUnsavedAsync(null, false);
            else await SaveDocumentAsync();
        }
        finally { gate.Release(); }
    }

    /// <summary>Discards everything that is not saved and turns off.</summary>
    public async Task CancelAsync()
    {
        stop.Cancel();
        await gate.WaitAsync();
        try
        {
            Unsaved?.Discard();
            Unsaved = null;
            UnsavedScan.Delete(pages);
            pages.Clear();
            PageCount = 0;
            TurnOff();
        }
        finally { gate.Release(); }
    }

    /// <summary>Continues after a scanner problem.</summary>
    public void Resume()
    {
        if (State != AutoState.Paused || Unsaved is not null) return;
        Problem = null;
        Wait();
    }

    public async Task RetrySaveAsync(string? otherFolder, bool asCopy)
    {
        await gate.WaitAsync();
        try
        {
            if (Unsaved is null) return;
            if (otherFolder is not null) Active = Active! with { Folder = otherFolder };
            await SaveUnsavedAsync(otherFolder, asCopy);
        }
        finally { gate.Release(); }
    }

    /// <summary>Call this about twice a second.</summary>
    public async Task TickAsync()
    {
        if (!gate.Wait(0)) return;
        try
        {
            if (State is not (AutoState.WaitingForPaper or AutoState.FinishCountdown)) return;
            var finishing = State == AutoState.FinishCountdown && Now >= finishAt;
            if (finishing || Now >= nextTry)
            {
                // Before finishing, one more try picks up paper that was loaded at the last moment.
                var before = pages.Count;
                await ScanAsync();
                if (finishing && State == AutoState.FinishCountdown && pages.Count == before) await SaveDocumentAsync();
            }
            if (State == AutoState.FinishCountdown)
            {
                SecondsLeft = Math.Max(0, (int)Math.Ceiling((finishAt - Now).TotalSeconds));
                Changed?.Invoke();
            }
        }
        finally { gate.Release(); }
    }

    DateTimeOffset Now => time.GetUtcNow();
    TimeSpan StartWait => TimeSpan.FromSeconds(Active!.StartWaitSeconds);

    async Task ScanAsync()
    {
        var button = Active!;
        var resting = State;
        var sidesPerSheet = button.Scan.TwoSided ? 2 : 1;
        var sheet = new List<ScannedPage>();
        var work = ScanWork.NewFolder();
        var gotPages = false;
        Directory.CreateDirectory(work);
        try
        {
            await scanner.ScanAsync(scannerId, button.Scan, ScanWork.FormatFor(button), work, page =>
            {
                if (!gotPages) Set(AutoState.Scanning);
                gotPages = true;
                if (Individual)
                {
                    sheet.Add(page);
                    if (sheet.Count == sidesPerSheet) SaveSheet(sheet);
                }
                else
                {
                    if (pages.Count == 0) documentDate = ScanWork.Today(time);
                    pages.Add(page);
                    PageCount = pages.Count;
                    Changed?.Invoke();
                }
            }, stop.Token);
            if (sheet.Count > 0) SaveSheet(sheet);
            Rest();
        }
        catch (ScannerException e) when (e.Problem is ScannerProblem.NoPaper or ScannerProblem.Busy) { Rest(); }
        catch (ScannerException e)
        {
            Problem = e.Problem;
            Set(AutoState.Paused);
        }
        catch (OperationCanceledException) { Rest(); }
        catch (Exception e) when (Unsaved is not null)
        {
            SaveError = e;
            Set(AutoState.Paused);
        }
        finally
        {
            // Whatever is left here is half a sheet from an interrupted scan.
            if (Unsaved is null) UnsavedScan.Delete(sheet);
            UnsavedScan.DeleteIfEmpty(work);
        }

        void Rest()
        {
            if (gotPages) Wait();
            else
            {
                nextTry = Now + StartWait;
                State = resting;
            }
        }
    }

    /// <summary>Waits for paper, and counts down to finishing if a document is open.</summary>
    void Wait()
    {
        nextTry = Now + StartWait;
        finishAt = Now + TimeSpan.FromSeconds(Active!.FinishWaitSeconds);
        SecondsLeft = Active.FinishWaitSeconds;
        Set(pages.Count > 0 ? AutoState.FinishCountdown : AutoState.WaitingForPaper);
    }

    void SaveSheet(List<ScannedPage> sheet)
    {
        var button = Active!;
        var name = FileNamer.BaseName(button.FileName, button.InsertDate, ScanWork.Today(time));
        // Individual scans never replace a file, whatever the button says.
        Unsaved = new UnsavedScan(saver, new SaveRequest(sheet.ToList(), button.Folder, name, button.FileType, ExistsAction.KeepBoth, '-'));
        var result = Unsaved.Save();
        Unsaved = null;
        sheet.Clear();
        PageCount++;
        Saved?.Invoke(result);
        Changed?.Invoke();
    }

    async Task SaveDocumentAsync()
    {
        if (pages.Count == 0) { TurnOff(); return; }
        var button = Active!;
        var name = FileNamer.BaseName(button.FileName, button.InsertDate, documentDate);
        Unsaved = new UnsavedScan(saver, new SaveRequest(pages.ToList(), button.Folder, name, button.FileType, button.OnExists));
        pages.Clear();
        await SaveUnsavedAsync(null, false);
    }

    async Task SaveUnsavedAsync(string? otherFolder, bool asCopy)
    {
        var unsaved = Unsaved!;
        Set(AutoState.Saving);
        try
        {
            var result = await Task.Run(() => unsaved.Save(otherFolder, asCopy));
            Unsaved = null;
            SaveError = null;
            if (Individual)
            {
                PageCount++;
                if (stop.IsCancellationRequested) TurnOff();
                else Wait();
            }
            else TurnOff();
            Saved?.Invoke(result);
        }
        catch (Exception e)
        {
            SaveError = e;
            Set(AutoState.Paused);
        }
    }

    void TurnOff()
    {
        Active = null;
        Problem = null;
        SaveError = null;
        SecondsLeft = 0;
        Set(AutoState.Off);
    }

    void Set(AutoState state)
    {
        State = state;
        Changed?.Invoke();
    }
}
