namespace QuickScan.Core;

/// <summary>Groups the pages a feeder delivers into sheets.</summary>
public static class SheetReader
{
    /// <param name="nextPage">
    /// Returns null when the driver answers "empty". It does that after every sheet, so only two in a row mean the feeder is empty.
    /// </param>
    public static void ReadAll(Func<ScannedPage?> nextPage, bool twoSided, Action<IReadOnlyList<ScannedPage>> onSheet, CancellationToken cancel)
    {
        var sheet = new List<ScannedPage>();
        var anyPages = false;
        var emptyInARow = 0;
        try
        {
            while (true)
            {
                // Only between sheets: stopping before the back arrives would lose paper that already went through.
                if (sheet.Count == 0) cancel.ThrowIfCancellationRequested();
                if (nextPage() is { } page)
                {
                    anyPages = true;
                    emptyInARow = 0;
                    sheet.Add(page);
                    if (sheet.Count == (twoSided ? 2 : 1)) Deliver();
                    continue;
                }
                if (!anyPages) throw new ScannerException(ScannerProblem.NoPaper);
                // A missing side must not pair this sheet with the next one.
                if (sheet.Count > 0) Deliver();
                if (++emptyInARow == 2) return;
            }
        }
        catch
        {
            UnsavedScan.Delete(sheet);
            throw;
        }

        void Deliver()
        {
            var finished = sheet.ToList();
            sheet.Clear();
            onSheet(finished);
        }
    }
}
