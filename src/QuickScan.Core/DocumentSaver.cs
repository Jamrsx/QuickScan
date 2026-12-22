using System.Windows.Media.Imaging;

namespace QuickScan.Core;
public record SaveRequest(IReadOnlyList<ScannedPage> Pages, string Folder, string BaseName, FileType Type, ExistsAction OnExists, char Separator = '_');
public record SaveResult(IReadOnlyList<string> Files)
{
    /// <summary>A small picture of the first page.</summary>
    public BitmapSource? Preview { get; init; }
}
/// <summary>The old file is open in another program, so it could not be replaced.</summary>
public class TargetInUseException(string file, Exception inner) : Exception($"In use: {file}", inner) { public string File { get; } = file; }
/// <summary>The folder's drive is missing, or the folder cannot be written to.</summary>
public class FolderUnavailableException(string folder, Exception inner) : Exception($"Unavailable: {folder}", inner) { public string Folder { get; } = folder; }

/// <summary>Saves a document so that an old file is only given up once the new one is complete.</summary>
public class DocumentSaver
{
    public SaveResult Save(SaveRequest request)
    {
        // Working inside the target folder keeps the final moves on one drive, so they are instant.
        var work = Path.Combine(request.Folder, ".quickscan-" + Guid.NewGuid().ToString("N"));
        var oldFolder = Path.Combine(work, "old");
        try
        {
            Directory.CreateDirectory(oldFolder);
            File.SetAttributes(work, FileAttributes.Directory | FileAttributes.Hidden);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            throw new FolderUnavailableException(request.Folder, e);
        }

        var movedOld = new List<(string From, string To)>();
        var movedNew = new List<string>();
        var restored = true;
        try
        {
            var name = request.OnExists == ExistsAction.Replace
                ? request.BaseName
                : FileNamer.NextFree(request.Folder, request.BaseName, request.Type, request.Separator);
            var written = DocumentWriter.Write(request.Pages, work, name, request.Type);
            try
            {
                if (request.OnExists == ExistsAction.Replace)
                {
                    foreach (var old in FileNamer.FilesOf(request.Folder, name, request.Type))
                    {
                        var parked = Path.Combine(oldFolder, Path.GetFileName(old));
                        try { File.Move(old, parked); }
                        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { throw new TargetInUseException(old, e); }
                        movedOld.Add((old, parked));
                    }
                }
                foreach (var file in written)
                {
                    var target = Path.Combine(request.Folder, Path.GetFileName(file));
                    File.Move(file, target);
                    movedNew.Add(target);
                }
            }
            catch
            {
                restored = false;
                foreach (var file in movedNew) File.Delete(file);
                foreach (var (from, to) in movedOld) File.Move(to, from);
                restored = true;
                throw;
            }
            return new SaveResult(movedNew);
        }
        finally
        {
            // If old files could not be put back, this folder is the only place they still exist.
            if (restored) TryDelete(work);
        }
    }

    static void TryDelete(string folder)
    {
        try { Directory.Delete(folder, true); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }
}
