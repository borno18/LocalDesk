using Vortice.DXGI;

namespace LocalDesk.Host.Capture;

public record DisplayInfo(int Index, string Name, int Width, int Height, bool IsPrimary);

/// <summary>
/// Enumerates monitors and resolutions using DXGI.
/// </summary>
public static class DisplayManager
{
    public static List<DisplayInfo> GetDisplays()
    {
        var list = new List<DisplayInfo>();

        try
        {
            using var factory = DXGI.CreateDXGIFactory1<IDXGIFactory1>();
            if (factory == null) return list;

            int globalIndex = 0;
            for (uint i = 0; factory.EnumAdapters1(i, out var adapter).Success; i++)
            {
                for (uint j = 0; adapter.EnumOutputs(j, out var output).Success; j++)
                {
                    var desc = output.Description;
                    if (desc.AttachedToDesktop)
                    {
                        var bounds = desc.DesktopCoordinates;
                        int width = bounds.Right - bounds.Left;
                        int height = bounds.Bottom - bounds.Top;
                        bool isPrimary = bounds.Left == 0 && bounds.Top == 0;

                        list.Add(new DisplayInfo(
                            globalIndex++,
                            desc.DeviceName,
                            width,
                            height,
                            isPrimary));
                    }
                    output.Dispose();
                }
                adapter.Dispose();
            }
        }
        catch
        {
            // Fallback for safety
        }

        return list;
    }
}

