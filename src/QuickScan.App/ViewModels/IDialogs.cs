using QuickScan.Core;

namespace QuickScan.App.ViewModels;

public enum SaveChoice { TryAgain, SaveCopy, OtherFolder, Discard }
public enum CloseChoice { Save, Discard, GoBack }

/// <summary>Everything the app asks or shows outside the main window's own content.</summary>
public interface IDialogs
{
    Task ShowMessageAsync(string title, string message);
    Task<bool> ConfirmAsync(string title, string message, string confirmText);
    /// <summary>Returns the file name for one scan, or null if the user backed out.</summary>
    Task<string?> AskNameAsync(ScanButton button);
    Task<SaveChoice> AskSaveProblemAsync(Exception error);
    Task<CloseChoice> AskCloseAsync(int pages);
    string? PickFolder(string current);
    void Open(string path);
}
