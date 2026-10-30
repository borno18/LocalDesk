using System.Runtime.InteropServices;

namespace LocalDesk.Host.Input;

public record TouchFrameContact(uint Id, int X, int Y, uint Flags);

/// <summary>One touch owner and complete Windows contact frames, including stationary fingers.</summary>
public sealed class TouchInjectionService : IDisposable
{
    private readonly InputService _input;
    private readonly Func<IReadOnlyList<TouchFrameContact>, bool> _inject;
    private readonly Dictionary<uint, TouchFrameContact> _contacts = new();
    private readonly object _sync = new();
    private readonly System.Threading.Timer? _timer;
    private string? _owner;
    private long _lastHeartbeat;
    private bool _initialized;
    public string? LastError { get; private set; }
    public int ActiveContacts { get { lock (_sync) return _contacts.Count; } }
    private const uint Update = 0x20000 | 2 | 4;
    private const uint Down = 0x10000 | 2 | 4;
    private const uint Up = 0x40000;

    public TouchInjectionService(InputService input,
        Func<IReadOnlyList<TouchFrameContact>, bool>? injector = null, bool runTimer = true)
    {
        _input = input;
        _inject = injector ?? InjectNative;
        if (runTimer) _timer = new System.Threading.Timer(_ => Tick(), null, 40, 40);
    }

    public bool Contact(string owner, uint id, double x, double y, string state)
    {
        lock (_sync)
        {
            LastError = null;
            if (id is < 1 or > 10 || !double.IsFinite(x) || !double.IsFinite(y) ||
                x < 0 || x > 1 || y < 0 || y > 1 || state is not ("down" or "move" or "up" or "cancel"))
                return Fail("Invalid touch contact");
            if (_owner != null && _owner != owner) return Fail("Another client is using touch control");
            bool exists = _contacts.TryGetValue(id, out var previous);
            if ((state == "down" && exists) || (state != "down" && !exists))
                return Fail("Unexpected touch contact state; lift your fingers and retry");
            var (pixelX, pixelY) = CoordinateMapper.ToScreenCoordinates(x, y,
                _input.ScreenWidth, _input.ScreenHeight, _input.ScreenLeft, _input.ScreenTop);
            bool ending = state is "up" or "cancel";
            // Windows requires UP at the exact location of the last successful UPDATE.
            var contact = ending
                ? previous! with { Flags = Up | (state == "cancel" ? 0x8000u : 0) }
                : new TouchFrameContact(id, pixelX, pixelY, state == "down" ? Down : Update);
            var frame = _contacts.Values.Where(c => c.Id != id).Select(c => c with { Flags = Update }).ToList();
            frame.Add(contact);
            if (!_inject(frame))
            {
                CancelCore();
                return Fail(LastError ?? "Windows rejected touch input. Use trackpad mode or check the host log.");
            }
            if (ending) _contacts.Remove(id);
            else _contacts[id] = contact with { Flags = Update };
            _owner = _contacts.Count == 0 ? null : owner;
            _lastHeartbeat = Environment.TickCount64;
            return true;
        }
    }
    public void KeepAlive(string owner)
    {
        lock (_sync) if (_owner == owner) _lastHeartbeat = Environment.TickCount64;
    }
    public void Cancel(string? owner = null)
    {
        lock (_sync) if (owner == null || _owner == owner) CancelCore();
    }
    private void CancelCore()
    {
        if (_contacts.Count > 0)
            _inject(_contacts.Values.Select(c => c with { Flags = Up | 0x8000 }).ToArray());
        _contacts.Clear();
        _owner = null;
    }
    private void Tick()
    {
        lock (_sync)
        {
            if (_contacts.Count == 0) return;
            if (Environment.TickCount64 - _lastHeartbeat > 2000) { CancelCore(); return; }
            if (!_inject(_contacts.Values.ToArray())) CancelCore();
        }
    }
    private bool Fail(string message) { LastError = message; return false; }
    public void Dispose() { _timer?.Dispose(); Cancel(); }

    [StructLayout(LayoutKind.Sequential)]
    private struct Point { public int X, Y; }
    [StructLayout(LayoutKind.Sequential)]
    private struct Rect { public int Left, Top, Right, Bottom; }
    [StructLayout(LayoutKind.Sequential)]
    private struct PointerInfo
    {
        public uint Type, Id, FrameId, Flags;
        public nint Source, Target;
        public Point Pixel, Himetric, PixelRaw, HimetricRaw;
        public uint Time, History;
        public int InputData;
        public uint KeyStates;
        public ulong PerformanceCount;
        public uint ButtonChange;
    }
    [StructLayout(LayoutKind.Sequential)]
    private struct NativeTouch
    {
        public PointerInfo Pointer;
        public uint Flags, Mask;
        public Rect Area, AreaRaw;
        public uint Orientation, Pressure;
    }
    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool InitializeTouchInjection(uint maxCount, uint feedback);
    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool InjectTouchInput(uint count, [In] NativeTouch[] contacts);

    private bool InjectNative(IReadOnlyList<TouchFrameContact> contacts)
    {
        if (!_initialized)
        {
            if (!InitializeTouchInjection(10, 3))
                return Fail($"Windows touch initialization failed ({Marshal.GetLastWin32Error()})");
            _initialized = true;
        }
        var frame = contacts.Select(c => new NativeTouch {
            Pointer = new PointerInfo { Type = 2, Id = c.Id, Flags = c.Flags,
                Pixel = new Point { X = c.X, Y = c.Y } },
            Mask = 1,
            Area = new Rect { Left = c.X - 2, Top = c.Y - 2, Right = c.X + 2, Bottom = c.Y + 2 }
        }).ToArray();
        for (int attempt = 0; attempt < 3; attempt++)
        {
            if (InjectTouchInput((uint)frame.Length, frame)) return true;
            int error = Marshal.GetLastWin32Error();
            if (error != 21) return Fail($"Windows touch injection failed ({error}). Elevated apps and secure screens cannot be controlled.");
            Thread.Sleep(1); // ERROR_NOT_READY: Windows requires spacing between injected frames.
        }
        return Fail("Windows touch input is busy; lift your fingers and retry");
    }
}
