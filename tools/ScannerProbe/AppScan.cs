using System.Diagnostics;
using QuickScan.App;
using QuickScan.Core;

/// <summary>Scans through the app's own code. Run: ScannerProbe app FOLDER DPI Color|Grayscale|BlackAndWhite A4|Letter|Legal [--duplex]</summary>
static class AppScan
{
    public static async Task RunAsync(string[] args)
    {
        using var scanner = new WiaScanner();
        var found = await scanner.ListAsync();
        foreach (var s in found) Console.WriteLine($"found {s.Name}");
        if (found.Count == 0) return;
        var caps = await scanner.GetCapabilitiesAsync(found[0].Id);
        Console.WriteLine($"dpi {string.Join(",", caps.Resolutions)} two-sided {caps.TwoSided}");
        Directory.CreateDirectory(args[1]);
        var settings = new ScanSettings(int.Parse(args[2]), Enum.Parse<ColorMode>(args[3]), Enum.Parse<PaperSize>(args[4]), args.Contains("--duplex"), 0, 0);
        var format = settings.Color == ColorMode.BlackAndWhite ? PageFormat.Png : PageFormat.Jpeg;
        var timer = Stopwatch.StartNew();
        try
        {
            await scanner.ScanAsync(found[0].Id, settings, format, args[1],
                p => Console.WriteLine($"{timer.Elapsed.TotalSeconds:0.0}s {Path.GetFileName(p.ImagePath)} {new FileInfo(p.ImagePath).Length / 1024} KB"), default);
            Console.WriteLine($"{timer.Elapsed.TotalSeconds:0.0}s done");
        }
        catch (ScannerException e) { Console.WriteLine($"{timer.Elapsed.TotalSeconds:0.0}s {e.Problem} 0x{e.InnerException?.HResult:X8} {e.InnerException?.Message}"); }
    }
}
