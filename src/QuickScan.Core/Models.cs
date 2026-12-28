namespace QuickScan.Core;

public enum ButtonType { Normal, AutoContinuous, AutoIndividual, Group }
public enum FileType { Pdf, Jpeg, Png, Tiff }
public enum ExistsAction { Replace, KeepBoth }
public enum ColorMode { Color, Grayscale, BlackAndWhite }
public enum PaperSize { A4, Letter, Legal, Auto }

public record ScanSettings(int Dpi, ColorMode Color, PaperSize Paper, bool TwoSided, int Brightness, int Contrast);

/// <summary>One scanned side of a sheet, kept as an image file until it is saved.</summary>
public record ScannedPage(string ImagePath, int Dpi);

public record ScanButton
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public ButtonType Type { get; init; }
    public string Name { get; init; } = "";
    public string ColorKey { get; init; } = "Blue";
    public string IconKey { get; init; } = "Document";
    public string FileName { get; init; } = "";
    public bool InsertDate { get; init; }
    public bool AskName { get; init; }
    public FileType FileType { get; init; } = FileType.Pdf;
    public string Folder { get; init; } = "";
    public ExistsAction OnExists { get; init; } = ExistsAction.KeepBoth;
    public ScanSettings Scan { get; init; } = new(300, ColorMode.Color, PaperSize.A4, false, 0, 0);
    public int StartWaitSeconds { get; init; } = 2;
    public int FinishWaitSeconds { get; init; } = 10;
    /// <summary>Only for a group: it turns itself off after this time without paper.</summary>
    public int StopWaitSeconds { get; init; } = 10;
    /// <summary>Only for a group: the buttons whose documents are scanned, in order.</summary>
    public IReadOnlyList<Guid>? Steps { get; init; }

    public static ScanButton CreateDefault(ButtonType type) => new()
    {
        Type = type,
        InsertDate = type == ButtonType.AutoIndividual,
        Folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "Scans"),
    };
}
