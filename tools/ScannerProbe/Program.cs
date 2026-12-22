using System.Runtime.InteropServices;

// Hardware check. Run: ScannerProbe watch [seconds] | poll [seconds] [every] | scan [--duplex]
if (args.FirstOrDefault() == "app") { await AppScan.RunAsync(args); return; }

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

    if (args.FirstOrDefault() == "poll")
    {
        // Uses a scan attempt as the paper sensor: an empty feeder answers 0x80210003.
        var total = int.Parse(args[1]);
        var every = int.Parse(args[2]);
        dynamic d = Connect();
        d.Properties["3088"].Value = 1;
        dynamic it = d.Items[1];
        it.Properties["6147"].Value = 100;
        it.Properties["6148"].Value = 100;
        var run = System.Diagnostics.Stopwatch.StartNew();
        while (run.Elapsed.TotalSeconds < total)
        {
            var started = run.Elapsed.TotalSeconds;
            string result;
            try { dynamic image = it.Transfer("{B96B3CAB-0728-11D3-9D7B-0000F81EF32E}"); result = $"PAGE {image.Width}x{image.Height}"; }
            catch (COMException e) { result = $"0x{e.HResult:X8}"; }
            Console.WriteLine($"{started,5:0.0}s {result} took {run.Elapsed.TotalSeconds - started:0.00}s");
            if (!result.StartsWith("PAGE")) Thread.Sleep(every * 1000);
        }
        return;
    }

    dynamic device = Connect();
    device.Properties["3088"].Value = args.Contains("--duplex") ? 5 : 1;
    device.Properties["3096"].Value = int.Parse(args.FirstOrDefault(a => a.StartsWith("--pages="))?[8..] ?? "1");
    dynamic item = device.Items[1];
    item.Properties["6147"].Value = 100;
    item.Properties["6148"].Value = 100;
    var timer = System.Diagnostics.Stopwatch.StartNew();
    var stops = 0;
    for (var page = 1; page <= 50; page++)
    {
        try
        {
            dynamic image = item.Transfer("{B96B3CAB-0728-11D3-9D7B-0000F81EF32E}");
            stops = 0;
            Console.WriteLine($"{timer.Elapsed.TotalSeconds,5:0.0}s page {page}: {image.Width}x{image.Height} frames={image.FrameCount}");
        }
        catch (COMException e)
        {
            Console.WriteLine($"{timer.Elapsed.TotalSeconds,5:0.0}s stop: 0x{e.HResult:X8}");
            if (++stops == 2) break;
            continue;
        }
    }
}
