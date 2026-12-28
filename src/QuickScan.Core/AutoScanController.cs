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
    DateTimeOffset nextTry, finishAt, stopAt;
    ScanButton[] steps = [];
    bool held, endAfterSave;

    public AutoState State { get; private set; }
    /// <summary>The button that is turned on.</summary>
    public ScanButton? Active { get; private set; }
    /// <summary>The button whose settings are used now: the active one, or in a group the one whose turn it is.</summary>
    public ScanButton? Current => Active is null ? null : IsGroup ? steps[Step] : Active;
    /// <summary>Which of the group's documents is next, from 0.</summary>
    public int Step { get; private set; }
    public int StepCount => steps.Length;
    /// <summary>Pages in the open document, or files saved by an individual scan since it was turned on or since its turn in a group.</summary>
    public int PageCount { get; private set; }
    public int SecondsLeft { get; private set; }
    public ScannerProblem? Problem { get; private set; }
    public Exception? SaveError { get; private set; }
    public UnsavedScan? Unsaved { get; private set; }
    /// <summary>While true, nothing is scanned or saved by itself. Used while the user answers a question.</summary>
    public bool Held
    {
        get => held;
        set
        {
            held = value;
            // Give the user the full time again after a question.
            if (!value && (State == AutoState.FinishCountdown || IsGroup && State == AutoState.WaitingForPaper)) Wait();
        }
    }
    public bool HasUnsavedPages => pages.Count > 0 || Unsaved is not null;

    public event Action? Changed;
    public event Action<SaveResult>? Saved;
    /// <summary>Set when a group turned itself off in the middle of a set: the group and the buttons that got no document.</summary>
    public (ScanButton Group, IReadOnlyList<ScanButton> Missing)? StoppedEarly { get; private set; }

    bool IsGroup => Active?.Type == ButtonType.Group;
    bool Individual => Current?.Type == ButtonType.AutoIndividual;

    /// <summary>Turns the active button off first. Does nothing if that button's pages could not be saved.</summary>
    /// <param name="groupSteps">For a group, its buttons in order.</param>
    public async Task TurnOnAsync(string scanner, ScanButton button, IReadOnlyList<ScanButton>? groupSteps = null)
    {
        if (button.Type == ButtonType.Normal) throw new ArgumentException("Not an automatic button.", nameof(button));
        if (button.Type == ButtonType.Group && groupSteps is not { Count: > 0 }) throw new ArgumentException("The group is empty.", nameof(groupSteps));
        await TurnOffAsync();
        if (State != AutoState.Off) return;
        stop = new CancellationTokenSource();
        scannerId = scanner;
        steps = groupSteps?.ToArray() ?? [];
        Step = 0;
        endAfterSave = false;
        StoppedEarly = null;
        Active = button;
        PageCount = 0;
        Wait();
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
            endAfterSave = true;
            if (Unsaved is not null) await SaveUnsavedAsync(null, false);
            else await SaveDocumentAsync();
        }
        finally { gate.Release(); }
    }

    /// <summary>In a group, saves the open document and goes to the next one. Without pages, it skips the document.</summary>
    public async Task NextAsync()
    {
        await gate.WaitAsync();
        try
        {
            if (IsGroup && State is (AutoState.WaitingForPaper or AutoState.FinishCountdown)) await SaveDocumentAsync();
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
            if (otherFolder is not null)
            {
                if (IsGroup) steps[Step] = steps[Step] with { Folder = otherFolder };
                else Active = Active! with { Folder = otherFolder };
            }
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
            if (Held || State is not (AutoState.WaitingForPaper or AutoState.FinishCountdown)) return;
            var finishing = State == AutoState.FinishCountdown && Now >= finishAt;
            var stopping = IsGroup && State == AutoState.WaitingForPaper && Now >= stopAt;
            if (finishing || stopping || Now >= nextTry)
            {
                // Before finishing, one more try picks up paper that was loaded at the last moment.
                var before = PageCount;
                await ScanAsync();
                var nothingNew = PageCount == before && !Held && !stop.IsCancellationRequested;
                if (finishing && State == AutoState.FinishCountdown && nothingNew) await SaveDocumentAsync();
                else if (stopping && State == AutoState.WaitingForPaper && nothingNew) StopGroup();
            }
            if (State == AutoState.FinishCountdown)
            {
                SecondsLeft = SecondsUntil(finishAt);
                Changed?.Invoke();
            }
            else if (IsGroup && State == AutoState.WaitingForPaper)
            {
                SecondsLeft = SecondsUntil(stopAt);
                Changed?.Invoke();
            }
        }
        finally { gate.Release(); }
    }

    DateTimeOffset Now => time.GetUtcNow();
    int SecondsUntil(DateTimeOffset moment) => Math.Max(0, (int)Math.Ceiling((moment - Now).TotalSeconds));
    TimeSpan StartWait => TimeSpan.FromSeconds(Active!.StartWaitSeconds);

    async Task ScanAsync()
    {
        var button = Current!;
        var resting = State;
        var work = ScanWork.NewFolder();
        var gotPages = false;
        try
        {
            Directory.CreateDirectory(work);
            await scanner.ScanAsync(scannerId, button.Scan, ScanWork.FormatFor(button), work, sheet =>
            {
                if (!gotPages) Set(AutoState.Scanning);
                gotPages = true;
                if (Individual) SaveSheet(sheet);
                else
                {
                    if (pages.Count == 0) documentDate = ScanWork.Today(time);
                    pages.AddRange(sheet);
                    PageCount = pages.Count;
                    Changed?.Invoke();
                }
            }, stop.Token);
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
        catch (Exception e)
        {
            // Trying again by itself would feed more paper into the same problem.
            Problem = e is IOException or UnauthorizedAccessException ? ScannerProblem.CannotStore : ScannerProblem.Other;
            Set(AutoState.Paused);
        }
        finally
        {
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
        stopAt = Now + TimeSpan.FromSeconds(Active.StopWaitSeconds);
        var open = IsGroup ? PageCount > 0 : pages.Count > 0;
        SecondsLeft = IsGroup && !open ? Active.StopWaitSeconds : Active.FinishWaitSeconds;
        Set(open ? AutoState.FinishCountdown : AutoState.WaitingForPaper);
    }

    void SaveSheet(IReadOnlyList<ScannedPage> sheet)
    {
        var button = Current!;
        var name = FileNamer.BaseName(button.FileName, button.InsertDate, ScanWork.Today(time));
        // Individual scans never replace a file, whatever the button says.
        Unsaved = new UnsavedScan(saver, new SaveRequest(sheet, button.Folder, name, button.FileType, ExistsAction.KeepBoth, '-'));
        var result = Unsaved.Save();
        Unsaved = null;
        PageCount++;
        Saved?.Invoke(result);
        Changed?.Invoke();
    }

    async Task SaveDocumentAsync()
    {
        if (pages.Count == 0) { EndDocument(); return; }
        var button = Current!;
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
                if (stop.IsCancellationRequested || endAfterSave) TurnOff();
                else Wait();
            }
            else EndDocument();
            Saved?.Invoke(result);
        }
        catch (Exception e)
        {
            SaveError = e;
            Set(AutoState.Paused);
        }
    }

    /// <summary>A group goes on with its next document, and after the last one with the first. Other buttons turn off.</summary>
    void EndDocument()
    {
        if (!IsGroup || endAfterSave || Step == steps.Length - 1) { TurnOff(); return; }
        Step++;
        PageCount = 0;
        Wait();
    }

    void StopGroup()
    {
        if (Step > 0) StoppedEarly = (Active!, steps[Step..]);
        TurnOff();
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
