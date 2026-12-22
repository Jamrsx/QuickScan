# QuickScan design

Date: 2026-12-22
Status: approved 2026-12-22

"QuickScan" is a working name (builder's call).

## Intent

A simple Windows desktop app that replaces Brother ControlCenter4 for daily scanning. The user creates their own named buttons, such as LRV and DISCLOSURE. Each button remembers how to scan and where to save, so a routine scan takes one click.

## Goals

- Detect the scanner plugged into the PC.
- Create, edit and delete any number of named scan buttons.
- Store separate scan and save settings for each button.
- Scan instantly with the saved name, or change the name first.
- Per button, either replace an existing file or keep both.
- Look like a modern Windows 11 app.
- Ship as a real `.exe`.

## Non-goals for version 1

- Text recognition (OCR), email, printing, and cloud upload.
- Editing scanned pages.
- Password-protected PDF.
- Setup of network or Wi-Fi scanners.
- Reacting to the physical button on the scanner.

## Anti-goals

- Losing an old file because a new scan failed.
- Mixing pages from two different documents.
- A crowded settings window like ControlCenter4.

## Constraints found on this PC

- Windows 11 Pro, 64-bit.
- Brother ADS-1100W on USB, visible through WIA 2.0 (Windows' built-in scanning system).
- The driver reports:
  - document feeder with two-sided scanning
  - 100, 150, 200, 300, 400, 600 and 1200 dpi; the optical maximum is 600
  - color, grayscale, and black and white
  - brightness and contrast from -50 to 50
  - paper up to 8.5 x 14 inches
- The driver delivers BMP images only. The app creates the PDF and other formats.
- The driver does not offer automatic paper size through WIA. The user picks A4, Letter or Legal.
- .NET 8 and .NET 10 runtimes are installed. The .NET SDK is not, and is needed to build.

## Approaches considered

| Approach | Trade-off |
|---|---|
| **C# with WPF UI (picked)** | Direct scanner access, fast start, Windows 11 look. Needs the .NET SDK to build. |
| Python packed as `.exe` | Lighter setup. Slower start, and antivirus programs sometimes flag it wrongly. |
| Electron | Freest styling. Larger, and needs a separate helper to reach the scanner. |

The user picked C# with the Windows 11 look after comparing mockups.

## Main window

- **Top:** scanner name and status: Ready, Scanning, or Not connected. The status updates when the scanner is plugged in or unplugged. If several scanners are connected, the user can choose one.
- **Middle:** a grid of cards, one per button. Each card shows its name, icon, color, file type and resolution. The last card is "New button".
- **Clicking a card** starts that button's scan.
- **The gear on a card** opens its settings in a panel on the right.
- **The card's menu** has "Scan with a different name", "Open folder", "Duplicate" and "Delete". Delete asks for confirmation and never deletes scanned files.
- Light and dark mode follow Windows.

## Button settings

| Setting | Choices | Default |
|---|---|---|
| Button type | Normal, Auto Continuous, Auto Individual | Normal |
| Button name | any text | none, required |
| Color and icon | small preset set | blue, document |
| File name | any valid Windows file name | the button name |
| Insert date in file name | checkbox | off; on for Auto Individual Scan |
| Before scanning (normal scan only) | Scan instantly / Ask for the name | Scan instantly |
| File type | PDF, JPEG, PNG, TIFF | PDF |
| Save to | any folder | Documents\Scans |
| If the file already exists | Replace / Keep both | Keep both |
| Resolution | 100, 150, 200, 300, 400, 600 dpi | 300 dpi |
| Color | Color, Grayscale, Black and white | Color |
| Paper size | A4, Letter, Legal | A4 |
| Two-sided | on / off | off |
| Brightness, contrast | -50 to 50 | 0 |

Choices the connected scanner does not support are hidden. A name typed for one scan applies only to that scan; the saved name does not change.

1200 dpi is left out because it exceeds the scanner's optical maximum. "Keep both" is the default because it cannot lose a file.

## Scanning

1. Check that the scanner is connected and paper is loaded.
2. Ask for the name if the button is set to do so.
3. Scan every sheet in the feeder, showing a live page count and a Cancel button.
4. Save, then show a preview with "Open file" and "Open folder".

Only one scan runs at a time. A missing folder is created.

## Button types

The user picks a type when creating a button. Any number of each type can be created. LRV and DISCLOSURE are only example names.

| Type | Starts | Result |
|---|---|---|
| Normal scan | on click | the loaded stack, saved with the button's file settings |
| Auto Continuous Scan | by itself when paper is loaded | all sheets in one document |
| Auto Individual Scan | by itself when paper is loaded | one file per sheet |

### Both auto types

What the user asked for:

- An on/off switch on the button.
- When paper is loaded, the app scans by itself. The user sets the time, for example 2 seconds.

How it detects paper (approved by the user after the hardware check):

- The scanner's drivers always report "paper loaded", so the app cannot see paper being loaded. Instead it tries to scan every few seconds. An empty feeder answers "no paper" in about 0.2 seconds and nothing is saved.
- The set time is how often it tries. Scanning therefore starts within that time, not exactly after it.

Builder's proposals:

- The time between tries can be 1 to 30 seconds and starts at 2.
- Only one auto button can be on at a time, and its card is clearly highlighted.
- Every auto button is off when the app starts, so paper is never scanned unexpectedly. The button itself stays saved.
- After a paper jam or save error, it pauses and shows the problem instead of trying again and again.

### Auto Continuous Scan

What the user asked for:

- Everything fed goes into one document. Twenty sheets become one 20-page file.
- The document is saved when the user presses Finish, or when nothing is fed for a set time, for example 10 seconds.
- After saving, it switches itself off, so the next paper is not scanned in the wrong mode.

Builder's proposals:

- The finish wait can be 3 to 120 seconds and starts at 10. It counts from the last scanned page, and loading more paper resets it. The app tries once more before it saves, so paper loaded at the last moment is included.
- The card shows the page count, the countdown, Finish and Cancel. Cancel asks before discarding pages.
- File type is PDF or TIFF, because JPEG and PNG hold one page each.
- With two-sided on, twenty sheets become 40 pages.
- A jam keeps the pages already scanned, so the user can continue or finish.
- Closing the app with unsaved pages asks whether to save them.
- This replaces the earlier "Ask for more pages" setting on normal buttons, because it does the same job.

### Auto Individual Scan

What the user asked for:

- Every sheet is its own file. Three sheets loaded together become three files.
- Files are named by the scan date: `12222026.pdf`, `12222026-1.pdf`, `12222026-2.pdf`.

Builder's proposals:

- It stays on until the user switches it off.
- Numbering continues through the day, even after a restart, and starts fresh on a new date.
- It never replaces a file.
- With two-sided on, the front and back of one sheet stay together in one PDF or TIFF. For JPEG and PNG, the back is saved as `12222026_p2.jpg`.
- If a jam happens partway through a stack, the sheets already scanned are kept.

## Saved buttons

What the user asked for: buttons stay after closing the app or shutting down the PC.

Builder's proposals: every change is saved at once. The app keeps a backup of the settings file and uses it if the main one is damaged.

## File naming

Example with the file name `lrv`:

- **PDF and TIFF:** all pages go into one file, `lrv.pdf` or `lrv.tif`.
- **JPEG and PNG:** one file per page: `lrv.jpg`, `lrv_p2.jpg`, `lrv_p3.jpg`.

**Insert date in file name:** adds the scan date as month, day, year. With the name `CCF`, the file is `CCF_12222026.pdf`. With the name left empty, it is `12222026.pdf`. The name may be empty only when the date is on. The settings panel shows an example of the final name.

**Replace:** the new scan takes the place of the old one. For JPEG and PNG, leftover pages of the old scan are removed too, so documents never mix. Only `lrv.jpg` and `lrv_p<number>.jpg` count as pages of `lrv`.

**Keep both:** the old files stay. New scans become `lrv_1`, `lrv_2`, and so on, using the highest existing number plus one. Pages of a numbered scan are `lrv_1.jpg`, `lrv_1_p2.jpg`.

Files of another type are never touched: a new `lrv.pdf` does not replace `lrv.jpg`.

If two buttons would replace the same file, the settings panel shows a warning.

## Failures

- The new scan is finished in a temporary place first. Old files are replaced only after that. If replacing fails partway, the old files are restored.
- **Paper jam, disconnect or cancel:** nothing is saved over, and the old file stays.
- **Old file is open in another program:** the app says so and offers "Try again" or "Save as a copy". The scan is not lost.
- **No paper:** the app asks the user to load paper.
- Messages use plain language and say what to do next.

## Left to the builder

- C#, .NET 10, WPF and the WPF UI library. Scanning uses WIA.
- Scanning, naming and saving, settings storage, and screens are separate parts. A fake scanner allows testing without paper.
- Buttons are stored in a settings file under `%APPDATA%\QuickScan`.
- The result is one self-contained 64-bit `.exe`. Other PCs do not need .NET, but do need their scanner's driver.
- The `.exe` is unsigned, so Windows may show a SmartScreen warning on other PCs.

## Done when

- Automated tests pass for naming, replacing, keeping both, failed saves, and buttons surviving a restart.
- With the real ADS-1100W, these work: one page, several pages, two-sided, PDF, JPEG, Replace, Keep both, date in the file name, Auto Continuous Scan ending by Finish and by timeout, Auto Individual Scan with one sheet and with a stack, and scanning with an empty feeder.
- The packaged `.exe` starts and scans outside the build tools.
