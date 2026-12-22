using System.Windows.Media.Imaging;

namespace QuickScan.Core;

/// <summary>Scanned pages that are not saved yet. They survive a failed save, so nothing has to be scanned again.</summary>
public class UnsavedScan(DocumentSaver saver, SaveRequest request)
{
    const int PreviewWidth = 480;

    public int PageCount => request.Pages.Count;

    public SaveResult Save(string? otherFolder = null, bool asCopy = false)
    {
        // Remember the folder, so another try after a second problem still uses it.
        if (otherFolder is not null) request = request with { Folder = otherFolder };
        var result = saver.Save(request with
        {
            OnExists = asCopy ? ExistsAction.KeepBoth : request.OnExists,
        });
        result = result with { Preview = MakePreview(request.Pages[0].ImagePath) };
        Discard();
        return result;
    }

    public void Discard() => Delete(request.Pages);

    /// <summary>Deletes page images, and their folder once it is empty.</summary>
    public static void Delete(IEnumerable<ScannedPage> pages)
    {
        foreach (var page in pages)
        {
            try
            {
                File.Delete(page.ImagePath);
                DeleteIfEmpty(Path.GetDirectoryName(page.ImagePath)!);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        }
    }

    public static void DeleteIfEmpty(string folder)
    {
        if (Directory.Exists(folder) && !Directory.EnumerateFileSystemEntries(folder).Any()) Directory.Delete(folder);
    }

    static BitmapSource MakePreview(string path)
    {
        using var stream = File.OpenRead(path);
        var image = new BitmapImage();
        image.BeginInit();
        image.DecodePixelWidth = PreviewWidth;
        image.CacheOption = BitmapCacheOption.OnLoad;
        image.StreamSource = stream;
        image.EndInit();
        image.Freeze();
        return image;
    }
}
