using System.Runtime.InteropServices;
using Vortice.DXGI;

namespace LocalDesk.Host.Capture;

public record DisplayInfo(int Index, string Name, int Width, int Height, bool IsPrimary,
    int Left = 0, int Top = 0, int AdapterIndex = -1, int OutputIndex = -1,
    bool IsVirtual = false, string Description = "");

public static class DisplayManager
{
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct DisplayDevice
    {
        public int Size;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string Name;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Description;
        public uint Flags;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Id;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Key;
    }
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern bool EnumDisplayDevices(string? device, uint index, ref DisplayDevice info, uint flags);

    public static bool IsVirtualDescription(string description) =>
        description.Contains("Virtual Display", StringComparison.OrdinalIgnoreCase) ||
        description.Contains("IddSample", StringComparison.OrdinalIgnoreCase) ||
        description.Contains("MTT", StringComparison.OrdinalIgnoreCase);

    private static List<DisplayDevice> GetDevices()
    {
        var devices = new List<DisplayDevice>();
        for (uint i = 0; ; i++)
        {
            var info = new DisplayDevice { Size = Marshal.SizeOf<DisplayDevice>() };
            if (!EnumDisplayDevices(null, i, ref info, 0)) break;
            devices.Add(info);
        }
        return devices;
    }
    public static bool HasVirtualDriver() => GetDevices().Any(d => IsVirtualDescription(d.Description));

    public static List<DisplayInfo> GetDisplays()
    {
        var outputs = new Dictionary<string, (int Adapter, int Output)>();
        try
        {
            using var factory = DXGI.CreateDXGIFactory1<IDXGIFactory1>();
            for (uint i = 0; factory.EnumAdapters1(i, out var adapter).Success; i++)
            using (adapter)
            {
                for (uint j = 0; adapter.EnumOutputs(j, out var output).Success; j++)
                using (output)
                    outputs[output.Description.DeviceName] = ((int)i, (int)j);
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine($"  [Display] DXGI unavailable; using Windows monitor enumeration: {ex.Message}");
        }
        var devices = GetDevices();
        var monitors = new List<DisplayInfo>();
        // EnumDisplayMonitors refreshes after topology changes; Screen.AllScreens caches.
        MonitorEnum callback = (nint monitor, nint dc, ref Rect rect, nint data) =>
        {
            var info = new MonitorInfo { Size = Marshal.SizeOf<MonitorInfo>(), Device = "" };
            if (!GetMonitorInfo(monitor, ref info)) return true;
            var device = devices.FirstOrDefault(d => d.Name == info.Device);
            var output = outputs.GetValueOrDefault(info.Device, (-1, -1));
            monitors.Add(new DisplayInfo(monitors.Count, info.Device,
                rect.Right - rect.Left, rect.Bottom - rect.Top, (info.Flags & 1) != 0,
                rect.Left, rect.Top, output.Item1, output.Item2,
                IsVirtualDescription(device.Description ?? ""), device.Description ?? info.Device));
            return true;
        };
        if (!EnumDisplayMonitors(0, 0, callback, 0))
            throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());
        return monitors;
    }
    [StructLayout(LayoutKind.Sequential)]
    private struct Rect { public int Left, Top, Right, Bottom; }
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct MonitorInfo
    {
        public int Size;
        public Rect Monitor, Work;
        public uint Flags;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string Device;
    }
    private delegate bool MonitorEnum(nint monitor, nint dc, ref Rect rect, nint data);
    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool EnumDisplayMonitors(nint dc, nint clip, MonitorEnum callback, nint data);
    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool GetMonitorInfo(nint monitor, ref MonitorInfo info);
}
