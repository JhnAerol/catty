using System.Runtime.InteropServices;
using Forms = System.Windows.Forms;

namespace Catty.Services;

/// <summary>
/// Detects user idle time (GetLastInputInfo) and whether a fullscreen app/game/meeting is active.
/// </summary>
public static class SystemStateMonitor
{
    [StructLayout(LayoutKind.Sequential)]
    private struct LASTINPUTINFO
    {
        public uint cbSize;
        public uint dwTime;
    }

    [DllImport("user32.dll")]
    private static extern bool GetLastInputInfo(ref LASTINPUTINFO plii);

    [DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll")]
    private static extern bool GetWindowRect(IntPtr hWnd, out RECT lpRect);

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);

    [StructLayout(LayoutKind.Sequential)]
    private struct RECT
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    public static TimeSpan GetIdleDuration()
    {
        var lii = new LASTINPUTINFO { cbSize = (uint)Marshal.SizeOf<LASTINPUTINFO>() };
        if (!GetLastInputInfo(ref lii))
            return TimeSpan.Zero;

        uint elapsedMs = unchecked((uint)Environment.TickCount - lii.dwTime);
        return TimeSpan.FromMilliseconds(elapsedMs);
    }

    public static bool IsFullscreenAppActive()
    {
        try
        {
            var hwnd = GetForegroundWindow();
            if (hwnd == IntPtr.Zero) return false;

            GetWindowThreadProcessId(hwnd, out uint pid);
            if (pid == (uint)Environment.ProcessId) return false;

            using var proc = System.Diagnostics.Process.GetProcessById((int)pid);
            var name = proc.ProcessName.ToLowerInvariant();
            if (name is "explorer" or "progman" or "shellexperiencehost" or "searchhost")
                return false;

            if (!GetWindowRect(hwnd, out var rect))
                return false;

            var bounds = new System.Drawing.Rectangle(
                rect.Left, rect.Top,
                rect.Right - rect.Left, rect.Bottom - rect.Top);

            foreach (var screen in Forms.Screen.AllScreens)
            {
                if (bounds.Width >= screen.Bounds.Width - 2 &&
                    bounds.Height >= screen.Bounds.Height - 2 &&
                    Math.Abs(bounds.Left - screen.Bounds.Left) <= 2 &&
                    Math.Abs(bounds.Top - screen.Bounds.Top) <= 2)
                {
                    return true;
                }
            }
        }
        catch { }

        return false;
    }
}
