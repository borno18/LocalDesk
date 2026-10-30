using System.Diagnostics;
using System.Runtime.InteropServices;
using Vortice.Direct3D;
using Vortice.Direct3D11;
using Vortice.DXGI;

namespace LocalDesk.Host.Capture;

public record CapturedFrame(int Width, int Height, byte[] BgraPixels);

/// <summary>
/// Captures desktop frames using DXGI Desktop Duplication.
/// Gracefully handles lock screens, display power states, and resolution changes.
/// </summary>
public class CaptureService : IDisposable
{
    private int _targetFps;
    private int _targetWidth;
    private int _targetHeight;
    private int _profileWidth;
    private int _profileHeight;
    private int _outputIndex = 0;
    private string? _displayName;
    private DisplayInfo? _gdiDisplay;
    private readonly object _captureLock = new();

    private ID3D11Device? _device;
    private ID3D11DeviceContext? _context;
    private IDXGIOutputDuplication? _duplication;
    private ID3D11Texture2D? _stagingTexture;

    private int _sourceWidth;
    private int _sourceHeight;
    private bool _isDisposed;
    private DateTime _lastRetryTime = DateTime.MinValue;

    public event Action<CapturedFrame>? FrameCaptured;
    public bool IsCapturingActive => _duplication != null || _gdiDisplay != null;
    public string StatusMessage { get; private set; } = "Not initialized";
    public int TargetFps => _targetFps;
    public int TargetWidth => _targetWidth;
    public int TargetHeight => _targetHeight;

    public CaptureService(int targetWidth = 1920, int targetHeight = 1080, int targetFps = 60)
    {
        _targetWidth = _profileWidth = targetWidth;
        _targetHeight = _profileHeight = targetHeight;
        _targetFps = targetFps;
    }

    public void SetProfile(int width, int height, int fps)
    {
        lock (_captureLock)
        {
            _profileWidth = width;
            _profileHeight = height;
            UpdateDimensions();
            _targetFps = fps;
        }
    }

    private void UpdateDimensions()
    {
        if (_sourceWidth <= 0 || _sourceHeight <= 0)
        {
            _targetWidth = _profileWidth;
            _targetHeight = _profileHeight;
            return;
        }
        double scale = Math.Min((double)_profileWidth / _sourceWidth, (double)_profileHeight / _sourceHeight);
        _targetWidth = Math.Max(2, (int)(_sourceWidth * scale) / 2 * 2);
        _targetHeight = Math.Max(2, (int)(_sourceHeight * scale) / 2 * 2);
    }

    public void SwitchDisplay(int outputIndex)
    {
        lock (_captureLock)
        {
            _displayName = DisplayManager.GetDisplays().FirstOrDefault(d => d.Index == outputIndex)?.Name;
            Initialize(outputIndex);
        }
    }

    /// <summary>
    /// Attempts to initialize or re-initialize DXGI Desktop Duplication.
    /// </summary>
    public bool Initialize(int outputIndex = 0)
    {
        lock (_captureLock) return InitializeCore(outputIndex);
    }

    private bool InitializeCore(int outputIndex)
    {
        if (_isDisposed) return false;
        _outputIndex = outputIndex;
        CleanupDxgi();
        _gdiDisplay = null;
        var displays = DisplayManager.GetDisplays();
        var selected = _displayName == null
            ? displays.FirstOrDefault(d => d.Index == outputIndex)
            : displays.FirstOrDefault(d => d.Name == _displayName);
        if (selected == null)
        {
            StatusMessage = "Selected display disconnected";
            return false;
        }
        _displayName = selected.Name;
        _sourceWidth = selected.Width;
        _sourceHeight = selected.Height;
        UpdateDimensions();
        if (selected.AdapterIndex < 0) return UseGdiCapture(selected);

        try
        {
            using var factory = DXGI.CreateDXGIFactory1<IDXGIFactory1>();
            factory.EnumAdapters1((uint)selected.AdapterIndex, out var adapter);
            using var selectedAdapter = adapter;
            var res = D3D11.D3D11CreateDevice(
                selectedAdapter,
                DriverType.Unknown,
                DeviceCreationFlags.BgraSupport,
                new[] { FeatureLevel.Level_11_1, FeatureLevel.Level_11_0 },
                out _device,
                out _context);

            if (!res.Success || _device == null || _context == null)
            {
                if (selected.IsVirtual) return UseGdiCapture(selected);
                StatusMessage = $"D3D11CreateDevice failed: {res}";
                return false;
            }

            using var dxgiDevice = _device.QueryInterface<IDXGIDevice>();
            dxgiDevice.GetParent<IDXGIAdapter>(out var captureAdapter);
            if (captureAdapter == null)
            {
                StatusMessage = "Failed to query DXGI adapter";
                return false;
            }

            var enumRes = captureAdapter.EnumOutputs((uint)selected.OutputIndex, out var output);
            captureAdapter.Dispose();

            if (!enumRes.Success || output == null)
            {
                StatusMessage = $"Failed to get output {outputIndex}: {enumRes}";
                return false;
            }

            var bounds = output.Description.DesktopCoordinates;
            _sourceWidth = bounds.Right - bounds.Left;
            _sourceHeight = bounds.Bottom - bounds.Top;

            using var output1 = output.QueryInterface<IDXGIOutput1>();
            output.Dispose();

            if (output1 == null)
            {
                StatusMessage = "Output does not support IDXGIOutput1";
                return false;
            }

            try
            {
                _duplication = output1.DuplicateOutput(_device);
                StatusMessage = $"Active ({_sourceWidth}x{_sourceHeight})";
                CreateStagingTexture();
                return true;
            }
            catch (Exception ex)
            {
                // Typically E_ACCESSDENIED when session is locked, sleeping, or held by another app
                if (selected.IsVirtual) return UseGdiCapture(selected);
                StatusMessage = $"Duplication suspended: {ex.Message}";
                return false;
            }
        }
        catch (Exception ex)
        {
            if (selected.IsVirtual) return UseGdiCapture(selected);
            StatusMessage = $"Initialization error: {ex.Message}";
            return false;
        }
    }

    private bool UseGdiCapture(DisplayInfo display)
    {
        CleanupDxgi();
        _gdiDisplay = display;
        StatusMessage = $"Windows GDI capture for {display.Name} ({display.Width}x{display.Height})";
        Console.WriteLine($"  [Capture] {StatusMessage}; DXGI duplication is unavailable on this display.");
        return true;
    }

    private bool TryGdiCapture(out CapturedFrame? frame)
    {
        frame = null;
        try
        {
            var display = DisplayManager.GetDisplays().FirstOrDefault(d => d.Name == _displayName);
            if (display == null) throw new InvalidOperationException("Selected display disconnected");
            _sourceWidth = display.Width;
            _sourceHeight = display.Height;
            UpdateDimensions();
            using var source = new System.Drawing.Bitmap(display.Width, display.Height,
                System.Drawing.Imaging.PixelFormat.Format32bppArgb);
            using (var graphics = System.Drawing.Graphics.FromImage(source))
                graphics.CopyFromScreen(display.Left, display.Top, 0, 0, source.Size);
            using var scaled = new System.Drawing.Bitmap(_targetWidth, _targetHeight,
                System.Drawing.Imaging.PixelFormat.Format32bppArgb);
            using (var graphics = System.Drawing.Graphics.FromImage(scaled))
                graphics.DrawImage(source, 0, 0, _targetWidth, _targetHeight);
            var data = scaled.LockBits(new System.Drawing.Rectangle(0, 0, _targetWidth, _targetHeight),
                System.Drawing.Imaging.ImageLockMode.ReadOnly, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
            try
            {
                var pixels = new byte[_targetWidth * _targetHeight * 4];
                for (int y = 0; y < _targetHeight; y++)
                    Marshal.Copy(data.Scan0 + y * data.Stride, pixels, y * _targetWidth * 4, _targetWidth * 4);
                frame = new CapturedFrame(_targetWidth, _targetHeight, pixels);
                StatusMessage = $"Windows GDI capture active: {display.Name}";
                return true;
            }
            finally { scaled.UnlockBits(data); }
        }
        catch (Exception ex)
        {
            StatusMessage = $"Windows capture unavailable: {ex.Message}";
            _gdiDisplay = null;
            return false;
        }
    }

    private void CreateStagingTexture()
    {
        if (_device == null || _sourceWidth <= 0 || _sourceHeight <= 0) return;

        _stagingTexture?.Dispose();

        var desc = new Texture2DDescription
        {
            Width = (uint)_sourceWidth,
            Height = (uint)_sourceHeight,
            MipLevels = 1,
            ArraySize = 1,
            Format = Format.B8G8R8A8_UNorm,
            SampleDescription = new SampleDescription(1, 0),
            Usage = ResourceUsage.Staging,
            BindFlags = BindFlags.None,
            CPUAccessFlags = CpuAccessFlags.Read,
            MiscFlags = ResourceOptionFlags.None
        };

        _stagingTexture = _device.CreateTexture2D(desc);
    }

    /// <summary>
    /// Captures one frame. Returns true if desktop frame was acquired,
    /// or false if timed out / suspended.
    /// </summary>
    public bool TryCaptureFrame(int timeoutMs, out CapturedFrame? frame)
    {
        lock (_captureLock) return TryCaptureFrameCore(timeoutMs, out frame);
    }

    private bool TryCaptureFrameCore(int timeoutMs, out CapturedFrame? frame)
    {
        frame = null;
        if (_isDisposed) return false;
        if (_gdiDisplay != null) return TryGdiCapture(out frame);

        if (_duplication == null)
        {
            // Backoff retry every 2 seconds if suspended
            if ((DateTime.UtcNow - _lastRetryTime).TotalSeconds >= 2.0)
            {
                _lastRetryTime = DateTime.UtcNow;
                Initialize(_outputIndex);
            }

            return false;
        }

        try
        {
            var res = _duplication.AcquireNextFrame((uint)timeoutMs, out var frameInfo, out var desktopResource);

            if (res.Code == unchecked((int)0x887A0027) /* DXGI_ERROR_WAIT_TIMEOUT */)
            {
                return false;
            }

            if (!res.Success)
            {
                // Access lost (resolution change, lock, UAC)
                StatusMessage = $"Access lost: {res}";
                CleanupDxgi();
                return false;
            }

            try
            {
                if (_context == null || _stagingTexture == null) return false;

                using var desktopTexture = desktopResource.QueryInterface<ID3D11Texture2D>();
                _context.CopyResource(_stagingTexture, desktopTexture);

                var mapped = _context.Map(_stagingTexture, 0, MapMode.Read, Vortice.Direct3D11.MapFlags.None);
                try
                {
                    // Copy BGRA bytes
                    int rowPitch = (int)mapped.RowPitch;
                    int targetRowSize = _targetWidth * 4;
                    byte[] pixels = new byte[_targetWidth * _targetHeight * 4];

                    // Software nearest-neighbor scale from source to target
                    unsafe
                    {
                        byte* srcPtr = (byte*)mapped.DataPointer.ToPointer();
                        fixed (byte* dstPtr = pixels)
                        {
                            for (int y = 0; y < _targetHeight; y++)
                            {
                                int srcY = (y * _sourceHeight) / _targetHeight;
                                byte* srcRow = srcPtr + (srcY * rowPitch);
                                byte* dstRow = dstPtr + (y * targetRowSize);

                                for (int x = 0; x < _targetWidth; x++)
                                {
                                    int srcX = (x * _sourceWidth) / _targetWidth;
                                    *(int*)(dstRow + (x * 4)) = *(int*)(srcRow + (srcX * 4));
                                }
                            }
                        }
                    }

                    frame = new CapturedFrame(_targetWidth, _targetHeight, pixels);
                    FrameCaptured?.Invoke(frame);
                    return true;
                }
                finally
                {
                    _context.Unmap(_stagingTexture, 0);
                }
            }
            finally
            {
                desktopResource.Dispose();
                _duplication.ReleaseFrame();
            }
        }
        catch (Exception ex)
        {
            StatusMessage = $"Capture error: {ex.Message}";
            CleanupDxgi();
            return false;
        }
    }

    private void CleanupDxgi()
    {
        _stagingTexture?.Dispose();
        _stagingTexture = null;

        _duplication?.Dispose();
        _duplication = null;

        _context?.Dispose();
        _context = null;

        _device?.Dispose();
        _device = null;
    }

    public void Dispose()
    {
        lock (_captureLock)
        {
            if (_isDisposed) return;
            _isDisposed = true;
            _gdiDisplay = null;
            CleanupDxgi();
        }
    }
}
