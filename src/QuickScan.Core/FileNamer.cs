using System.Globalization;
using System.Text.RegularExpressions;

namespace QuickScan.Core;

public static partial class FileNamer
{
    const int MaxLength = 100;

    [GeneratedRegex(@"^(CON|PRN|AUX|NUL|COM\d|LPT\d)(\..*)?$", RegexOptions.IgnoreCase)]
    private static partial Regex ReservedName();

    /// <summary>Returns null when the name can be used, otherwise the reason to show the user.</summary>
    public static string? Validate(string fileName, bool insertDate)
    {
        if (fileName.Length == 0) return insertDate ? null : "Enter a file name, or turn on the date.";
        if (string.IsNullOrWhiteSpace(fileName)) return "Enter a file name.";
        if (fileName.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0) return "A file name can't contain \\ / : * ? \" < > |";
        if (fileName.EndsWith('.') || fileName.EndsWith(' ')) return "A file name can't end with a dot or a space.";
        if (ReservedName().IsMatch(fileName)) return "Windows doesn't allow this name. Try another.";
        if (fileName.Length > MaxLength) return $"Use {MaxLength} characters or fewer.";
        return null;
    }

    public static string BaseName(string fileName, bool insertDate, DateOnly date)
    {
        if (!insertDate) return fileName;
        var text = date.ToString("MMddyyyy", CultureInfo.InvariantCulture);
        return fileName.Length == 0 ? text : $"{fileName}_{text}";
    }

    public static string PagePath(string folder, string baseName, FileType type, int page) =>
        Path.Combine(folder, (page == 1 ? baseName : $"{baseName}_p{page}") + Extension(type));

    /// <summary>The files that make up one document, in page order.</summary>
    public static IReadOnlyList<string> FilesOf(string folder, string baseName, FileType type) =>
        Matches(folder, type, $"^{Regex.Escape(baseName)}{PageSuffix(type)}$")
            .OrderBy(m => m.Match.Groups["page"] is { Success: true } g ? int.Parse(g.Value, CultureInfo.InvariantCulture) : 1)
            .Select(m => m.Path).ToList();

    /// <summary>The plain name if unused, otherwise the name with the highest existing number plus one.</summary>
    public static string NextFree(string folder, string baseName, FileType type, char separator)
    {
        // At most six digits, so an eight-digit date after the name is never taken for a counter.
        var pattern = $@"^{Regex.Escape(baseName)}({Regex.Escape(separator.ToString())}(?<number>\d{{1,6}}))?{PageSuffix(type)}$";
        var numbers = Matches(folder, type, pattern)
            .Select(m => m.Match.Groups["number"] is { Success: true } g ? int.Parse(g.Value, CultureInfo.InvariantCulture) : 0)
            .ToList();
        return numbers.Count == 0 ? baseName : $"{baseName}{separator}{numbers.Max() + 1}";
    }

    static string Extension(FileType type) => type switch
    {
        FileType.Pdf => ".pdf",
        FileType.Jpeg => ".jpg",
        FileType.Png => ".png",
        FileType.Tiff => ".tif",
        _ => throw new ArgumentOutOfRangeException(nameof(type)),
    };

    static string PageSuffix(FileType type) => type is FileType.Jpeg or FileType.Png ? @"(_p(?<page>\d{1,6}))?" : "";

    static IEnumerable<(string Path, Match Match)> Matches(string folder, FileType type, string pattern)
    {
        if (!Directory.Exists(folder)) return [];
        return Directory.EnumerateFiles(folder)
            .Where(p => Path.GetExtension(p).Equals(Extension(type), StringComparison.OrdinalIgnoreCase))
            .Select(p => (p, Regex.Match(Path.GetFileNameWithoutExtension(p), pattern, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)))
            .Where(m => m.Item2.Success)
            .ToList();
    }
}
