using NTwain;
using NTwain.Data;
// Reads the TWAIN paper sensor. Run: TwainProbe [seconds]. Never starts a scan.
var seconds = args.Length > 0 ? int.Parse(args[0]) : 3;
PlatformInfo.Current.PreferNewDSM = false;
var session = new TwainSession(TWIdentity.CreateFromAssembly(DataGroups.Image, System.Reflection.Assembly.GetExecutingAssembly()));
Console.WriteLine($"open manager: {session.Open()}");
foreach (var s in session) Console.WriteLine($"source: {s.Name}");
var source = session.First(s => s.Name.Contains("Brother") || s.Name.Contains("ADS") || s.Name.Contains("TW-"));
Console.WriteLine($"open {source.Name}: {source.Open()}");
var c = source.Capabilities;
Console.WriteLine($"feederEnabled={c.CapFeederEnabled.GetCurrent()} set={c.CapFeederEnabled.SetValue(BoolType.True)}");
Console.WriteLine($"paperDetectable={c.CapPaperDetectable.IsSupported}/{c.CapPaperDetectable.GetCurrent()} feederLoaded supported={c.CapFeederLoaded.IsSupported}");
Console.WriteLine($"uiControllable={c.CapUIControllable.GetCurrent()} duplex={c.CapDuplex.GetCurrent()}");
var clock = System.Diagnostics.Stopwatch.StartNew(); string last = "";
while (clock.Elapsed.TotalSeconds < seconds)
{
    var t = clock.Elapsed.TotalSeconds;
    var line = $"loaded={c.CapFeederLoaded.GetCurrent()}";
    if (line != last) Console.WriteLine($"{t:0.0}s {line} (read took {(clock.Elapsed.TotalSeconds - t) * 1000:0} ms)");
    last = line; Thread.Sleep(400);
}
source.Close(); session.Close();
Environment.Exit(0);
