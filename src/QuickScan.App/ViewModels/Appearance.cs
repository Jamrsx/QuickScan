namespace QuickScan.App.ViewModels;

/// <summary>The colors and icons a button can have. The keys are stored with the button.</summary>
public static class Appearance
{
    public static IReadOnlyDictionary<string, string> Colors { get; } = new Dictionary<string, string>
    {
        ["Blue"] = "#2B7CD3",
        ["Teal"] = "#0F8A83",
        ["Green"] = "#2E8B45",
        ["Orange"] = "#C75B12",
        ["Red"] = "#C8373F",
        ["Purple"] = "#7F56C5",
        ["Gray"] = "#6B7280",
    };

    /// <summary>Icon key to the name of a Fluent icon.</summary>
    public static IReadOnlyDictionary<string, string> Icons { get; } = new Dictionary<string, string>
    {
        ["Document"] = "Document24",
        ["Stack"] = "DocumentMultiple24",
        ["Contract"] = "DocumentText24",
        ["Folder"] = "Folder24",
        ["Person"] = "Person24",
        ["Money"] = "Money24",
        ["Home"] = "Home24",
        ["Car"] = "VehicleCar24",
        ["Image"] = "Image24",
        ["Star"] = "Star24",
    };

    public static IReadOnlyList<string> ColorKeys { get; } = Colors.Keys.ToList();
    public static IReadOnlyList<string> IconKeys { get; } = Icons.Keys.ToList();
}
