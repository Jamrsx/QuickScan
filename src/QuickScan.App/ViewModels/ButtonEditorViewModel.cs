using CommunityToolkit.Mvvm.ComponentModel;
using QuickScan.Core;

namespace QuickScan.App.ViewModels;

public record Option<T>(T Value, string Label);

/// <summary>The settings panel for one button.</summary>
public partial class ButtonEditorViewModel : ObservableObject
{
    static readonly int[] OfferedResolutions = [100, 150, 200, 300, 400, 600];

    const int FirstIcons = 16;

    readonly ScanButton original;
    readonly IReadOnlyList<ScanButton> others;
    readonly TimeProvider time;
    bool fileNameEdited, dateEdited, applying;

    public ButtonEditorViewModel(ScanButton button, bool isNew, IReadOnlyList<ScanButton> others, ScannerCapabilities? scanner, TimeProvider time)
    {
        original = button;
        this.others = others;
        this.time = time;
        IsNew = isNew;
        applying = true;
        (Type, Name, FileName, InsertDate, AskName) = (button.Type, button.Name, button.FileName, button.InsertDate, button.AskName);
        ColorPicker = new ColorPickerViewModel(button.ColorKey);
        (IconKey, Folder, Replace) = (button.IconKey, button.Folder, button.OnExists == ExistsAction.Replace);
        (Dpi, Color, Paper, TwoSided) = (button.Scan.Dpi, button.Scan.Color, button.Scan.Paper, button.Scan.TwoSided);
        (Brightness, Contrast) = (button.Scan.Brightness, button.Scan.Contrast);
        (StartWait, FinishWait) = (button.StartWaitSeconds, button.FinishWaitSeconds);
        FileTypes = FileTypesFor(Type);
        FileType = button.FileType;
        applying = false;
        fileNameEdited = dateEdited = !isNew;

        // The saved resolution stays available even if the connected scanner lacks it.
        Resolutions = OfferedResolutions
            .Where(r => scanner is null || scanner.Resolutions.Contains(r) || (!isNew && r == Dpi))
            .Select(r => new Option<int>(r, $"{r} dpi")).ToList();
        ShowTwoSided = scanner is null || scanner.TwoSided || TwoSided;
    }

    public bool IsNew { get; }
    public string Title => IsNew ? "New button" : $"{original.Name} settings";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowAskName), nameof(ShowStartWait), nameof(ShowFinishWait), nameof(ShowExistsChoice), nameof(TypeHelp))]
    public partial ButtonType Type { get; set; }

    [ObservableProperty] public partial string Name { get; set; } = "";
    [ObservableProperty] public partial string FileName { get; set; } = "";
    [ObservableProperty] public partial bool InsertDate { get; set; }
    [ObservableProperty] public partial bool AskName { get; set; }
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SelectedIcon))]
    public partial string IconKey { get; set; } = "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShownIcons), nameof(SelectedIcon), nameof(ShowIconsText))]
    public partial bool ShowAllIcons { get; set; }

    [ObservableProperty] public partial IReadOnlyList<Option<FileType>> FileTypes { get; private set; } = [];
    [ObservableProperty] public partial FileType FileType { get; set; }
    [ObservableProperty] public partial string Folder { get; set; } = "";
    [ObservableProperty] public partial bool Replace { get; set; }
    [ObservableProperty] public partial int Dpi { get; set; }
    [ObservableProperty] public partial ColorMode Color { get; set; }
    [ObservableProperty] public partial PaperSize Paper { get; set; }
    [ObservableProperty] public partial bool TwoSided { get; set; }
    [ObservableProperty] public partial int Brightness { get; set; }
    [ObservableProperty] public partial int Contrast { get; set; }
    [ObservableProperty] public partial int StartWait { get; set; }
    [ObservableProperty] public partial int FinishWait { get; set; }

    public IReadOnlyList<Option<int>> Resolutions { get; }
    public bool ShowTwoSided { get; }

    public IReadOnlyList<Option<ButtonType>> Types { get; } =
    [
        new(ButtonType.Normal, "Normal scan"),
        new(ButtonType.AutoContinuous, "Auto Continuous Scan"),
        new(ButtonType.AutoIndividual, "Auto Individual Scan"),
    ];

    public IReadOnlyList<Option<ColorMode>> Colors { get; } =
        [new(ColorMode.Color, "Color"), new(ColorMode.Grayscale, "Grayscale"), new(ColorMode.BlackAndWhite, "Black and white")];

    public IReadOnlyList<Option<PaperSize>> Papers { get; } =
        [new(PaperSize.A4, "A4"), new(PaperSize.Letter, "Letter"), new(PaperSize.Legal, "Legal")];

    public IReadOnlyList<string> ColorKeys { get; } = Appearance.ColorKeys;
    public ColorPickerViewModel ColorPicker { get; }

    /// <summary>The first icons, plus the button's own if it's a later one.</summary>
    public IReadOnlyList<string> ShownIcons => ShowAllIcons ? Appearance.IconKeys
        : Appearance.IconKeys.Where((key, i) => i < FirstIcons || key == original.IconKey || key == IconKey).ToList();

    public string ShowIconsText => ShowAllIcons ? "Show fewer icons" : $"Show all {Appearance.IconKeys.Count} icons";

    /// <summary>The list sets null while its items are replaced, which must not lose the icon.</summary>
    public string? SelectedIcon { get => IconKey; set { if (value is not null) IconKey = value; } }

    public bool ShowAskName => Type == ButtonType.Normal;
    public bool ShowStartWait => Type != ButtonType.Normal;
    public bool ShowFinishWait => Type == ButtonType.AutoContinuous;
    public bool ShowExistsChoice => Type != ButtonType.AutoIndividual;

    public string TypeHelp => Type switch
    {
        ButtonType.AutoContinuous => "Feed paper and it scans by itself. All pages go into one document.",
        ButtonType.AutoIndividual => "Feed paper and it scans by itself. Every sheet is saved as its own file.",
        _ => "Click the button to scan the loaded paper.",
    };

    public string? FileNameError => FileNamer.Validate(FileName, InsertDate);

    public string Preview => FileNameError is not null ? "" :
        Path.GetFileName(FileNamer.PagePath("", FileNamer.BaseName(FileName, InsertDate, DateOnly.FromDateTime(time.GetLocalNow().DateTime)), FileType, 1));

    public string? ConflictWarning
    {
        get
        {
            var mine = ToButton();
            var other = others.FirstOrDefault(b => b.Id != mine.Id && SameFile(b, mine) && (Replaces(b) || Replaces(mine)));
            return other is null ? null : $"\"{other.Name}\" saves to the same file, so one can replace the other's scans.";
        }
    }

    public bool CanSave => !string.IsNullOrWhiteSpace(Name) && !string.IsNullOrWhiteSpace(Folder) && FileNameError is null;

    public ScanButton ToButton() => original with
    {
        Type = Type,
        Name = Name.Trim(),
        ColorKey = ColorPicker.Key,
        IconKey = IconKey,
        FileName = FileName,
        InsertDate = InsertDate,
        AskName = AskName && Type == ButtonType.Normal,
        FileType = FileType,
        Folder = Folder.Trim(),
        OnExists = Replace && Type != ButtonType.AutoIndividual ? ExistsAction.Replace : ExistsAction.KeepBoth,
        Scan = new ScanSettings(Dpi, Color, Paper, TwoSided, Math.Clamp(Brightness, -50, 50), Math.Clamp(Contrast, -50, 50)),
        StartWaitSeconds = Math.Clamp(StartWait, 1, 30),
        FinishWaitSeconds = Math.Clamp(FinishWait, 3, 120),
    };

    partial void OnNameChanged(string value) => ApplySuggestedName();
    partial void OnFileNameChanged(string value) { if (!applying) fileNameEdited = true; RefreshChecks(); }
    partial void OnInsertDateChanged(bool value) { if (!applying) dateEdited = true; RefreshChecks(); }
    partial void OnFileTypeChanged(FileType value) => RefreshChecks();
    partial void OnFolderChanged(string value) => RefreshChecks();
    partial void OnReplaceChanged(bool value) => RefreshChecks();

    partial void OnTypeChanged(ButtonType value)
    {
        if (applying) return;
        var wanted = FileType;
        FileTypes = FileTypesFor(value);
        FileType = FileTypes.Any(o => o.Value == wanted) ? wanted : FileType.Pdf;
        OnPropertyChanged(nameof(FileType)); // the list was replaced, so its selection must be set again
        ApplySuggestedName();
    }

    /// <summary>Until the user edits them, the file name follows the button name, or is only the date for individual scans.</summary>
    void ApplySuggestedName()
    {
        if (applying) return;
        applying = true;
        if (!fileNameEdited) FileName = Type == ButtonType.AutoIndividual ? "" : Name.Trim();
        if (!dateEdited) InsertDate = Type == ButtonType.AutoIndividual;
        applying = false;
        RefreshChecks();
    }

    void RefreshChecks()
    {
        if (applying) return;
        OnPropertyChanged(nameof(FileNameError));
        OnPropertyChanged(nameof(Preview));
        OnPropertyChanged(nameof(ConflictWarning));
        OnPropertyChanged(nameof(CanSave));
    }

    static IReadOnlyList<Option<FileType>> FileTypesFor(ButtonType type) =>
        (type == ButtonType.AutoContinuous ? [FileType.Pdf, FileType.Tiff] : Enum.GetValues<FileType>())
        .Select(t => new Option<FileType>(t, Messages.TypeName(t))).ToList();

    static bool Replaces(ScanButton b) => b.OnExists == ExistsAction.Replace && b.Type != ButtonType.AutoIndividual;

    static bool SameFile(ScanButton a, ScanButton b) =>
        a.FileType == b.FileType && a.InsertDate == b.InsertDate
        && a.FileName.Equals(b.FileName, StringComparison.OrdinalIgnoreCase)
        && Normalize(a.Folder).Equals(Normalize(b.Folder), StringComparison.OrdinalIgnoreCase);

    static string Normalize(string folder) => folder.Trim().Replace('/', '\\').TrimEnd('\\');
}
