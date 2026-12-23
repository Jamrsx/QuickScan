using System.Globalization;

namespace QuickScan.App.ViewModels;

/// <summary>The colors and icons a button can have. The keys are stored with the button, so never rename one. A color can also be a code like #2B7CD3.</summary>
public static class Appearance
{
    const string DefaultColor = "Blue";

    public static IReadOnlyDictionary<string, string> Colors { get; } = new Dictionary<string, string>
    {
        ["Blue"] = "#2B7CD3",
        ["Sky"] = "#0284C7",
        ["Cyan"] = "#0E7C95",
        ["Teal"] = "#0F8A83",
        ["Green"] = "#2E8B45",
        ["Lime"] = "#5B8C0A",
        ["Olive"] = "#7A7A1E",
        ["Yellow"] = "#FACC15",
        ["Amber"] = "#B7791F",
        ["Orange"] = "#C75B12",
        ["Coral"] = "#E0563F",
        ["Red"] = "#C8373F",
        ["Crimson"] = "#A3123A",
        ["Pink"] = "#D6408A",
        ["Magenta"] = "#B0309C",
        ["Purple"] = "#7F56C5",
        ["Violet"] = "#5B3FC4",
        ["Indigo"] = "#4150C0",
        ["Navy"] = "#1E3A6E",
        ["Brown"] = "#7A4B2A",
        ["Tan"] = "#A67C52",
        ["Gray"] = "#6B7280",
        ["Slate"] = "#3F4B5C",
        ["Black"] = "#1B1B1F",
    };

    /// <summary>Icon key to the name of a Fluent icon. The first ones are shown before the user asks for all.</summary>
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
        ["Receipt"] = "Receipt24",
        ["ID card"] = "ContactCard24",
        ["Certificate"] = "Certificate24",
        ["Signature"] = "Signature24",
        ["Bank"] = "BuildingBank24",
        ["Mail"] = "Mail24",
        // Documents
        ["PDF"] = "DocumentPdf24",
        ["Copy"] = "DocumentCopy24",
        ["Open folder"] = "FolderOpen24",
        ["Clipboard"] = "Clipboard24",
        ["Checklist"] = "ClipboardTask24",
        ["Form"] = "ClipboardTextLtr24",
        ["Book"] = "Book24",
        ["Open book"] = "BookOpen24",
        ["Notebook"] = "Notebook24",
        ["News"] = "News24",
        ["Inbox"] = "MailInbox24",
        ["Attachment"] = "Attach24",
        ["Archive"] = "Archive24",
        ["Table"] = "Table24",
        ["Chart"] = "ChartMultiple24",
        ["Pie chart"] = "DataPie24",
        ["Pen"] = "Pen24",
        ["Bookmark"] = "Bookmark24",
        ["Tag"] = "Tag24",
        ["Ticket"] = "TicketDiagonal24",
        // Money and shopping
        ["Payment"] = "Payment24",
        ["Wallet"] = "Wallet24",
        ["Savings"] = "Savings24",
        ["Calculator"] = "Calculator24",
        ["Cart"] = "Cart24",
        ["Shopping bag"] = "ShoppingBag24",
        ["Gift"] = "Gift24",
        ["Box"] = "Box24",
        ["Barcode"] = "BarcodeScanner24",
        ["QR code"] = "QrCode24",
        // People and work
        ["People"] = "People24",
        ["Team"] = "PeopleTeam24",
        ["Add person"] = "PersonAdd24",
        ["Handshake"] = "Handshake24",
        ["Briefcase"] = "Briefcase24",
        ["Law"] = "Gavel24",
        ["Scales"] = "Scales24",
        ["School"] = "HatGraduation24",
        ["Office"] = "Building24",
        ["Government"] = "BuildingGovernment24",
        ["Shop"] = "BuildingShop24",
        ["Factory"] = "BuildingFactory24",
        // Health
        ["Doctor"] = "Stethoscope24",
        ["Heartbeat"] = "HeartPulse24",
        ["Medicine"] = "Pill24",
        ["Laboratory"] = "Beaker24",
        // Travel
        ["Truck"] = "VehicleTruck24",
        ["Bus"] = "VehicleBus24",
        ["Ship"] = "VehicleShip24",
        ["Bicycle"] = "VehicleBicycle24",
        ["Airplane"] = "Airplane24",
        ["Location"] = "Location24",
        ["Map"] = "Map24",
        ["Globe"] = "Globe24",
        // Things
        ["Calendar"] = "CalendarLtr24",
        ["Clock"] = "Clock24",
        ["Phone"] = "Phone24",
        ["Computer"] = "Desktop24",
        ["Laptop"] = "Laptop24",
        ["Camera"] = "Camera24",
        ["Video"] = "VideoClip24",
        ["Printer"] = "Print24",
        ["Scanner"] = "ScanText24",
        ["Wrench"] = "Wrench24",
        ["Toolbox"] = "Toolbox24",
        ["Settings"] = "Settings24",
        ["Key"] = "Key24",
        ["Lock"] = "LockClosed24",
        ["Shield"] = "Shield24",
        ["Paint"] = "PaintBrush24",
        ["Food"] = "Food24",
        ["Coffee"] = "DrinkCoffee24",
        ["Umbrella"] = "Umbrella24",
        // Signs
        ["Check"] = "CheckmarkCircle24",
        ["Warning"] = "Warning24",
        ["Info"] = "Info24",
        ["Flag"] = "Flag24",
        ["Heart"] = "Heart24",
        ["Trophy"] = "Trophy24",
        ["Idea"] = "Lightbulb24",
        ["Lightning"] = "Flash24",
        ["Fire"] = "Fire24",
        ["Water"] = "Drop24",
        ["Leaf"] = "LeafOne24",
        ["Sun"] = "WeatherSunny24",
        ["Dog"] = "AnimalDog24",
        ["Sport"] = "SportSoccer24",
        ["Game"] = "Games24",
    };

    public static IReadOnlyList<string> ColorKeys { get; } = Colors.Keys.ToList();
    public static IReadOnlyList<string> IconKeys { get; } = Icons.Keys.ToList();

    /// <summary>The code of a color name or code. Blue if it's neither, for example from a newer version.</summary>
    public static string Hex(string? key) => Colors.GetValueOrDefault(key ?? "") ?? ParseHex(key) ?? Colors[DefaultColor];

    /// <summary>Null unless the text is a complete code, with or without #.</summary>
    public static string? ParseHex(string? text)
    {
        var digits = (text ?? "").Trim().TrimStart('#');
        return digits.Length == 6 && digits.All(char.IsAsciiHexDigit) ? "#" + digits.ToUpperInvariant() : null;
    }

    /// <summary>True if a white icon would be hard to see on this color (contrast below 3 to 1).</summary>
    public static bool NeedsDarkIcon(string? key)
    {
        var (r, g, b) = Channels(Hex(key));
        return 1.05 / (0.2126 * Linear(r) + 0.7152 * Linear(g) + 0.0722 * Linear(b) + 0.05) < 3;

        static double Linear(double c) => c <= 0.04045 ? c / 12.92 : Math.Pow((c + 0.055) / 1.055, 2.4);
    }

    /// <summary>Hue from 0 to 360, saturation and brightness from 0 to 1.</summary>
    public static (double Hue, double Saturation, double Brightness) ToWheel(string hex)
    {
        var (r, g, b) = Channels(hex);
        var max = Math.Max(r, Math.Max(g, b));
        var range = max - Math.Min(r, Math.Min(g, b));
        var hue = range == 0 ? 0 : max == r ? (g - b) / range : max == g ? 2 + (b - r) / range : 4 + (r - g) / range;
        return ((hue * 60 + 360) % 360, max == 0 ? 0 : range / max, max);
    }

    public static string FromWheel(double hue, double saturation, double brightness)
    {
        return $"#{Channel(5):X2}{Channel(3):X2}{Channel(1):X2}";

        int Channel(int n)
        {
            var k = (n + hue / 60) % 6;
            return (int)Math.Round(255 * brightness * (1 - saturation * Math.Clamp(Math.Min(k, 4 - k), 0, 1)), MidpointRounding.AwayFromZero);
        }
    }

    static (double R, double G, double B) Channels(string hex)
    {
        var value = int.Parse(hex.AsSpan(1), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
        return ((value >> 16) / 255.0, (value >> 8 & 255) / 255.0, (value & 255) / 255.0);
    }
}
