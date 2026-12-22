using System.ComponentModel;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using QuickScan.App.ViewModels;
using QuickScan.Core;
using Wpf.Ui.Controls;
using TextBlock = System.Windows.Controls.TextBlock;
using TextBox = Wpf.Ui.Controls.TextBox;

namespace QuickScan.App.Views;

public sealed class WpfDialogs : IDialogs
{
    // Only one dialog can be open at a time; later ones wait.
    readonly SemaphoreSlim one = new(1, 1);

    public ContentDialogHost? Host { get; set; }

    public Task ShowMessageAsync(string title, string message) => ShowAsync(title, message, null, null, "OK");

    public async Task<bool> ConfirmAsync(string title, string message, string confirmText) =>
        await ShowAsync(title, message, confirmText, null, "Go back") == ContentDialogResult.Primary;

    public async Task<CloseChoice> AskCloseAsync(int pages) =>
        await ShowAsync("Save before closing?", $"You have {Messages.Pages(pages)} that are not saved yet.".Replace("1 page that are", "1 page that is"), "Save", "Discard", "Go back") switch
        {
            ContentDialogResult.Primary => CloseChoice.Save,
            ContentDialogResult.Secondary => CloseChoice.Discard,
            _ => CloseChoice.GoBack,
        };

    public async Task<SaveChoice> AskSaveProblemAsync(Exception error)
    {
        if (error is TargetInUseException inUse)
        {
            return await ShowAsync("File is open", $"{Path.GetFileName(inUse.File)} is open in another program. Close it, then try again. Your scan is safe.",
                "Try again", "Save as a copy", "Discard scan") switch
            {
                ContentDialogResult.Primary => SaveChoice.TryAgain,
                ContentDialogResult.Secondary => SaveChoice.SaveCopy,
                _ => SaveChoice.Discard,
            };
        }
        var message = error is FolderUnavailableException missing
            ? $"{missing.Folder} can't be reached. Connect the drive, or choose another folder. Your scan is safe."
            : "The file couldn't be saved. Check that the disk isn't full, or choose another folder. Your scan is safe.";
        return await ShowAsync("Scan not saved yet", message, "Try again", "Choose another folder", "Discard scan") switch
        {
            ContentDialogResult.Primary => SaveChoice.TryAgain,
            ContentDialogResult.Secondary => SaveChoice.OtherFolder,
            _ => SaveChoice.Discard,
        };
    }

    public async Task<string?> AskNameAsync(ScanButton button)
    {
        var box = new TextBox { Text = button.FileName, MinWidth = 320 };
        System.Windows.Automation.AutomationProperties.SetName(box, "File name");
        var note = new TextBlock { Margin = new Thickness(0, 8, 0, 0), TextWrapping = TextWrapping.Wrap };
        note.SetResourceReference(TextBlock.ForegroundProperty, "TextFillColorPrimaryBrush");
        var panel = new StackPanel { Children = { box, note } };

        var result = await ShowAsync("Name this scan", panel, "Scan", null, "Go back", dialog =>
        {
            void Check()
            {
                var problem = FileNamer.Validate(box.Text, button.InsertDate);
                dialog.IsPrimaryButtonEnabled = problem is null;
                note.Text = problem ?? "Saves as " + Path.GetFileName(FileNamer.PagePath("",
                    FileNamer.BaseName(box.Text, button.InsertDate, DateOnly.FromDateTime(DateTime.Now)), button.FileType, 1));
            }
            box.TextChanged += (_, _) => Check();
            box.Loaded += (_, _) => { box.Focus(); box.SelectAll(); };
            Check();
        });
        return result == ContentDialogResult.Primary ? box.Text : null;
    }

    public string? PickFolder(string current)
    {
        var dialog = new OpenFolderDialog { Title = "Choose where to save scans" };
        if (Directory.Exists(current)) dialog.InitialDirectory = current;
        return dialog.ShowDialog() == true ? dialog.FolderName : null;
    }

    public void Open(string path)
    {
        try { Process.Start(new ProcessStartInfo(path) { UseShellExecute = true }); }
        catch (Exception e) when (e is Win32Exception or FileNotFoundException)
        {
            _ = ShowMessageAsync("Can't open this", "It may have been moved or deleted, or no app is set up to open it.");
        }
    }

    async Task<ContentDialogResult> ShowAsync(string title, object content, string? primary, string? secondary, string close, Action<ContentDialog>? prepare = null)
    {
        await one.WaitAsync();
        try
        {
            if (content is string text) content = new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap, MaxWidth = 420 };
            var dialog = new ContentDialog(Host)
            {
                Title = title,
                Content = content,
                PrimaryButtonText = primary ?? "",
                SecondaryButtonText = secondary ?? "",
                CloseButtonText = close,
                DefaultButton = primary is null ? ContentDialogButton.Close : ContentDialogButton.Primary,
            };
            prepare?.Invoke(dialog);
            return await dialog.ShowAsync(CancellationToken.None);
        }
        finally { one.Release(); }
    }
}
