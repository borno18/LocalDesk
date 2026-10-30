using System.Runtime.InteropServices;

namespace LocalDesk.Host.Input;

public record PointerMoveMessage(string Type, double X, double Y);
public record PointerButtonMessage(string Type, string Button, string State);
public record PointerScrollMessage(string Type, double DeltaX, double DeltaY);
public record KeyboardKeyMessage(string Type, string Code, string State);

/// <summary>
/// Maps normalized coordinates (0.0 to 1.0) to screen pixel coordinates.
/// </summary>
public static class CoordinateMapper
{
    public static (int X, int Y) ToScreenCoordinates(double normX, double normY, int screenWidth, int screenHeight, int left = 0, int top = 0)
    {
        // Clamp to valid [0.0, 1.0] range
        normX = Math.Clamp(normX, 0.0, 1.0);
        normY = Math.Clamp(normY, 0.0, 1.0);

        int x = (int)Math.Round(normX * (screenWidth - 1));
        int y = (int)Math.Round(normY * (screenHeight - 1));

        return (x + left, y + top);
    }
}

/// <summary>
/// Inject authorized mouse and keyboard input into Windows using Win32 SendInput / SetCursorPos.
/// </summary>
public class InputService
{
    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool SetCursorPos(int X, int Y);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern uint SendInput(uint nInputs, [In] INPUT[] pInputs, int cbSize);

    [DllImport("user32.dll")]
    private static extern void mouse_event(uint dwFlags, int dx, int dy, int dwData, UIntPtr dwExtraInfo);

    private const uint MOUSEEVENTF_LEFTDOWN = 0x0002;
    private const uint MOUSEEVENTF_LEFTUP = 0x0004;
    private const uint MOUSEEVENTF_RIGHTDOWN = 0x0008;
    private const uint MOUSEEVENTF_RIGHTUP = 0x0010;
    private const uint MOUSEEVENTF_MIDDLEDOWN = 0x0020;
    private const uint MOUSEEVENTF_MIDDLEUP = 0x0040;
    private const uint MOUSEEVENTF_WHEEL = 0x0800;

    private const uint INPUT_KEYBOARD = 1;
    private const uint KEYEVENTF_KEYUP = 0x0002;

    [StructLayout(LayoutKind.Sequential)]
    private struct INPUT
    {
        public uint type;
        public InputUnion u;
    }

    [StructLayout(LayoutKind.Explicit)]
    private struct InputUnion
    {
        [FieldOffset(0)] public MOUSEINPUT mi;
        [FieldOffset(0)] public KEYBDINPUT ki;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MOUSEINPUT
    {
        public int dx;
        public int dy;
        public uint mouseData;
        public uint dwFlags;
        public uint time;
        public UIntPtr dwExtraInfo;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct KEYBDINPUT
    {
        public ushort wVk;
        public ushort wScan;
        public uint dwFlags;
        public uint time;
        public UIntPtr dwExtraInfo;
    }

    public int ScreenLeft { get; set; }
    public int ScreenTop { get; set; }

    public int ScreenWidth { get; set; } = 1920;
    public int ScreenHeight { get; set; } = 1080;

    public InputService(int screenWidth = 1920, int screenHeight = 1080)
    {
        ScreenWidth = screenWidth;
        ScreenHeight = screenHeight;
    }

    public bool MovePointer(double normX, double normY)
    {
        var (x, y) = CoordinateMapper.ToScreenCoordinates(normX, normY, ScreenWidth, ScreenHeight, ScreenLeft, ScreenTop);
        return SetCursorPos(x, y);
    }

    public void SendMouseButton(string button, string state)
    {
        uint flag = 0;
        bool isDown = state.Equals("down", StringComparison.OrdinalIgnoreCase);

        switch (button.ToLowerInvariant())
        {
            case "left":
                flag = isDown ? MOUSEEVENTF_LEFTDOWN : MOUSEEVENTF_LEFTUP;
                break;
            case "right":
                flag = isDown ? MOUSEEVENTF_RIGHTDOWN : MOUSEEVENTF_RIGHTUP;
                break;
            case "middle":
                flag = isDown ? MOUSEEVENTF_MIDDLEDOWN : MOUSEEVENTF_MIDDLEUP;
                break;
            default:
                return;
        }

        mouse_event(flag, 0, 0, 0, UIntPtr.Zero);
    }

    public void SendScroll(double deltaX, double deltaY)
    {
        if (Math.Abs(deltaY) > 0.001)
        {
            // Windows standard scroll increment is 120 (WHEEL_DELTA)
            int scrollAmount = (int)(-deltaY * 120);
            mouse_event(MOUSEEVENTF_WHEEL, 0, 0, scrollAmount, UIntPtr.Zero);
        }
    }

    public void SendKey(string code, string state)
    {
        ushort vk = MapCodeToVk(code);
        if (vk == 0) return;

        bool isKeyUp = state.Equals("up", StringComparison.OrdinalIgnoreCase);

        var input = new INPUT
        {
            type = INPUT_KEYBOARD,
            u = new InputUnion
            {
                ki = new KEYBDINPUT
                {
                    wVk = vk,
                    wScan = 0,
                    dwFlags = isKeyUp ? KEYEVENTF_KEYUP : 0,
                    time = 0,
                    dwExtraInfo = UIntPtr.Zero
                }
            }
        };

        SendInput(1, new[] { input }, Marshal.SizeOf<INPUT>());
    }

    public bool SendText(string text)
    {
        var inputs = new List<INPUT>();
        foreach (char character in text)
        {
            foreach (uint flags in new uint[] { 4, 4 | KEYEVENTF_KEYUP })
                inputs.Add(new INPUT { type = INPUT_KEYBOARD, u = new InputUnion {
                    ki = new KEYBDINPUT { wScan = character, dwFlags = flags } } });
        }
        return inputs.Count == 0 || SendInput((uint)inputs.Count, inputs.ToArray(), Marshal.SizeOf<INPUT>()) == inputs.Count;
    }

    /// <summary>
    /// Maps DOM KeyboardEvent.code strings to Windows Virtual Key codes.
    /// </summary>
    private static ushort MapCodeToVk(string code) => code switch
    {
        // Letters
        "KeyA" => 0x41, "KeyB" => 0x42, "KeyC" => 0x43, "KeyD" => 0x44,
        "KeyE" => 0x45, "KeyF" => 0x46, "KeyG" => 0x47, "KeyH" => 0x48,
        "KeyI" => 0x49, "KeyJ" => 0x4A, "KeyK" => 0x4B, "KeyL" => 0x4C,
        "KeyM" => 0x4D, "KeyN" => 0x4E, "KeyO" => 0x4F, "KeyP" => 0x50,
        "KeyQ" => 0x51, "KeyR" => 0x52, "KeyS" => 0x53, "KeyT" => 0x54,
        "KeyU" => 0x55, "KeyV" => 0x56, "KeyW" => 0x57, "KeyX" => 0x58,
        "KeyY" => 0x59, "KeyZ" => 0x5A,

        // Numbers
        "Digit0" => 0x30, "Digit1" => 0x31, "Digit2" => 0x32, "Digit3" => 0x33,
        "Digit4" => 0x34, "Digit5" => 0x35, "Digit6" => 0x36, "Digit7" => 0x37,
        "Digit8" => 0x38, "Digit9" => 0x39,

        // Navigation & Editing
        "Backspace" => 0x08, "Tab" => 0x09, "Enter" => 0x0D, "Escape" => 0x1B,
        "Space" => 0x20, "PageUp" => 0x21, "PageDown" => 0x22, "End" => 0x23,
        "Home" => 0x24, "ArrowLeft" => 0x25, "ArrowUp" => 0x26, "ArrowRight" => 0x27,
        "ArrowDown" => 0x28, "Insert" => 0x2D, "Delete" => 0x2E,

        // Modifiers
        "ControlLeft" or "ControlRight" => 0x11,
        "ShiftLeft" or "ShiftRight" => 0x10,
        "AltLeft" or "AltRight" => 0x12,
        "MetaLeft" or "MetaRight" => 0x5B, // Windows key

        // Function keys
        "F1" => 0x70, "F2" => 0x71, "F3" => 0x72, "F4" => 0x73,
        "F5" => 0x74, "F6" => 0x75, "F7" => 0x76, "F8" => 0x77,
        "F9" => 0x78, "F10" => 0x79, "F11" => 0x7A, "F12" => 0x7B,

        _ => 0
    };
}

