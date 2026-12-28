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
    readonly IUpdater? updater;
    readonly ScanRunner runner;
    readonly AutoScanController auto;
    readonly SynchronizationContext? ui = SynchronizationContext.Current;
    CancellationTokenSource? scan;
    ScannerCapabilities? capabilities;
    string? capabilitiesOf;
    TaskCompletionSource? scanEnded;
    bool refreshing, solvingAutoSave, closing, buttonsLoaded;

    public MainViewModel(IScanner scanner, ButtonStore store, DocumentSaver saver, TimeProvider time, IDialogs dialogs, IUpdater? updater = null)
    {
        (this.scanner, this.store, this.time, this.dialogs, this.updater) = (scanner, store, time, dialogs, updater);
        runner = new ScanRunner(scanner, saver, time);
        auto = new AutoScanController(scanner, saver, time);
        auto.Changed += () => OnUi(ShowAuto);
        auto.Saved += result => OnUi(() => ShowResult(result));
    }

    public ActivationViewModel? Activation { get; init; }
    public ThemeViewModel? Theme { get; init; }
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
    public string StatusText => !IsConnected ? "Not connected" : IsScanning || auto.State == AutoState.Scanning ? "Scanning" : "Ready";
    public int UnsavedPageCount => auto.HasUnsavedPages ? auto.Unsaved?.PageCount ?? auto.PageCount : 0;

    public async Task InitializeAsync()
    {
        LoadResult loaded;
        try
        {
            loaded = await Task.Run(store.Load);
            buttonsLoaded = true;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            loaded = new LoadResult([], false);
            await dialogs.ShowMessageAsync("Buttons not loaded", "Your buttons couldn't be read, because another program is using the file. They are not lost. Close QuickScan, wait a moment, then open it again.");
        }
        foreach (var button in loaded.Buttons) Cards.Add(new ButtonCardViewModel(button));
        ShowSteps();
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
        _ = CheckForUpdateAsync();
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
        var ended = scanEnded = new TaskCompletionSource();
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
            await dialogs.ShowMessageAsync(e.Problem == ScannerProblem.NoPaper ? "No paper" : "Scan stopped", Messages.ForNormalScan(e.Problem));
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
            ended.SetResult();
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
        else if (card.IsGroup && StepsOf(card.Button).Count == 0) await dialogs.ShowMessageAsync("Empty group", $"\"{card.Name}\" has no buttons left. Open its settings and add the buttons to scan.");
        else
        {
            Result = null;
            await auto.TurnOnAsync(device.Id, card.Button, card.IsGroup ? StepsOf(card.Button) : null);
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
    async Task NextInGroupAsync()
    {
        await auto.NextAsync();
        await AfterAutoActionAsync();
    }

    /// <summary>The group's buttons that still exist, in order.</summary>
    List<ScanButton> StepsOf(ScanButton group) => (group.Steps ?? [])
        .Select(id => Cards.FirstOrDefault(c => c.Button.Id == id && !c.IsGroup)?.Button).OfType<ScanButton>().ToList();

    void ShowSteps()
    {
        foreach (var card in Cards) card.StepNames = card.IsGroup ? StepsOf(card.Button).Select(b => b.Name).ToList() : [];
    }

    [RelayCommand]
    async Task CancelAutoAsync()
    {
        if (auto.Active?.Type is (ButtonType.AutoContinuous or ButtonType.Group) && auto.HasUnsavedPages
            && !await AskWhileHeldAsync(() => dialogs.ConfirmAsync("Discard this document?", $"{Messages.Pages(UnsavedPageCount)} will be lost.", "Discard"))) return;
        await auto.CancelAsync();
        ShowAuto();
    }

    /// <summary>Keeps auto scan from saving by itself while the user is still deciding.</summary>
    async Task<T> AskWhileHeldAsync<T>(Func<Task<T>> ask)
    {
        auto.Held = true;
        try { return await ask(); }
        finally { auto.Held = false; }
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
        OnPropertyChanged(nameof(StatusText));
    }

    public bool CanCloseNow => !IsScanning && runner.Unsaved is null && auto.Active is null;

    /// <summary>True while closing would lose pages. An auto button that is only waiting for paper doesn't count.</summary>
    public bool HasUnsavedWork => IsScanning || runner.Unsaved is not null || auto.HasUnsavedPages || auto.State is AutoState.Scanning or AutoState.Saving;

    /// <summary>Finishes or stops what is running, asking first if pages could be lost. Returns false if the window has to stay open.</summary>
    public async Task<bool> CloseAsync()
    {
        // If a save question is already open, it has to be answered first.
        if (closing || runner.Unsaved is not null || solvingAutoSave) return false;
        closing = true;
        try
        {
            if (IsScanning)
            {
                var ended = scanEnded!.Task;
                if (!await dialogs.ConfirmAsync("Stop the scan?", "The scan in progress won't be saved.", "Stop and close")) return false;
                scan?.Cancel();
                await ended;
            }
            if (auto.Active is not null)
            {
                var choice = UnsavedPageCount > 0 ? await AskWhileHeldAsync(() => dialogs.AskCloseAsync(UnsavedPageCount)) : CloseChoice.Save;
                if (choice == CloseChoice.GoBack) return false;
                if (choice == CloseChoice.Discard) await auto.CancelAsync();
                else await auto.TurnOffAsync();
                await AfterAutoActionAsync();
            }
            return CanCloseNow;
        }
        finally { closing = false; }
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
    async Task SaveEditorAsync()
    {
        if (Editor is not { CanSave: true } editor) return;
        var button = editor.ToButton();
        if (Cards.FirstOrDefault(c => c.Button.Id == button.Id) is { } card)
        {
            // It may have been turned on after the panel was opened.
            if (!await CanChangeAsync(card)) return;
            card.Button = button;
        }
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
        var groups = Cards.Where(c => c.Button.Steps?.Contains(card.Button.Id) == true).ToList();
        var leaves = groups.Count == 0 ? "" : $" It's also taken out of {string.Join(" and ", groups.Select(g => $"\"{g.Name}\""))}.";
        if (!await dialogs.ConfirmAsync($"Delete \"{card.Name}\"?", $"Only the button is deleted. Your scanned files stay.{leaves}", "Delete")) return;
        foreach (var group in groups) group.Button = group.Button with { Steps = group.Button.Steps!.Where(id => id != card.Button.Id).ToList() };
        Cards.Remove(card);
        if (Editor?.ToButton().Id == card.Button.Id) Editor = null;
        StoreButtons();
    }

    async Task<bool> CanChangeAsync(ButtonCardViewModel card)
    {
        if (auto.Active is { } active && active.Steps?.Contains(card.Button.Id) == true)
        {
            await dialogs.ShowMessageAsync("Button in use", $"\"{active.Name}\" is using this button. Turn the group off, then try again.");
            return false;
        }
        if (!card.IsActive) return true;
        await dialogs.ShowMessageAsync("Button in use", $"\"{card.Name}\" is scanning. Turn it off or wait until it finishes, then try again.");
        return false;
    }

    void StoreButtons()
    {
        ShowSteps();
        if (!buttonsLoaded)
        {
            _ = dialogs.ShowMessageAsync("Button not saved", "Your saved buttons couldn't be read, so they were left alone. Close QuickScan, open it again, then make this change.");
            return;
        }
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
