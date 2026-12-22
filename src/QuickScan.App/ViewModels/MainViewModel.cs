using System.Collections.ObjectModel;
using System.Windows.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using QuickScan.Core;

namespace QuickScan.App.ViewModels;

public record ScanResultViewModel(string FileName, string Folder, string FirstFile, BitmapSource? Preview);

public partial class MainViewModel : ObservableObject
{
    readonly IScanner scanner;
    readonly ButtonStore store;
    readonly TimeProvider time;
    readonly IDialogs dialogs;
    readonly ScanRunner runner;
    readonly AutoScanController auto;
    readonly SynchronizationContext? ui = SynchronizationContext.Current;
    CancellationTokenSource? scan;
    ScannerCapabilities? capabilities;
    string? capabilitiesOf;
    bool refreshing, solvingAutoSave;

    public MainViewModel(IScanner scanner, ButtonStore store, DocumentSaver saver, TimeProvider time, IDialogs dialogs)
    {
        (this.scanner, this.store, this.time, this.dialogs) = (scanner, store, time, dialogs);
        runner = new ScanRunner(scanner, saver, time);
        auto = new AutoScanController(scanner, saver, time);
        auto.Changed += () => OnUi(ShowAuto);
        auto.Saved += result => OnUi(() => ShowResult(result));
    }

    public ObservableCollection<ButtonCardViewModel> Cards { get; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasSeveralScanners))]
    public partial IReadOnlyList<ScannerInfo> Scanners { get; private set; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsConnected), nameof(StatusText))]
    public partial ScannerInfo? SelectedScanner { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(StatusText))]
    public partial bool IsScanning { get; private set; }

    [ObservableProperty] public partial ButtonEditorViewModel? Editor { get; private set; }
    [ObservableProperty] public partial ScanResultViewModel? Result { get; private set; }

    public bool IsConnected => SelectedScanner is not null;
    public bool HasSeveralScanners => Scanners.Count > 1;
    public string StatusText => !IsConnected ? "Not connected" : IsScanning ? "Scanning" : "Ready";
    public int UnsavedPageCount => auto.HasUnsavedPages ? auto.Unsaved?.PageCount ?? auto.PageCount : 0;

    public async Task InitializeAsync()
    {
        var loaded = store.Load();
        foreach (var button in loaded.Buttons) Cards.Add(new ButtonCardViewModel(button));
        await RefreshScannersAsync();
        if (loaded.UsedBackup)
            await dialogs.ShowMessageAsync("Buttons restored", "Your button settings were damaged, so the last backup was used. Check that your buttons are correct.");
    }

    public async Task RefreshScannersAsync()
    {
        if (refreshing || IsScanning) return;
        refreshing = true;
        try
        {
            var found = await scanner.ListAsync();
            if (!found.SequenceEqual(Scanners))
            {
                var chosen = SelectedScanner;
                Scanners = found;
                SelectedScanner = found.FirstOrDefault(s => s.Id == chosen?.Id) ?? found.FirstOrDefault();
            }
        }
        catch (Exception) { (Scanners, SelectedScanner) = ([], null); }
        finally { refreshing = false; }
    }

    /// <summary>Drives auto scan. Call about twice a second.</summary>
    public async Task TickAsync()
    {
        await auto.TickAsync();
        ShowAuto();
        await SolveAutoSaveProblemAsync();
    }

    // Normal scans

    [RelayCommand]
    Task ScanAsync(ButtonCardViewModel card) => ScanAsync(card, card.Button.AskName);

    [RelayCommand]
    Task ScanWithNameAsync(ButtonCardViewModel card) => ScanAsync(card, true);

    [RelayCommand]
    void CancelScan() => scan?.Cancel();

    async Task ScanAsync(ButtonCardViewModel card, bool askName)
    {
        if (scan is not null) return;
        if (auto.Active is { } active)
        {
            await dialogs.ShowMessageAsync("Auto scan is on", $"Turn off \"{active.Name}\" before you use another button.");
            return;
        }
        if (SelectedScanner is not { } device)
        {
            await dialogs.ShowMessageAsync("No scanner", Messages.For(ScannerProblem.NotConnected));
            return;
        }

        using var cancel = scan = new CancellationTokenSource();
        try
        {
            string? name = null;
            if (askName && (name = await dialogs.AskNameAsync(card.Button)) is null) return;
            Result = null;
            IsScanning = card.IsScanning = true;
            card.ShowScanProgress(0);
            try
            {
                var progress = new PageProgress(pages => OnUi(() => { if (card.IsScanning) card.ShowScanProgress(pages); }));
                ShowResult(await runner.RunAsync(device.Id, card.Button, name, progress, cancel.Token));
            }
            catch (Exception e) when (runner.Unsaved is not null)
            {
                ShowStopped();
                await SolveSaveProblemAsync(e);
            }
        }
        catch (OperationCanceledException) { }
        catch (ScannerException e)
        {
            ShowStopped();
            await dialogs.ShowMessageAsync(e.Problem == ScannerProblem.NoPaper ? "No paper" : "Scan stopped", Messages.For(e.Problem));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            ShowStopped();
            await dialogs.ShowMessageAsync("Scan stopped", "The scan couldn't be stored on this PC. Check that the disk isn't full, then scan again.");
        }
        finally
        {
            scan = null;
            ShowStopped();
        }

        void ShowStopped()
        {
            IsScanning = card.IsScanning = false;
            card.StatusText = "";
        }
    }

    async Task SolveSaveProblemAsync(Exception error)
    {
        while (await AskHowToSaveAsync(error) is { } answer)
        {
            try
            {
                ShowResult(await runner.RetrySaveAsync(answer.Folder, answer.AsCopy));
                return;
            }
            catch (Exception e) { error = e; }
        }
        runner.DiscardUnsaved();
    }

    /// <summary>Asks until there is something to try. Returns null once the user confirms losing the scan.</summary>
    async Task<(string? Folder, bool AsCopy)?> AskHowToSaveAsync(Exception error)
    {
        while (true)
        {
            switch (await dialogs.AskSaveProblemAsync(error))
            {
                case SaveChoice.TryAgain: return (null, false);
                case SaveChoice.SaveCopy: return (null, true);
                case SaveChoice.OtherFolder when dialogs.PickFolder("") is { } folder: return (folder, false);
                case SaveChoice.Discard when await dialogs.ConfirmAsync("Discard this scan?", "The scanned pages will be lost.", "Discard"): return null;
            }
        }
    }

    // Auto scans

    [RelayCommand]
    async Task ToggleAutoAsync(ButtonCardViewModel card)
    {
        if (auto.Active?.Id == card.Button.Id) await auto.TurnOffAsync();
        else if (scan is not null) await dialogs.ShowMessageAsync("Scan in progress", "Wait for the current scan to finish, then turn on auto scan.");
        else if (SelectedScanner is not { } device) await dialogs.ShowMessageAsync("No scanner", Messages.For(ScannerProblem.NotConnected));
        else
        {
            Result = null;
            await auto.TurnOnAsync(device.Id, card.Button);
        }
        await AfterAutoActionAsync();
    }

    [RelayCommand]
    async Task FinishAutoAsync()
    {
        await auto.FinishAsync();
        await AfterAutoActionAsync();
    }

    [RelayCommand]
    async Task CancelAutoAsync()
    {
        if (auto.Active?.Type == ButtonType.AutoContinuous && auto.HasUnsavedPages
            && !await dialogs.ConfirmAsync("Discard this document?", $"{Messages.Pages(UnsavedPageCount)} will be lost.", "Discard")) return;
        await auto.CancelAsync();
        ShowAuto();
    }

    [RelayCommand]
    void ResumeAuto()
    {
        auto.Resume();
        ShowAuto();
    }

    async Task AfterAutoActionAsync()
    {
        ShowAuto();
        await SolveAutoSaveProblemAsync();
    }

    async Task SolveAutoSaveProblemAsync()
    {
        if (solvingAutoSave) return;
        solvingAutoSave = true;
        try
        {
            while (auto.SaveError is { } error)
            {
                if (await AskHowToSaveAsync(error) is { } answer) await auto.RetrySaveAsync(answer.Folder, answer.AsCopy);
                else await auto.CancelAsync();
                ShowAuto();
            }
        }
        finally { solvingAutoSave = false; }
    }

    void ShowAuto()
    {
        foreach (var card in Cards) if (card.IsAuto) card.ShowAuto(auto);
    }

    /// <summary>Prepares for closing the window. Returns false if it has to stay open.</summary>
    public async Task<bool> CloseAsync(CloseChoice choice)
    {
        if (choice == CloseChoice.GoBack) return false;
        if (choice == CloseChoice.Discard) await auto.CancelAsync();
        else
        {
            await auto.FinishAsync();
            await AfterAutoActionAsync();
        }
        scan?.Cancel();
        return !auto.HasUnsavedPages;
    }

    // Buttons

    [RelayCommand]
    Task NewAsync() => OpenEditorAsync(ScanButton.CreateDefault(ButtonType.Normal), true);

    [RelayCommand]
    async Task EditAsync(ButtonCardViewModel card)
    {
        if (await CanChangeAsync(card)) await OpenEditorAsync(card.Button, false);
    }

    async Task OpenEditorAsync(ScanButton button, bool isNew)
    {
        if (SelectedScanner is { } device && capabilitiesOf != device.Id && !IsScanning && auto.Active is null)
        {
            try { (capabilities, capabilitiesOf) = (await scanner.GetCapabilitiesAsync(device.Id), device.Id); }
            catch (ScannerException) { }
        }
        Editor = new ButtonEditorViewModel(button, isNew, Cards.Select(c => c.Button).ToList(), capabilities, time);
    }

    [RelayCommand]
    void SaveEditor()
    {
        if (Editor is not { CanSave: true } editor) return;
        var button = editor.ToButton();
        if (Cards.FirstOrDefault(c => c.Button.Id == button.Id) is { } card) card.Button = button;
        else Cards.Add(new ButtonCardViewModel(button));
        Editor = null;
        StoreButtons();
    }

    [RelayCommand]
    void CloseEditor() => Editor = null;

    [RelayCommand]
    void PickEditorFolder()
    {
        if (Editor is { } editor && dialogs.PickFolder(editor.Folder) is { } folder) editor.Folder = folder;
    }

    [RelayCommand]
    Task DuplicateAsync(ButtonCardViewModel card)
    {
        var copy = card.Button with { Id = Guid.NewGuid(), Name = card.Name + " copy" };
        Cards.Insert(Cards.IndexOf(card) + 1, new ButtonCardViewModel(copy));
        StoreButtons();
        return Task.CompletedTask;
    }

    [RelayCommand]
    async Task DeleteAsync(ButtonCardViewModel card)
    {
        if (!await CanChangeAsync(card)) return;
        if (!await dialogs.ConfirmAsync($"Delete \"{card.Name}\"?", "Only the button is deleted. Your scanned files stay.", "Delete")) return;
        Cards.Remove(card);
        if (Editor?.ToButton().Id == card.Button.Id) Editor = null;
        StoreButtons();
    }

    async Task<bool> CanChangeAsync(ButtonCardViewModel card)
    {
        if (!card.IsActive) return true;
        await dialogs.ShowMessageAsync("Button in use", $"\"{card.Name}\" is scanning. Turn it off or wait until it finishes, then try again.");
        return false;
    }

    void StoreButtons()
    {
        try { store.Save(Cards.Select(c => c.Button).ToList()); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            _ = dialogs.ShowMessageAsync("Buttons not saved", "Your change works until you close the app, but it couldn't be stored. Check that the disk isn't full, then change the button again.");
        }
    }

    // Results

    [RelayCommand]
    async Task OpenFolderAsync(ButtonCardViewModel card)
    {
        if (Directory.Exists(card.Button.Folder)) dialogs.Open(card.Button.Folder);
        else await dialogs.ShowMessageAsync("No folder yet", "This folder is created with the first scan.");
    }

    [RelayCommand]
    void OpenResultFile() { if (Result is { } r) dialogs.Open(r.FirstFile); }

    [RelayCommand]
    void OpenResultFolder() { if (Result is { } r) dialogs.Open(r.Folder); }

    [RelayCommand]
    void DismissResult() => Result = null;

    void ShowResult(SaveResult result)
    {
        var first = result.Files[0];
        var name = Path.GetFileName(first) + (result.Files.Count > 1 ? $" and {result.Files.Count - 1} more" : "");
        Result = new ScanResultViewModel(name, Path.GetDirectoryName(first)!, first, result.Preview);
    }

    void OnUi(Action action)
    {
        if (ui is null) action();
        else ui.Post(_ => action(), null);
    }

    sealed class PageProgress(Action<int> report) : IProgress<int>
    {
        public void Report(int value) => report(value);
    }
}
