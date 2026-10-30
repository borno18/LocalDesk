using System.Runtime.InteropServices;
using System.Text;

namespace LocalDesk.Host.Input;

/// <summary>
/// Provides native Windows clipboard synchronization using Win32 API.
/// </summary>
public static class ClipboardService
{
    private const uint CF_UNICODETEXT = 13;
    private const uint GMEM_MOVEABLE = 0x0002;

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool OpenClipboard(IntPtr hWndNewOwner);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool CloseClipboard();

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool EmptyClipboard();

    [DllImport("user32.dll", SetLastError = true)]
    private static extern IntPtr GetClipboardData(uint uFormat);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern IntPtr SetClipboardData(uint uFormat, IntPtr hMem);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern IntPtr GlobalAlloc(uint uFlags, nuint dwBytes);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern IntPtr GlobalLock(IntPtr hMem);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool GlobalUnlock(IntPtr hMem);

    private static readonly object _clipboardLock = new();

    /// <summary>
    /// Gets current text from the Windows clipboard.
    /// </summary>
    public static string? GetText()
    {
        lock (_clipboardLock)
        {
            if (!OpenClipboard(IntPtr.Zero))
                return null;

            try
            {
                var handle = GetClipboardData(CF_UNICODETEXT);
                if (handle == IntPtr.Zero)
                    return null;

                var pointer = GlobalLock(handle);
                if (pointer == IntPtr.Zero)
                    return null;

                try
                {
                    return Marshal.PtrToStringUni(pointer);
                }
                finally
                {
                    GlobalUnlock(handle);
                }
            }
            finally
            {
                CloseClipboard();
            }
        }
    }

    /// <summary>
    /// Sets text into the Windows clipboard.
    /// </summary>
    public static bool SetText(string text)
    {
        if (text == null) return false;

        lock (_clipboardLock)
        {
            if (!OpenClipboard(IntPtr.Zero))
                return false;

            try
            {
                if (!EmptyClipboard())
                    return false;

                var bytes = Encoding.Unicode.GetBytes(text + "\0");
                var hGlobal = GlobalAlloc(GMEM_MOVEABLE, (nuint)bytes.Length);
                if (hGlobal == IntPtr.Zero)
                    return false;

                var target = GlobalLock(hGlobal);
                if (target == IntPtr.Zero)
                    return false;

                try
                {
                    Marshal.Copy(bytes, 0, target, bytes.Length);
                }
                finally
                {
                    GlobalUnlock(hGlobal);
                }

                if (SetClipboardData(CF_UNICODETEXT, hGlobal) == IntPtr.Zero)
                    return false;

                return true;
            }
            finally
            {
                CloseClipboard();
            }
        }
    }
}

