# QuickScan

A Windows app for scanning with your own buttons. Each button remembers its file name, type, folder and scan settings.

## Download

Get `QuickScan.exe` from the [latest release](https://github.com/Jamrsx/QuickScan/releases/latest) and open it. There is nothing to install.

## Button types

| Type | Starts | Result |
|---|---|---|
| Normal scan | when you click it | the loaded stack as one document |
| Auto Continuous Scan | when you feed paper | everything in one document, saved with Finish or after a set time without paper |
| Auto Individual Scan | when you feed paper | one file per sheet |

JPEG and PNG hold one page each, so a normal scan of several pages gives `name.jpg`, `name_p2.jpg` and so on.

Auto scan checks for paper every few seconds, because the scanner can't tell the PC that paper was loaded.

## Requirements

Windows 10 or 11, 64-bit, and a document-feed scanner with a WIA driver. It was made for and tested with the Brother ADS-1100W on USB.

The app isn't signed, so Windows may show "Windows protected your PC" the first time you open it on another PC.

## Build

Install the .NET 10 SDK, then run:

```powershell
.\publish.ps1
```

The app is written to `dist\QuickScan.exe`. Run only the tests with `dotnet test tests/QuickScan.Tests`.

To publish a release, push a version tag such as `v1.0.1`. GitHub then runs the tests, builds the app and publishes it.

## Where things are kept

- Buttons: `%APPDATA%\QuickScan\buttons.json`, with a backup beside it
- Problems: `%APPDATA%\QuickScan\error.log`
- Scanner driver notes: [docs/scanner-findings.md](docs/scanner-findings.md)
