using System.Text.Json;
using System.Text.Json.Serialization;

namespace QuickScan.Core;

public record LoadResult(IReadOnlyList<ScanButton> Buttons, bool UsedBackup);

/// <summary>Keeps the user's buttons in a file, with a backup of the previous version.</summary>
public class ButtonStore(string folder, Action<TimeSpan>? wait = null)
{
    const int ReadAttempts = 5;
    static readonly TimeSpan RetryDelay = TimeSpan.FromMilliseconds(200);
    static readonly JsonSerializerOptions Options = new() { WriteIndented = true, Converters = { new JsonStringEnumConverter() } };

    readonly string main = Path.Combine(folder, "buttons.json");
    readonly string backup = Path.Combine(folder, "buttons.backup.json");

    /// <summary>Throws if the file exists but can't be read. Don't save in that case: it would replace good buttons.</summary>
    public LoadResult Load()
    {
        if (Read(main) is { } buttons) return new(buttons, false);
        if (Read(backup) is not { } older) return new([], false);
        try { File.Copy(backup, main); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        return new(older, true);
    }

    public void Save(IReadOnlyList<ScanButton> buttons)
    {
        Directory.CreateDirectory(folder);
        var temporary = main + ".tmp";
        File.WriteAllText(temporary, JsonSerializer.Serialize(buttons, Options));
        if (File.Exists(main)) File.Replace(temporary, main, backup);
        else File.Move(temporary, main);
    }

    List<ScanButton>? Read(string path)
    {
        if (!File.Exists(path)) return null;
        try
        {
            if (JsonSerializer.Deserialize<List<ScanButton>>(ReadText(path), Options) is { } buttons) return buttons;
        }
        catch (JsonException) { }
        // Set the damaged file aside instead of deleting it or letting the next save overwrite it.
        File.Move(path, path + ".damaged", true);
        return null;
    }

    /// <summary>Waits a moment if a backup or antivirus program has the file open.</summary>
    string ReadText(string path)
    {
        for (var attempt = 1; ; attempt++)
        {
            try { return File.ReadAllText(path); }
            catch (Exception e) when ((e is IOException or UnauthorizedAccessException) && attempt < ReadAttempts) { (wait ?? Thread.Sleep)(RetryDelay); }
        }
    }
}
