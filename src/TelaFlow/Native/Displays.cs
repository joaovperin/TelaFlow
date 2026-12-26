using Microsoft.Win32;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Text;

namespace TelaFlow;

public static partial class Desktop
{
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct DeviceInfo
    {
        public int Size;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string Name;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Description;
        public uint Flags;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Interface;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Key;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Rect
    {
        public int Left, Top, Right, Bottom;
        public readonly Rectangle Bounds => Rectangle.FromLTRB(Left, Top, Right, Bottom);
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct MonitorInfo
    {
        public int Size;
        public Rect Full, Work;
        public uint Flags;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string Device;
    }

    private delegate bool MonitorVisitor(nint monitor, nint dc, nint rect, nint data);
    [DllImport("user32")] private static extern bool EnumDisplayMonitors(nint dc, nint clip, MonitorVisitor visitor, nint data);
    [DllImport("user32", CharSet = CharSet.Unicode)] private static extern bool GetMonitorInfo(nint monitor, ref MonitorInfo info);
    [DllImport("user32", CharSet = CharSet.Unicode)] private static extern bool EnumDisplayDevices(string device, uint index, ref DeviceInfo info, uint flags);

    private static List<MonitorInfo> Monitors()
    {
        var list = new List<MonitorInfo>();
        EnumDisplayMonitors(0, 0, (handle, _, _, _) =>
        {
            var info = new MonitorInfo { Size = Marshal.SizeOf<MonitorInfo>() };
            if (GetMonitorInfo(handle, ref info)) list.Add(info);
            return true;
        }, 0);
        return list;
    }

    public static Display[] Displays()
    {
        var items = Monitors().Select(m => (Info: m, Device: Identify(m.Device))).ToList();
        return items.Select(item =>
        {
            var (m, (model, name, port)) = item;
            string id = items.Count(i => i.Device.Model == model) > 1 ? $"{model}:{port}" : model;
            var b = m.Full.Bounds;
            return new Display(id, name, m.Device, (m.Flags & 1) != 0, b.X, b.Y, b.Width, b.Height);
        }).OrderByDescending(d => d.Primary).ThenBy(d => d.X).ThenBy(d => d.Y).ToArray();
    }

    private static (string Model, string Name, string Port) Identify(string device)
    {
        const uint DeviceInterface = 1;
        for (uint i = 0; ; i++)
        {
            var info = new DeviceInfo { Size = Marshal.SizeOf<DeviceInfo>() };
            if (!EnumDisplayDevices(device, i, ref info, DeviceInterface)) break;
            if ((info.Flags & 1) == 0) continue;
            var parts = info.Interface.Split('#');
            if (parts.Length < 3) continue;
            string model = parts[1].ToUpperInvariant(), port = parts[2].ToUpperInvariant();
            return (model, EdidName(model, port) ?? info.Description, port);
        }
        return (device, device, device);
    }

    private static string? EdidName(string model, string port)
    {
        try
        {
            var path = $@"SYSTEM\CurrentControlSet\Enum\DISPLAY\{model}\{port}\Device Parameters";
            using var key = Registry.LocalMachine.OpenSubKey(path);
            if (key?.GetValue("EDID") is byte[] { Length: >= 128 } data)
            {
                // EDID base block has four 18-byte descriptors. FC identifies the product name.
                for (int i = 54; i < 126; i += 18)
                    if (data[i] == 0 && data[i + 1] == 0 && data[i + 3] == 0xfc)
                        return Encoding.ASCII.GetString(data, i + 5, 13).Trim('\0', '\r', '\n', ' ');
            }
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or IOException or System.Security.SecurityException) { }
        return null;
    }
}
