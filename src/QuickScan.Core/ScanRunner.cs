namespace QuickScan.Core;

/// <summary>Runs one click of a normal button: scan the stack, then save it as one document.</summary>
public class ScanRunner(IScanner scanner, DocumentSaver saver, TimeProvider time)
{
    /// <summary>Set when saving failed. Use <see cref="RetrySaveAsync"/> or <see cref="DiscardUnsaved"/>.</summary>
    public UnsavedScan? Unsaved { get; private set; }

    public async Task<SaveResult> RunAsync(string scannerId, ScanButton button, string? nameOverride,
        IProgress<int>? pageCount, CancellationToken cancel)
    {
        if (Unsaved is not null) throw new InvalidOperationException("The last scan is not saved yet.");
        var date = ScanWork.Today(time);
        var work = ScanWork.NewFolder();
        Directory.CreateDirectory(work);
        var pages = new List<ScannedPage>();
        try
        {
            await scanner.ScanAsync(scannerId, button.Scan, ScanWork.FormatFor(button), work, sheet =>
            {
                pages.AddRange(sheet);
                pageCount?.Report(pages.Count);
            }, cancel);
            cancel.ThrowIfCancellationRequested();
        }
        catch
        {
            UnsavedScan.Delete(pages);
            UnsavedScan.DeleteIfEmpty(work);
            throw;
        }
        var name = FileNamer.BaseName(nameOverride ?? button.FileName, button.InsertDate, date);
        Unsaved = new UnsavedScan(saver, new SaveRequest(pages, button.Folder, name, button.FileType, button.OnExists));
        return await RetrySaveAsync(null, false);
    }

    public async Task<SaveResult> RetrySaveAsync(string? otherFolder, bool asCopy)
    {
        var unsaved = Unsaved ?? throw new InvalidOperationException("There is nothing to save.");
        var result = await Task.Run(() => unsaved.Save(otherFolder, asCopy));
        Unsaved = null;
        return result;
    }

    public void DiscardUnsaved()
    {
        Unsaved?.Discard();
        Unsaved = null;
    }
}
