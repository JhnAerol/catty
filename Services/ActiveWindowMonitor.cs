using System.Runtime.InteropServices;
using System.Text;

namespace Catty.Services;

/// <summary>
/// Lightweight Win32 helper for detecting the active browser window title
/// and sending Ctrl+W as a fallback when the Brave extension is not connected.
/// </summary>
public static class ActiveWindowMonitor
{
    [DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetWindowText(IntPtr hWnd, StringBuilder text, int count);

    [DllImport("user32.dll")]
    private static extern bool GetWindowRect(IntPtr hWnd, out RECT lpRect);

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);

    [DllImport("user32.dll")]
    private static extern void keybd_event(byte bVk, byte bScan, uint dwFlags, UIntPtr dwExtraInfo);

    [StructLayout(LayoutKind.Sequential)]
    public struct RECT
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    private const byte VK_CONTROL = 0x11;
    private const byte VK_W = 0x57;
    private const uint KEYEVENTF_KEYUP = 0x0002;

    public sealed record ActiveWindowInfo(
        IntPtr Handle,
        string ProcessName,
        string Title,
        RECT Rect,
        bool IsBrowser);

    private static readonly HashSet<string> BrowserProcessNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "brave",
        "chrome",
        "msedge",
        "firefox",
        "opera",
        "vivaldi"
    };

    public static ActiveWindowInfo? GetActiveWindow()
    {
        var hwnd = GetForegroundWindow();
        if (hwnd == IntPtr.Zero)
            return null;

        var sb = new StringBuilder(512);
        GetWindowText(hwnd, sb, sb.Capacity);
        var title = sb.ToString();

        GetWindowRect(hwnd, out var rect);
        GetWindowThreadProcessId(hwnd, out var pid);

        var procName = string.Empty;
        try
        {
            using var proc = System.Diagnostics.Process.GetProcessById((int)pid);
            procName = proc.ProcessName;
        }
        catch
        {
            // Process may have exited.
        }

        var isBrowser = BrowserProcessNames.Contains(procName);
        return new ActiveWindowInfo(hwnd, procName, title, rect, isBrowser);
    }

    public static void SendCloseTabToForeground()
    {
        keybd_event(VK_CONTROL, 0, 0, UIntPtr.Zero);
        keybd_event(VK_W, 0, 0, UIntPtr.Zero);
        keybd_event(VK_W, 0, KEYEVENTF_KEYUP, UIntPtr.Zero);
        keybd_event(VK_CONTROL, 0, KEYEVENTF_KEYUP, UIntPtr.Zero);
    }
}
