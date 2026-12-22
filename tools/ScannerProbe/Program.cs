using System.Runtime.InteropServices;

// Hardware check. Run: ScannerProbe watch [seconds] | ScannerProbe scan [--duplex]
var staThread = new Thread(() => Run(args));
staThread.SetApartmentState(ApartmentState.STA);
staThread.Start();
staThread.Join();

static dynamic Connect()
{
    dynamic manager = Activator.CreateInstance(Type.GetTypeFromProgID("WIA.DeviceManager", true)!)!;
    foreach (dynamic info in manager.DeviceInfos)
        if ((int)info.Type == 1) return info.Connect();
    throw new InvalidOperationException("No scanner found.");
}

static int Status(dynamic device) => (int)device.Properties["3087"].Value;

static void Run(string[] args)
{
    if (args.FirstOrDefault() == "watch")
    {
        var seconds = args.Length > 1 ? int.Parse(args[1]) : 45;
        dynamic held = Connect();
        string last = "";
        var clock = System.Diagnostics.Stopwatch.StartNew();
        while (clock.Elapsed.TotalSeconds < seconds)
        {
            string line;
            try { line = $"held={Status(held)} fresh={Status(Connect())}"; }
            catch (COMException e) { line = $"error 0x{e.HResult:X8}"; }
            if (line != last) Console.WriteLine($"{clock.Elapsed.TotalSeconds,5:0.0}s {line}");
            last = line;
            Thread.Sleep(500);
        }
        return;
    }

    dynamic device = Connect();
    device.Properties["3088"].Value = args.Contains("--duplex") ? 5 : 1;
    dynamic item = device.Items[1];
    item.Properties["6147"].Value = 100;
    item.Properties["6148"].Value = 100;
    var timer = System.Diagnostics.Stopwatch.StartNew();
    for (var page = 1; page <= 50; page++)
    {
        try
        {
            dynamic image = item.Transfer("{B96B3CAB-0728-11D3-9D7B-0000F81EF32E}");
            Console.WriteLine($"{timer.Elapsed.TotalSeconds,5:0.0}s page {page}: {image.Width}x{image.Height} frames={image.FrameCount}");
        }
        catch (COMException e)
        {
            Console.WriteLine($"{timer.Elapsed.TotalSeconds,5:0.0}s stop: 0x{e.HResult:X8} {e.Message}");
            break;
        }
    }
}
