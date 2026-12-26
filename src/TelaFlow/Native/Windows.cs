using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Text;

namespace TelaFlow;

public record AppWindow(nint Handle, string Exe, int ProcessId = 0);

public static partial class Desktop
{
    private delegate bool WindowVisitor(nint handle, nint data);
    [DllImport("user32")] private static extern bool EnumWindows(WindowVisitor visitor, nint data);
    [DllImport("user32")] private static extern bool IsWindowVisible(nint h);
    [DllImport("user32")] private static extern bool IsIconic(nint h);
    [DllImport("user32")] private static extern bool IsZoomed(nint h);
    [DllImport("user32")] private static extern nint GetWindow(nint h, int command);
    [DllImport("user32")] private static extern int GetWindowLongW(nint h, int index);
    [DllImport("user32")] private static extern bool GetWindowRect(nint h, out Rect rect);
    [DllImport("user32")] private static extern int GetWindowTextLengthW(nint h);
    [DllImport("user32")] private static extern uint GetWindowThreadProcessId(nint h, out int pid);
    [DllImport("user32", CharSet = CharSet.Unicode)] private static extern int GetClassName(nint h, StringBuilder name, int size);
    [DllImport("dwmapi")] private static extern int DwmGetWindowAttribute(nint h, int attribute, out int value, int size);
    [DllImport("user32")] private static extern bool ShowWindowAsync(nint h, int command);
    [DllImport("user32")] private static extern bool SetWindowPos(nint h, nint after, int x, int y, int w, int height, uint flags);

    private static readonly HashSet<string> Excluded = new(StringComparer.OrdinalIgnoreCase)
    {
        "StartMenuExperienceHost", "SearchHost", "ShellExperienceHost", "TextInputHost",
        "LockApp", "SystemSettings", "ApplicationFrameHost", "Widgets", "dwm", "Taskmgr",
        "SecurityHealthSystray", "CredentialUIBroker", "LogonUI", "PowerToys", "TelaFlow"
    };

    public static IEnumerable<AppWindow> Windows()
    {
        var handles = new List<nint>();
        EnumWindows((h, _) => { handles.Add(h); return true; }, 0);
        var screens = Monitors();
        foreach (var h in handles)
        {
            var window = Inspect(h, screens, out _);
            if (window != null) yield return window;
        }
    }

    private static AppWindow? Inspect(nint h, List<MonitorInfo> screens, out Rectangle bounds)
    {
        bounds = default;
        GetWindowThreadProcessId(h, out int pid);
        if (pid <= 4 || pid == Environment.ProcessId || !IsWindowVisible(h) || IsIconic(h)
            || GetWindow(h, 4) != 0 // GW_OWNER
            || (GetWindowLongW(h, -16) & 0x40000000) != 0 // WS_CHILD
            || (GetWindowLongW(h, -20) & 0x08000080) != 0 // WS_EX_NOACTIVATE | WS_EX_TOOLWINDOW
            || DwmGetWindowAttribute(h, 14, out int cloaked, 4) != 0 || cloaked != 0
            || GetWindowTextLengthW(h) <= 0 || !GetWindowRect(h, out var rect)) return null;

        var box = rect.Bounds;
        if (box.Width < 80 || box.Height < 60 ||
            (!IsZoomed(h) && screens.Any(m => box.Contains(m.Full.Bounds)))) return null;

        var cls = new StringBuilder(256);
        if (GetClassName(h, cls, cls.Capacity) == 0 || cls.ToString() is
            "Shell_TrayWnd" or "Shell_SecondaryTrayWnd" or "Progman" or "WorkerW" or "#32770") return null;

        try
        {
            using var process = Process.GetProcessById(pid);
            var name = process.ProcessName;
            if (Excluded.Contains(name) || name.StartsWith("PowerToys.", StringComparison.OrdinalIgnoreCase)
                || (name.Equals("explorer", StringComparison.OrdinalIgnoreCase) && cls.ToString() != "CabinetWClass")) return null;
            bounds = box;
            return new AppWindow(h, name + ".exe", pid);
        }
        catch (Exception e) when (e is ArgumentException or InvalidOperationException or System.ComponentModel.Win32Exception)
        {
            return null; // The process exited or cannot be inspected.
        }
    }

    public static bool Place(AppWindow window, Display target, string position)
    {
        var screens = Monitors();
        var h = window.Handle;
        if (Inspect(h, screens, out var current) is not { } actual || actual != window) return false;
        var dest = screens.FirstOrDefault(m => m.Device == target.Device);
        var area = dest.Work.Bounds;
        if (area.IsEmpty || dest.Full.Bounds != new Rectangle(target.X, target.Y, target.Width, target.Height)) return false;

        var source = screens.MaxBy(m =>
        {
            var overlap = Rectangle.Intersect(current, m.Full.Bounds);
            return (long)overlap.Width * overlap.Height;
        });
        bool zoomed = IsZoomed(h);
        if (position == "keep" && source.Device == dest.Device && area.IntersectsWith(current)) return true;
        if (zoomed && position == "keep") position = "max";
        if (zoomed && position == "max" && source.Device == dest.Device) return true;
        var box = ComputeBounds(position, current, source.Work.Bounds, area);
        if (box.IsEmpty) return false;

        const int ShowNoActivate = 4;
        if (zoomed && !ShowWindowAsync(h, ShowNoActivate)) return false;
        const uint NoZOrder = 4, NoActivate = 0x10, NoOwnerZOrder = 0x200, AsyncWindowPos = 0x4000;
        return SetWindowPos(h, 0, box.X, box.Y, box.Width, box.Height,
            NoZOrder | NoActivate | NoOwnerZOrder | AsyncWindowPos);
    }

    internal static Rectangle ComputeBounds(string position, Rectangle current, Rectangle from, Rectangle to)
    {
        int x = to.X, y = to.Y, w = to.Width, h = to.Height, midX = x + w / 2, midY = y + h / 2;
        int width = Math.Min(w, current.Width), height = Math.Min(h, current.Height);
        return position switch
        {
            "keep" => new Rectangle(
                Math.Clamp(x + current.X - from.X, x, to.Right - width),
                Math.Clamp(y + current.Y - from.Y, y, to.Bottom - height), width, height),
            "max" => to,
            "left" => new(x, y, w / 2, h),
            "right" => new(midX, y, w - w / 2, h),
            "top" => new(x, y, w, h / 2),
            "bottom" => new(x, midY, w, h - h / 2),
            "bottom-left" => new(x, midY, w / 2, h - h / 2),
            "bottom-right" => new(midX, midY, w - w / 2, h - h / 2),
            _ => Rectangle.Empty
        };
    }
}
