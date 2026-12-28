# QuickScan

A Windows app for scanning with your own buttons. Each button remembers its file name, type, folder and scan settings.

## Download

Get `QuickScan-win-Setup.exe` from the [latest release](https://github.com/Jamrsx/QuickScan/releases/latest) and open it. It installs QuickScan for the current user, with shortcuts on the desktop and in the Start menu. No administrator rights are needed.

- **Colors and icons:** Each button can have one of 24 colors, any color from the color wheel, and one of 104 icons.
- **Dark and light mode:** Use the sun or moon button at the top right. QuickScan follows Windows until you choose.
- **Tutorial:** A short tour opens the first time. Use the **?** button at the top right to see it again.
- **Activation:** QuickScan asks for an activation key the first time it opens on a PC.
- **Updates:** QuickScan checks this repository's releases every 4 hours while it's open. It downloads a new version by itself, then offers **Update now**. Otherwise it installs the next time you open QuickScan.
- **Uninstall:** Windows Settings > Apps > Installed apps > QuickScan. Scans are kept, and so are your buttons, in case you install it again.

## Button types

| Type | Starts | Result |
|---|---|---|
| Normal scan | when you click it | the loaded stack as one document |
| Auto Continuous Scan | when you feed paper | everything in one document, saved with Finish or after a set time without paper |
| Auto Individual Scan | when you feed paper | one file per sheet |
| Group (scan in order) | when you feed paper | one document for each of the buttons you put in it |

A group scans your other buttons in order, for example LRV, then Disclosure, then Payments Guide. Feed one document at a time. Each one is saved with its own button's name, folder, file type and settings. After a set time without paper, the next document follows. After the last one the group turns itself off. It also turns itself off if no paper is fed for a set time, 10 seconds unless you change it, and shows which documents were not scanned.

JPEG and PNG hold one page each, so a normal scan of several pages gives `name.jpg`, `name_p2.jpg` and so on.

With the paper size set to Auto, QuickScan scans the largest area (8.5 x 14 inches) and trims the page to the paper that was fed.

Auto scan checks for paper every few seconds, because the scanner can't tell the PC that paper was loaded.

## Requirements

Windows 10 or 11, 64-bit, and a document-feed scanner with a WIA driver. It was made for and tested with the Brother ADS-1100W on USB.

The app isn't signed, so Windows may show "Windows protected your PC" the first time you open it on another PC.

## Build

Install the .NET 10 SDK, then run:

```powershell
.\publish.ps1
```

The installer is written to `dist\QuickScan-win-Setup.exe`. Run only the tests with `dotnet test tests/QuickScan.Tests`.

To publish a release, push a version tag such as `v1.0.1`. GitHub then runs the tests, builds the app and publishes it.

## Where things are kept

- Buttons: `%APPDATA%\QuickScan\buttons.json`, with a backup beside it
- Problems: `%APPDATA%\QuickScan\error.log`
- Scanner driver notes: [docs/scanner-findings.md](docs/scanner-findings.md)
