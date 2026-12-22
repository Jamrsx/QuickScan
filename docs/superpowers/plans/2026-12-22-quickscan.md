# QuickScan Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** A Windows 11 style `.exe` with user-made scan buttons, including two automatic scan types, for the Brother ADS-1100W.

**Architecture:** `QuickScan.Core` holds everything testable without a scanner or window: models, naming, saving, button storage, and the auto scan state machine. `QuickScan.App` holds the WPF screens and the WIA scanner. The two meet at `IScanner`, which tests replace with a fake.

**Tech Stack:** C#, .NET 10, WPF, WPF UI (`WPF-UI`), `CommunityToolkit.Mvvm`, `PDFsharp`, WIA 2.0 through COM, xUnit.

**Spec:** [2026-12-22-scan-buttons-design.md](../specs/2026-12-22-scan-buttons-design.md)

## Global Constraints

- Do not start until the user says to build. Installing the .NET SDK is part of the build.
- Windows 11, 64-bit. Target framework `net10.0-windows` for all projects.
- Nullable reference types on. Warnings are errors.
- Resolutions: 100, 150, 200, 300, 400, 600 dpi. Never offer 1200.
- Paper in inches: A4 8.27 x 11.69, Letter 8.5 x 11, Legal 8.5 x 14.
- Dates in file names use `MMddyyyy` with the invariant culture.
- An existing file changes only after the new file is completely written.
- Messages use plain language and say what to do next. Never show raw exception text.
- Settings live in `%APPDATA%\QuickScan\buttons.json`.
- Tests that need the real scanner are manual and are never part of `dotnet test`.

## Review Focus

1. **`lrv_12222026.pdf` sits next to `lrv.pdf`.** The date must not be read as a counter; the next file is `lrv_1.pdf`, not `lrv_12222027.pdf`. (Task 2)
2. **The save folder is on a USB or network drive that is gone.** The scan is kept and the user can choose another folder. (Task 3)
3. **The app is opened twice.** The second start brings the first window forward, so two copies cannot fight over the scanner or settings. (Task 7)
4. **The file name is `CON`, `a/b`, or ends with a dot.** The settings panel rejects it with a reason before any scan. (Task 2)
5. **An auto scan runs past midnight.** A document uses the date its first page was scanned. (Task 5)

## File Structure

```text
QuickScan.sln
Directory.Build.props              shared compiler settings
src/QuickScan.Core/
  Models.cs                        ScanButton, enums, ScannedPage
  FileNamer.cs                     names, numbering, validation
  DocumentWriter.cs                pages -> PDF, TIFF, JPEG, PNG
  DocumentSaver.cs                 safe replace and keep both
  ButtonStore.cs                   load, save, backup
  IScanner.cs                      scanner interface and errors
  ScanRunner.cs                    normal scan from start to save
  AutoScanController.cs            both auto types
src/QuickScan.App/
  App.xaml(.cs)                    startup, single instance, theme
  WiaScanner.cs                    real scanner
  MainWindow.xaml(.cs)             header, card grid, panel host
  ViewModels/MainViewModel.cs, ButtonCardViewModel.cs, ButtonEditorViewModel.cs
  Views/ButtonEditor.xaml, NameDialog.xaml, ScanResultView.xaml
tests/QuickScan.Tests/             one test file per Core file, FakeScanner.cs
tools/ScannerProbe/                hardware check, not shipped
```

---

### Task 1: Setup and hardware check

This task decides whether auto scan can work as designed. Do not start Task 5 until it passes.

**Files:** Create `.gitignore`, `Directory.Build.props`, `QuickScan.sln`, the three projects, `tools/ScannerProbe/Program.cs`, `docs/scanner-findings.md`.

**Interfaces:** Produces recorded answers that Tasks 5 and 6 rely on.

- [ ] **Step 1:** Run `git init`, then `winget install Microsoft.DotNet.SDK.10`. Verify: `dotnet --list-sdks` lists a `10.` version.
- [ ] **Step 2:** Create the solution, projects and package references. `QuickScan.Core` sets `UseWPF` for image encoding. Verify: `dotnet build` succeeds.
- [ ] **Step 3:** Write `ScannerProbe` with two commands. `watch` prints property 3087 (Document Handling Status) every 500 ms. `scan [--duplex]` scans all loaded sheets and prints each image's size, or the error code. Use `dynamic` with `Type.GetTypeFromProgID("WIA.DeviceManager")`; `dotnet build` does not support COM references.
- [ ] **Step 4:** Run `watch`. Ask the user to load paper, remove it, and load it again. Record whether bit 1 (FEED_READY) follows the paper, and how fast. Try both one held connection and a new connection for each read, since a held one may return an old value.
- [ ] **Step 5:** Run `scan` with three sheets, `scan --duplex` with two, and `scan` with none. Expected: 3 images, 4 images, and error `0x80210003` (paper empty). Record whether images arrive one at a time.
- [ ] **Step 6:** Decide and record:
  - Signal follows the paper: continue as planned.
  - Signal never changes: stop and ask the user to agree on another trigger.
  - Two-sided returns only fronts: use `NAPS2.Sdk` inside `WiaScanner` instead of WIA COM. `IScanner` stays the same.
- [ ] **Step 7:** Commit `chore: set up solution and record scanner behavior`.

### Task 2: Models and file naming

**Files:** Create `Models.cs`, `FileNamer.cs`; test `FileNamerTests.cs`.

**Interfaces:** Produces:

```csharp
enum ButtonType { Normal, AutoContinuous, AutoIndividual }
enum FileType { Pdf, Jpeg, Png, Tiff }        // extensions pdf, jpg, png, tif
enum ExistsAction { Replace, KeepBoth }
enum ColorMode { Color, Grayscale, BlackAndWhite }
enum PaperSize { A4, Letter, Legal }

record ScanSettings(int Dpi, ColorMode Color, PaperSize Paper, bool TwoSided, int Brightness, int Contrast);
record ScanButton { Guid Id; ButtonType Type; string Name; string ColorKey; string IconKey;
  string FileName; bool InsertDate; bool AskName; FileType FileType; string Folder;
  ExistsAction OnExists; ScanSettings Scan; int StartWaitSeconds; int FinishWaitSeconds; }
record ScannedPage(string ImagePath, int Dpi);

static class FileNamer {
  static string? Validate(string fileName, bool insertDate);   // null when valid, otherwise the reason
  static string BaseName(string fileName, bool insertDate, DateOnly date);
  static string PagePath(string folder, string baseName, FileType type, int page);
  static IReadOnlyList<string> FilesOf(string folder, string baseName, FileType type);
  static string NextFree(string folder, string baseName, FileType type, char separator);
}
```

`ScanButton.CreateDefault(ButtonType)` returns the spec's defaults: PDF, Keep both, folder `Documents\Scans`, 300 dpi, Color, A4, one-sided, 0/0, start wait 2, finish wait 10. `InsertDate` is true only for `AutoIndividual`.

- [ ] **Step 1:** Write failing tests with these exact cases:

| Call | Folder contains | Expected |
|---|---|---|
| `BaseName("CCF", true, 2026-12-22)` | | `CCF_12222026` |
| `BaseName("", true, 2026-12-22)` | | `12222026` |
| `PagePath(f, "lrv", Jpeg, 1)` / page 2 | | `lrv.jpg` / `lrv_p2.jpg` |
| `NextFree(f, "lrv", Pdf, '_')` | nothing | `lrv` |
| same | `lrv.pdf` | `lrv_1` |
| same | `lrv.pdf`, `lrv_1.pdf`, `lrv_3.pdf` | `lrv_4` |
| same | `lrv_2.pdf` only | `lrv_3` |
| same | `lrv.pdf`, `lrv_12222026.pdf` | `lrv_1` |
| same | `lrv.jpg` only | `lrv` |
| `NextFree(f, "lrv", Jpeg, '_')` | `lrv.jpg`, `lrv_p2.jpg` | `lrv_1` |
| `NextFree(f, "12222026", Pdf, '-')` | `12222026.pdf`, `12222026-1.pdf` | `12222026-2` |
| `FilesOf(f, "lrv", Jpeg)` | `lrv.jpg`, `lrv_p2.jpg`, `lrv_1.jpg`, `lrv_plan.jpg` | first two only |

  `Validate` returns a reason for `""` without a date, `CON`, `a/b`, `x.`, and `x `. It returns null for `""` with a date and for `LRV 2026`.

- [ ] **Step 2:** Run `dotnet test --filter FileNamer`. Expected: FAIL.
- [ ] **Step 3:** Implement. Compare names without regard to case. A counter is 1 to 6 digits, so an 8-digit date is never one.
- [ ] **Step 4:** Run again. Expected: PASS. Commit `feat: add button model and file naming`.

### Task 3: Writing and saving documents

**Files:** Create `DocumentWriter.cs`, `DocumentSaver.cs`; tests `DocumentWriterTests.cs`, `DocumentSaverTests.cs`.

**Interfaces:** Consumes Task 2. Produces:

```csharp
static class DocumentWriter {
  static IReadOnlyList<string> Write(IReadOnlyList<ScannedPage> pages, string folder, string baseName, FileType type);
}
record SaveRequest(IReadOnlyList<ScannedPage> Pages, string Folder, string BaseName,
                   FileType Type, ExistsAction OnExists, char Separator = '_');
record SaveResult(IReadOnlyList<string> Files);
class DocumentSaver { SaveResult Save(SaveRequest request); }
class TargetInUseException : Exception;       // the old file is open elsewhere
class FolderUnavailableException : Exception; // missing drive, or no permission
```

- [ ] **Step 1:** Write failing `DocumentWriter` tests using small generated images:
  - 3 pages to PDF gives 1 file with 3 pages; an A4 page at 300 dpi measures 595 x 842 points, within 1.
  - 3 pages to TIFF gives 1 file with 3 frames.
  - 3 pages to JPEG gives `lrv.jpg`, `lrv_p2.jpg`, `lrv_p3.jpg`, each marked with the scan's dpi.
  - A 1-bit black and white page can be written to all four types.
- [ ] **Step 2:** Write failing `DocumentSaver` tests:
  - `Replace_OverwritesOldPdf`
  - `Replace_ShorterJpegScan_RemovesLeftoverPages`: a 3-page `lrv` replaced by 1 page leaves only `lrv.jpg`
  - `Replace_LeavesOtherTypesAlone`
  - `KeepBoth_LeavesOldFileUnchanged`: old bytes are identical and `lrv_1.pdf` exists
  - `Replace_WhenOldFileIsOpen_ThrowsAndKeepsOldFiles`: with page 2 of 3 locked, all old files keep their bytes and `TargetInUseException` is thrown
  - `Save_CreatesMissingFolder`
  - `Save_WhenDriveIsMissing_ThrowsFolderUnavailable`, and the page images still exist
  - `Save_LeavesNoTemporaryFiles`, after success and after failure
- [ ] **Step 3:** Run `dotnet test --filter Document`. Expected: FAIL.
- [ ] **Step 4:** Implement. The order is what protects the old file:
  1. Write new files into a hidden `.quickscan-<guid>` folder inside the target folder, so the final moves stay on one drive.
  2. For Replace, move every old file into a `old` subfolder there. If one fails, move back those already moved and throw.
  3. Move the new files into place. If one fails, remove the new ones and restore the old ones.
  4. Delete the temporary folder.
- [ ] **Step 5:** Run again. Expected: PASS. Commit `feat: save documents safely`.

### Task 4: Saved buttons

**Files:** Create `ButtonStore.cs`; test `ButtonStoreTests.cs`.

**Interfaces:** Produces:

```csharp
class ButtonStore(string folder) {
  LoadResult Load();                         // LoadResult(IReadOnlyList<ScanButton> Buttons, bool UsedBackup)
  void Save(IReadOnlyList<ScanButton> buttons);
}
```

- [ ] **Step 1:** Write failing tests:
  - `SavedButtons_SurviveRestart`: save three buttons, one of each type, then load with a new store; all values and the order match
  - `FirstStart_ReturnsNoButtons`
  - `DamagedFile_LoadsBackup`, with `UsedBackup` true
  - `BothFilesDamaged_KeepsThemAndReturnsEmpty`: damaged files are renamed to `*.damaged`, not deleted
- [ ] **Step 2:** Run `dotnet test --filter ButtonStore`. Expected: FAIL.
- [ ] **Step 3:** Implement with `System.Text.Json`, enums as text. Write to a temporary file, then `File.Replace` with `buttons.backup.json` as the backup. The on/off state of auto scan is never stored.
- [ ] **Step 4:** Run again. Expected: PASS. Commit `feat: store buttons`.

### Task 5: Normal and automatic scanning

> **Changed after the hardware check, with the user's approval.** The drivers cannot report paper. `IsPaperLoadedAsync` and `StartCountdown` are gone. `ScanAsync` throws `NoPaper` for an empty feeder, and the controller calls it every `StartWaitSeconds`. The spec describes the behavior; it wins over the older start countdown steps below.

**Files:** Create `IScanner.cs`, `ScanRunner.cs`, `AutoScanController.cs`; tests `FakeScanner.cs`, `ScanRunnerTests.cs`, `AutoScanControllerTests.cs`.

**Interfaces:** Consumes Tasks 2 and 3. Produces:

```csharp
record ScannerInfo(string Id, string Name);
enum ScannerProblem { NotConnected, NoPaper, PaperJam, CoverOpen, Busy, Other }
class ScannerException(ScannerProblem problem) : Exception;

enum PageFormat { Jpeg, Png }   // how each page image is kept until saving

interface IScanner {
  Task<IReadOnlyList<ScannerInfo>> ListAsync();
  Task<bool> IsPaperLoadedAsync(string scannerId);
  Task ScanAsync(string scannerId, ScanSettings settings, PageFormat format, string workFolder,
                 Action<ScannedPage> onPage, CancellationToken cancel);  // returns when the feeder is empty
}

class ScanRunner(IScanner scanner, DocumentSaver saver, TimeProvider time) {
  Task<SaveResult> RunAsync(string scannerId, ScanButton button, string? nameOverride,
                            IProgress<int> pageCount, CancellationToken cancel);
}

enum AutoState { Off, WaitingForPaper, StartCountdown, Scanning, FinishCountdown, Saving, Paused }
class AutoScanController(IScanner scanner, DocumentSaver saver, TimeProvider time) {
  AutoState State; int PageCount; int SecondsLeft; ScannerProblem? Problem; ScanButton? Active;
  event Action? Changed; event Action<SaveResult>? Saved;
  void TurnOn(string scannerId, ScanButton button);   // turns off the active one first
  Task TurnOffAsync(); Task FinishAsync(); Task CancelAsync(); void Resume();
  Task TickAsync();                                   // the app calls this every 500 ms
}
```

If a save fails, `ScanRunner` and `AutoScanController` keep the pages and expose `Task<SaveResult> RetrySaveAsync(string? otherFolder, bool asCopy)`.

- [ ] **Step 1:** Write failing `ScanRunner` tests: pages go into one PDF; `nameOverride` is used once and does not change the button; a jam on page 2 or a cancel saves nothing and leaves the old file; an empty feeder gives `NoPaper`; a locked target can be retried as a copy without scanning again.
- [ ] **Step 2:** Write failing tests for both auto types, using `FakeTimeProvider`:
  - Paper loaded for 1.5 s with a 2 s wait does not scan; at 2 s it does.
  - Removing paper during the countdown returns to `WaitingForPaper`.
  - Turning on with paper already loaded starts the countdown.
  - A jam moves to `Paused`, and further ticks do not scan until `Resume`.
  - Turning on a second button turns off the first.
- [ ] **Step 3:** Write failing Auto Continuous tests:
  - 20 sheets, then 10 s empty, saves one PDF with 20 pages, and the state is `Off`.
  - Paper loaded at 9 s joins the same document, and the finish countdown restarts after its last page.
  - The finish countdown runs only while the feeder is empty, so a start wait of 30 s with a finish wait of 3 s still scans the new paper.
  - `FinishAsync` saves at once and turns off. With 0 pages it only turns off.
  - A jam after 5 pages, then `FinishAsync`, saves 5 pages.
  - `CancelAsync` saves nothing.
  - First page at 23:59 on December 22 and saved on December 23 uses `12222026`.
- [ ] **Step 4:** Write failing Auto Individual tests:
  - 3 sheets give `12222026.pdf`, `12222026-1.pdf`, `12222026-2.pdf`, and the state is `WaitingForPaper`.
  - 2 sheets two-sided give 2 PDFs with 2 pages each.
  - An existing `12222026-2.pdf` makes the next file `12222026-3.pdf`.
  - A jam on sheet 3 keeps the first two files.
  - A button set to `Replace` still never replaces.
- [ ] **Step 5:** Run `dotnet test --filter "ScanRunner|AutoScan"`. Expected: FAIL.
- [ ] **Step 6:** Implement. `TickAsync` ignores calls while an earlier one is running. Auto Individual saves with separator `-` as each sheet completes; two-sided groups two images per sheet. Request `PageFormat.Jpeg` for color and gray pages going to PDF or JPEG, otherwise `Png`. Delete page images after a successful save or a cancel.
- [ ] **Step 7:** Run `dotnet test`. Expected: all PASS. Commit `feat: add normal and automatic scanning`.

### Task 6: Real scanner

**Files:** Create `src/QuickScan.App/WiaScanner.cs`.

**Interfaces:** Consumes `IScanner` and `docs/scanner-findings.md`. Produces `class WiaScanner : IScanner, IDisposable`.

- [ ] **Step 1:** Implement on one dedicated STA thread; all WIA calls run there. Set these properties:

| Setting | WIA property |
|---|---|
| Dpi | 6147, 6148 |
| Paper size, in pixels | 6151, 6152, limited to the driver's maximum |
| Color mode | 4103 data type: 3 color, 2 gray, 0 black and white; 4104 depth: 24, 8, 1 |
| Brightness, contrast | 6154, 6155 |
| Feeder, two-sided | 3088: 1, or 5 for two-sided |

  Set Dpi before paper size, because it changes the allowed range. Read the values back, and treat a rejected value as `Other`.

- [ ] **Step 2:** Map errors: `0x80210003` ends the scan, or is `NoPaper` when no page was scanned; `0x80210002` is `PaperJam`; `0x80210016` is `CoverOpen`; `0x80210006` is `Busy`; `0x80210005` and `0x8021000A` are `NotConnected`; the rest are `Other`.
- [ ] **Step 3:** Convert each image as it arrives, so long scans do not fill the disk: JPEG quality 90 or PNG, as `format` says.
- [ ] **Step 4:** Check with the real scanner through `ScannerProbe`, now calling `WiaScanner`: one sheet, three sheets, two-sided, empty feeder, and the USB cable pulled during a scan. Expected: correct page counts, then `NoPaper`, then `NotConnected` without a crash.
- [ ] **Step 5:** Commit `feat: connect to WIA scanners`.

### Task 7: Main window

**Files:** Create `App.xaml(.cs)`, `MainWindow.xaml(.cs)`, `MainViewModel.cs`, `ButtonCardViewModel.cs`, `NameDialog.xaml`, `ScanResultView.xaml`; test `MainViewModelTests.cs`.

**Interfaces:** Consumes Tasks 4 to 6. Produces `MainViewModel` with `Cards`, `ScannerStatus`, `ScanCommand`, `ToggleAutoCommand`, `EditCommand`, `DuplicateCommand`, `DeleteCommand`, `OpenFolderCommand`.

- [ ] **Step 1:** Write failing view model tests with `FakeScanner`: buttons from the store appear in order; a second scan cannot start during the first; with no scanner the status is `Not connected` and a click shows the connect message; deleting a button leaves its scanned files; every auto card is off after a restart; with two scanners connected the chosen one is used, and if it is unplugged the remaining one is selected.
- [ ] **Step 2:** Run `dotnet test --filter MainViewModel`. Expected: FAIL. Implement the view models, then run again. Expected: PASS.
- [ ] **Step 3:** Build the window to match the approved Windows 11 mockup: `FluentWindow` with Mica, a scanner status row (a dropdown when several scanners are connected), a card grid that wraps, and a dashed "New button" card last. Theme follows Windows through `SystemThemeWatcher`.
- [ ] **Step 4:** Add card states. Normal: name, icon, file type and dpi, gear, menu. Scanning: page count and Cancel. Auto: on/off switch and countdown, with Finish and Cancel for Auto Continuous. An active auto card gets an accent border.
- [ ] **Step 5:** Add the name dialog, the result view (preview, "Open file", "Open folder"), and these messages:

| Situation | Message | Choices |
|---|---|---|
| No paper | The feeder is empty. Load paper, then scan again. | OK |
| Jam | Paper is jammed. Open the cover, remove the paper, then continue. | OK, or Continue and Finish in auto |
| Not connected | The scanner is not connected. Check the cable and power. | OK |
| Old file open | `lrv.pdf` is open in another program. Close it, then try again. | Try again, Save as a copy |
| Folder missing | The folder can't be reached. Your scan is safe. | Try again, Choose another folder |
| Closing with unsaved pages | You have N unsaved pages. | Save, Discard, Go back |

- [ ] **Step 6:** Allow one running copy with a named mutex; a second start brings the first window forward. Refresh scanner status every 2 seconds, except during a scan.
- [ ] **Step 7:** Run the app. Check light mode, dark mode, a narrow window, keyboard-only use, and starting it twice. Commit `feat: add main window`.

### Task 8: Button settings panel

**Files:** Create `ButtonEditorViewModel.cs`, `ButtonEditor.xaml`; test `ButtonEditorViewModelTests.cs`.

**Interfaces:** Consumes `ScanButton`, `FileNamer`, `ButtonStore`. Produces `ButtonEditorViewModel(ScanButton button, IReadOnlyList<ScanButton> others)` with `Preview`, `NameError`, `ConflictWarning`, `CanSave`, `ToButton()`.

- [ ] **Step 1:** Write failing tests:
  - `Preview` for `CCF` with the date on is `CCF_12222026.pdf`; with an empty name it is `12222026.pdf`.
  - `CanSave` is false for an empty button name or an invalid file name, and `NameError` gives the reason.
  - The file name follows the button name until the user edits it.
  - Auto Continuous offers only PDF and TIFF; switching to it from JPEG selects PDF.
  - Auto Individual hides Replace.
  - "Before scanning" shows only for Normal. The start wait shows for both auto types, and the finish wait only for Auto Continuous.
  - Waits are limited to 1-30 and 3-120 seconds.
  - `ConflictWarning` appears when another button uses the same folder, final name and file type and either one replaces.
- [ ] **Step 2:** Run `dotnet test --filter ButtonEditor`. Expected: FAIL. Implement, then run again. Expected: PASS.
- [ ] **Step 3:** Build the panel. It slides in from the right. Order: type, button name, color and icon, file name, "Insert date in file name" with the preview, file type, folder, existing file, waits. Put resolution, color, paper size, two-sided, brightness and contrast in a "Scan quality" group. Hide choices the connected scanner lacks.
- [ ] **Step 4:** Run the app: create one button of each type, edit, duplicate and delete them, then restart. Expected: the remaining buttons are unchanged. Commit `feat: add button settings`.

### Task 9: Package and final check

**Files:** Create `src/QuickScan.App/Assets/app.ico`, `publish.ps1`, `README.md`.

- [ ] **Step 1:** Write `publish.ps1`. It runs the tests, then `dotnet publish` for `win-x64`, self-contained, single file, with native libraries included. Output: `dist\QuickScan.exe`.
- [ ] **Step 2:** Run it, copy the `.exe` to an empty folder outside the project, and start it there. Expected: it opens and finds the scanner.
- [ ] **Step 3:** With the user and real paper, run and record every item in the spec's "Done when" list using the packaged `.exe`:
  - [ ] One page, several pages, and two-sided
  - [ ] PDF and JPEG
  - [ ] Replace and Keep both
  - [ ] Date in the file name
  - [ ] Auto Continuous ending by Finish, and by timeout; it switches itself off
  - [ ] Auto Individual with one sheet, and with a stack
  - [ ] Empty feeder
  - [ ] Buttons remain after a PC restart
- [ ] **Step 4:** Write a short `README.md`: how to use, how to build, and the possible SmartScreen warning on other PCs. Commit `chore: package QuickScan`.
