using TelaFlow;
using System.Threading.Tasks;
Display[] both = Desktop.Items;
var settings = Profiles.Create(both);
Profiles.Validate(settings);
var cliData = "Monitor 1:\r\n  Monitor: DELA1C4\r\n  Monitor Number: 2\r\n  Resolution: 1920x1080\r\nMonitor 2:\r\n  Monitor: AUS32E0\r\n  Monitor Number: 1\r\n  Resolution: 2560x1440\r\n";
void Check(bool result, string label)
{
    if (!result) throw new InvalidOperationException(label);
    Console.WriteLine("OK " + label);
}
Check(FancyZones.FindMonitor(cliData, both[0]) == "2", "CLI reversed indexes");
Check(FancyZones.FindMonitor(cliData, both[1]) == "1", "CLI second display");
Check(FancyZones.FindMonitor(cliData + cliData, both[1]) == null, "CLI ambiguous");
Check(FancyZones.FindMonitor("", both[1]) == null, "CLI missing");
using var engine = new Engine();
engine.Configure(settings);
settings.Enabled = true;
await Task.Delay(1100);
Check(Desktop.Calls == 0, "paused and snapshot");
engine.Apply();
await Task.Delay(1200);
Check(Desktop.Calls == 1 && Desktop.Last == both[1].Id, "paused apply once");
engine.Configure(settings);
await Task.Delay(1600);
Check(Desktop.Calls == 2, "automatic apply and manual override");
Desktop.Items = [both[0]];
await Task.Delay(2100);
Check(Desktop.Calls == 3 && Desktop.Last == both[0].Id, "change detected");
namespace TelaFlow
{
    public record AppWindow(nint Handle, string Exe, int ProcessId);
    public static class Desktop
    {
        public static Display[] Items = [new("AUS32E0", "A", "1", true, 0, 0, 2560, 1440), new("DELA1C4", "D", "2", false, 2560, 0, 1920, 1080)];
        public static int Calls;
        public static string Last = "";
        [System.Runtime.InteropServices.DllImport("user32.dll")] private static extern nint GetDesktopWindow();
        public static Display[] Displays() => Items;
        public static AppWindow[] Windows() => [new(GetDesktopWindow(), "firefox.exe", 91)];
        public static bool Place(AppWindow app, Display d, string p) { Calls++; Last = d.Id; return true; }
    }
}
