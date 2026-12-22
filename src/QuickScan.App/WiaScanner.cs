using System.Collections.Concurrent;
using System.Runtime.InteropServices;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using QuickScan.Core;

namespace QuickScan.App;

/// <summary>
/// Scans through Windows Image Acquisition. All WIA objects live on one STA thread.
/// See docs/scanner-findings.md for the driver behavior this relies on.
/// </summary>
public sealed class WiaScanner : IScanner, IDisposable
{
    const int ScannerDeviceType = 1;
    const string BmpFormat = "{B96B3CAB-0728-11D3-9D7B-0000F81EF32E}";
    const int PaperEmpty = unchecked((int)0x80210003);
    const int JpegQuality = 90;

    // WIA property numbers
    const string SheetFeed = "3088", FeedCapabilities = "3086";
    const string DpiX = "6147", DpiY = "6148", Left = "6149", Top = "6150", Width = "6151", Height = "6152";
    const string Brightness = "6154", Contrast = "6155", DataType = "4103", Depth = "4104";
    const int Feeder = 1, Duplex = 4;

    readonly BlockingCollection<Action> queue = [];

    public WiaScanner()
    {
        var thread = new Thread(() => { foreach (var action in queue.GetConsumingEnumerable()) action(); })
        {
            IsBackground = true,
            Name = "WIA",
        };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
    }

    public void Dispose() => queue.CompleteAdding();

    public Task<IReadOnlyList<ScannerInfo>> ListAsync() => Run<IReadOnlyList<ScannerInfo>>(() =>
    {
        var found = new List<ScannerInfo>();
        foreach (var info in ScannerInfos()) found.Add(new ScannerInfo((string)info.DeviceID, (string)info.Properties["Name"].Value));
        return found;
    });

    public Task<ScannerCapabilities> GetCapabilitiesAsync(string scannerId) => Run(() => Translate(scannerId, () =>
    {
        dynamic device = Connect(scannerId);
        var resolutions = new List<int>();
        dynamic property = device.Items[1].Properties[DpiX];
        foreach (var value in property.SubTypeValues) resolutions.Add((int)value);
        return new ScannerCapabilities(resolutions, ((int)device.Properties[FeedCapabilities].Value & Duplex) != 0);
    }));

    public Task ScanAsync(string scannerId, ScanSettings settings, PageFormat format, string workFolder,
        Action<ScannedPage> onPage, CancellationToken cancel) => Run(() =>
    {
        dynamic item = Translate(scannerId, () => Prepare(scannerId, settings));
        var pages = 0;
        var emptyInARow = 0;
        while (true)
        {
            cancel.ThrowIfCancellationRequested();
            var bitmap = Translate(scannerId, () => TransferPage(item));
            if (bitmap is null)
            {
                // The driver also says "empty" after every sheet, so only the second one in a row is real.
                emptyInARow++;
                if (pages == 0) throw new ScannerException(ScannerProblem.NoPaper);
                if (emptyInARow == 2) return true;
                continue;
            }
            emptyInARow = 0;
            pages++;
            onPage(SavePage(bitmap, settings, format, workFolder));
        }
    });

    static List<dynamic> ScannerInfos()
    {
        dynamic manager = Activator.CreateInstance(Type.GetTypeFromProgID("WIA.DeviceManager", true)!)!;
        var infos = new List<dynamic>();
        foreach (var info in manager.DeviceInfos)
            if ((int)info.Type == ScannerDeviceType) infos.Add(info);
        return infos;
    }

    static dynamic Connect(string scannerId)
    {
        foreach (var info in ScannerInfos())
            if ((string)info.DeviceID == scannerId) return info.Connect();
        throw new ScannerException(ScannerProblem.NotConnected);
    }

    static dynamic Prepare(string scannerId, ScanSettings settings)
    {
        dynamic device = Connect(scannerId);
        device.Properties[SheetFeed].Value = settings.TwoSided ? Feeder | Duplex : Feeder;
        dynamic item = device.Items[1];
        var (dataType, depth) = settings.Color switch
        {
            ColorMode.Color => (3, 24),
            ColorMode.Grayscale => (2, 8),
            _ => (0, 1),
        };
        item.Properties[DataType].Value = dataType;
        item.Properties[Depth].Value = depth;
        // Resolution first: it changes the allowed page size.
        item.Properties[DpiX].Value = settings.Dpi;
        item.Properties[DpiY].Value = settings.Dpi;
        item.Properties[Left].Value = 0;
        item.Properties[Top].Value = 0;
        var (inchesWide, inchesHigh) = settings.Paper switch
        {
            PaperSize.A4 => (8.27, 11.69),
            PaperSize.Letter => (8.5, 11.0),
            _ => (8.5, 14.0),
        };
        int fullWidth = item.Properties[Width].SubTypeMax, fullHeight = item.Properties[Height].SubTypeMax;
        var width = Math.Min((int)Math.Round(inchesWide * settings.Dpi), fullWidth);
        item.Properties[Width].Value = width;
        item.Properties[Height].Value = Math.Min((int)Math.Round(inchesHigh * settings.Dpi), fullHeight);
        // Paper sits in the middle of the feeder.
        item.Properties[Left].Value = (fullWidth - width) / 2;
        item.Properties[Brightness].Value = settings.Brightness;
        item.Properties[Contrast].Value = settings.Contrast;
        return item;
    }

    /// <summary>Returns the page as BMP bytes, or null when the driver says there is no more paper.</summary>
    static byte[]? TransferPage(dynamic item)
    {
        try
        {
            dynamic image = item.Transfer(BmpFormat);
            var bytes = (byte[])image.FileData.BinaryData;
            Marshal.FinalReleaseComObject(image);
            return bytes;
        }
        catch (COMException e) when (e.HResult == PaperEmpty) { return null; }
    }

    static ScannedPage SavePage(byte[] bitmap, ScanSettings settings, PageFormat format, string folder)
    {
        BitmapSource image = BitmapFrame.Create(new MemoryStream(bitmap), BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad);
        var pixelFormat = settings.Color switch
        {
            ColorMode.Color => PixelFormats.Bgr24,
            ColorMode.Grayscale => PixelFormats.Gray8,
            _ => PixelFormats.BlackWhite,
        };
        if (image.Format != pixelFormat) image = new FormatConvertedBitmap(image, pixelFormat, null, 0);
        var stride = (image.PixelWidth * image.Format.BitsPerPixel + 7) / 8;
        var pixels = new byte[stride * image.PixelHeight];
        image.CopyPixels(pixels, stride, 0);
        image = BitmapSource.Create(image.PixelWidth, image.PixelHeight, settings.Dpi, settings.Dpi, pixelFormat, null, pixels, stride);

        BitmapEncoder encoder = format == PageFormat.Jpeg ? new JpegBitmapEncoder { QualityLevel = JpegQuality } : new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(image));
        var path = Path.Combine(folder, Guid.NewGuid().ToString("N") + (format == PageFormat.Jpeg ? ".jpg" : ".png"));
        using var stream = File.Create(path);
        encoder.Save(stream);
        return new ScannedPage(path, settings.Dpi);
    }

    static T Translate<T>(string scannerId, Func<T> action)
    {
        try { return action(); }
        catch (Exception e) when (e is COMException or ArgumentException or InvalidCastException)
        {
            var problem = (uint)e.HResult switch
            {
                0x80210002 or 0x80210004 => ScannerProblem.PaperJam,
                0x80210003 => ScannerProblem.NoPaper,
                0x80210005 or 0x8021000A or 0x800706BA or 0x80010108 => ScannerProblem.NotConnected,
                0x80210006 or 0x8021000D => ScannerProblem.Busy,
                0x80210016 => ScannerProblem.CoverOpen,
                _ => ScannerProblem.Other,
            };
            if (problem == ScannerProblem.Other && !IsListed(scannerId)) problem = ScannerProblem.NotConnected;
            throw new ScannerException(problem, e);
        }
    }

    static bool IsListed(string scannerId)
    {
        try { return ScannerInfos().Any(i => (string)i.DeviceID == scannerId); }
        catch (COMException) { return false; }
    }

    Task<T> Run<T>(Func<T> action)
    {
        var done = new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);
        queue.Add(() =>
        {
            try { done.SetResult(action()); }
            catch (OperationCanceledException e) { done.SetCanceled(e.CancellationToken); }
            catch (Exception e) { done.SetException(e); }
        });
        return done.Task;
    }
}
