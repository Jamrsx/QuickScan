using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace QuickScan.App.ViewModels;

/// <summary>The part of the window that a tutorial step points at.</summary>
public enum TutorialTarget { None, Scanner, NewButton, Settings, FirstButton, Help }

public record TutorialStep(TutorialTarget Target, string Title, string Text);

/// <summary>A short tour of the app. It opens by itself once, and after that only with the help button.</summary>
public partial class TutorialViewModel(string folder) : ObservableObject
{
    static readonly TutorialStep[] Steps =
    [
        new(TutorialTarget.None, "Welcome to QuickScan",
            "This short tour shows how to scan. It takes about a minute."),
        new(TutorialTarget.Scanner, "Check your scanner",
            "A green dot and \"Ready\" mean you can scan. If the dot is red, check the USB cable and turn the scanner on."),
        new(TutorialTarget.NewButton, "Make a button",
            "Make one button for each kind of document, for example LRV or Disclosure. You add them here."),
        new(TutorialTarget.Settings, "Choose its settings",
            "Give it a name, a file type and a folder. Choose if a new scan replaces the old file or keeps both. With the paper size set to Auto, the page fits the paper.\n\nYou set this once. The button remembers it."),
        new(TutorialTarget.FirstButton, "Scan",
            "Load your paper, then click the button. The file is saved in its folder, and you can open it at the bottom of the window.\n\nThe gear changes the settings. The three dots have more, such as Delete."),
        new(TutorialTarget.None, "Scan without clicking",
            "Choose another type in a button's settings, then use its switch to turn it on:\n\n•  Auto Continuous: all pages go in one document.\n•  Auto Individual: every sheet is its own file."),
        new(TutorialTarget.None, "Scan a set in order",
            "A Group scans several of your buttons, one document at a time. The button shows which document to feed next. Wait for that name before you feed it.\n\nIt stops after the last document, or when no paper is fed."),
        new(TutorialTarget.Help, "That's it",
            "This button shows the tour again."),
    ];

    readonly string file = Path.Combine(folder, "tutorial.txt");
    bool seen;

    [ObservableProperty] public partial bool IsOpen { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Target), nameof(Title), nameof(Text), nameof(Progress), nameof(CanGoBack), nameof(IsLast), nameof(NextText))]
    public partial int Index { get; private set; }

    public int StepCount => Steps.Length;
    public TutorialTarget Target => Steps[Index].Target;
    public string Title => Steps[Index].Title;
    public string Text => Steps[Index].Text;
    public string Progress => $"{Index + 1} of {StepCount}";
    public bool CanGoBack => Index > 0;
    public bool IsLast => Index == StepCount - 1;
    public string NextText => IsLast ? "Done" : "Next";

    public void StartIfNew()
    {
        if (!seen && !File.Exists(file)) Start();
    }

    [RelayCommand]
    void Start()
    {
        Index = 0;
        IsOpen = true;
    }

    [RelayCommand]
    void Next()
    {
        if (IsLast) Close();
        else Index++;
    }

    [RelayCommand]
    void Back()
    {
        if (CanGoBack) Index--;
    }

    [RelayCommand]
    void Close()
    {
        IsOpen = false;
        seen = true;
        try
        {
            Directory.CreateDirectory(folder);
            File.WriteAllText(file, "seen");
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // It opens again next time.
        }
    }
}
