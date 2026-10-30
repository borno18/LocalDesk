using System.ComponentModel;
using System.Runtime.InteropServices;

namespace LocalDesk.Host.Capture;

/// <summary>Uses an installed virtual monitor. Driver installation stays in Windows setup.</summary>
public sealed class VirtualDisplayService : IDisposable
{
    private uint? _previousTopology;
    public bool IsExtended { get; private set; }

    [DllImport("user32.dll")]
    private static extern int SetDisplayConfig(uint paths, nint pathArray, uint modes, nint modeArray, uint flags);
    [DllImport("user32.dll")]
    private static extern int GetDisplayConfigBufferSizes(uint flags, out uint paths, out uint modes);
    [DllImport("user32.dll")]
    private static extern int QueryDisplayConfig(uint flags, ref uint paths, nint pathArray,
        ref uint modes, nint modeArray, out uint topology);

    public async Task<DisplayInfo> ExtendAsync(CancellationToken cancellationToken)
    {
        if (!DisplayManager.HasVirtualDriver())
            throw new InvalidOperationException("Install Virtual Display Driver on the PC first. See the iPad display setup instructions.");
        if (!IsExtended)
        {
            const uint databaseCurrent = 4;
            int error = GetDisplayConfigBufferSizes(databaseCurrent, out uint paths, out uint modes);
            if (error != 0) throw new Win32Exception(error, "Cannot read the current Windows display layout");
            // DISPLAYCONFIG_PATH_INFO is 72 bytes; DISPLAYCONFIG_MODE_INFO is 64 bytes.
            nint pathData = Marshal.AllocHGlobal(checked((int)paths * 72));
            nint modeData = Marshal.AllocHGlobal(checked((int)modes * 64));
            try
            {
                error = QueryDisplayConfig(databaseCurrent, ref paths, pathData, ref modes, modeData, out uint topology);
                if (error != 0) throw new Win32Exception(error, "Cannot save the current Windows display layout");
                _previousTopology = topology;
            }
            finally { Marshal.FreeHGlobal(pathData); Marshal.FreeHGlobal(modeData); }
            error = SetDisplayConfig(0, 0, 0, 0, 0x80 | 0x4); // SDC_APPLY | SDC_TOPOLOGY_EXTEND
            if (error != 0)
            {
                _previousTopology = null;
                throw new Win32Exception(error, "Windows could not extend the desktop");
            }
            IsExtended = true;
        }
        try
        {
            for (int attempt = 0; attempt < 20; attempt++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var display = DisplayManager.GetDisplays().FirstOrDefault(d => d.IsVirtual && !d.IsPrimary);
                if (display != null) return display;
                await Task.Delay(250, cancellationToken);
            }
            throw new InvalidOperationException("No extended virtual monitor appeared. Enable one monitor in Virtual Driver Control on the PC, then try again.");
        }
        catch
        {
            Restore();
            throw;
        }
    }

    public void Restore()
    {
        if (_previousTopology is uint topology)
        {
            int error = SetDisplayConfig(0, 0, 0, 0, 0x80 | topology);
            if (error != 0) throw new Win32Exception(error, "Windows could not restore the previous display layout. Open Windows Display Settings to restore it.");
            _previousTopology = null;
        }
        IsExtended = false;
    }
    public void Dispose()
    {
        try { Restore(); }
        catch (Exception ex) { Console.WriteLine($"  [Display] {ex.Message}"); }
    }
}
