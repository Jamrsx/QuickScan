using System.Text.Json;
using System.Text.Json.Serialization;

namespace QuickScan.Core;

public record LoadResult(IReadOnlyList<ScanButton> Buttons, bool UsedBackup);

/// <summary>Keeps the user's buttons in a file, with a backup of the previous version.</summary>
public class ButtonStore(string folder)
{
    static readonly JsonSerializerOptions Options = new() { WriteIndented = true, Converters = { new JsonStringEnumConverter() } };

    readonly string main = Path.Combine(folder, "buttons.json");
    readonly string backup = Path.Combine(folder, "buttons.backup.json");

    public LoadResult Load()
    {
        if (Read(main) is { } buttons) return new(buttons, false);
        if (Read(backup) is { } older) return new(older, true);
        return new([], false);
    }

    public void Save(IReadOnlyList<ScanButton> buttons)
    {
        Directory.CreateDirectory(folder);
        var temporary = main + ".tmp";
        File.WriteAllText(temporary, JsonSerializer.Serialize(buttons, Options));
        if (File.Exists(main)) File.Replace(temporary, main, backup);
        else File.Move(temporary, main);
    }

    static List<ScanButton>? Read(string path)
    {
        if (!File.Exists(path)) return null;
        try
        {
            if (JsonSerializer.Deserialize<List<ScanButton>>(File.ReadAllText(path), Options) is { } buttons) return buttons;
        }
        catch (JsonException) { }
        // Set the damaged file aside instead of deleting it or letting the next save overwrite it.
        File.Move(path, path + ".damaged", true);
        return null;
    }
}
