using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

namespace Catty.Services;

public enum CattyHotkeyAction
{
    ToggleTimer = 9001,
    ToggleCompactPill = 9002,
    Snooze5 = 9003,
    ToggleVisibility = 9004,
    QuickCapture = 9005
}

/// <summary>
/// Registers global Windows keyboard shortcuts (Ctrl+Alt+P/M/S/H/C) for Catty.
/// </summary>
public sealed class GlobalHotkeyService : IDisposable
{
    private const int WM_HOTKEY = 0x0312;
    private const uint MOD_ALT = 0x0001;
    private const uint MOD_CONTROL = 0x0002;
    private const uint MOD_NOREPEAT = 0x4000;

    private const uint VK_P = 0x50;
    private const uint VK_M = 0x4D;
    private const uint VK_S = 0x53;
    private const uint VK_H = 0x48;
    private const uint VK_C = 0x43;

    [DllImport("user32.dll")]
    private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

    [DllImport("user32.dll")]
    private static extern bool UnregisterHotKey(IntPtr hWnd, int id);

    private HwndSource? _source;
    private IntPtr _hwnd;
    private bool _registered;

    public event Action<CattyHotkeyAction>? HotkeyPressed;

    public void Attach(Window window)
    {
        var helper = new WindowInteropHelper(window);
        _hwnd = helper.EnsureHandle();
        _source = HwndSource.FromHwnd(_hwnd);
        _source?.AddHook(WndProc);
    }

    public void SetEnabled(bool enabled)
    {
        if (_hwnd == IntPtr.Zero) return;

        if (enabled && !_registered)
        {
            uint mods = MOD_CONTROL | MOD_ALT | MOD_NOREPEAT;
            RegisterHotKey(_hwnd, (int)CattyHotkeyAction.ToggleTimer, mods, VK_P);
            RegisterHotKey(_hwnd, (int)CattyHotkeyAction.ToggleCompactPill, mods, VK_M);
            RegisterHotKey(_hwnd, (int)CattyHotkeyAction.Snooze5, mods, VK_S);
            RegisterHotKey(_hwnd, (int)CattyHotkeyAction.ToggleVisibility, mods, VK_H);
            RegisterHotKey(_hwnd, (int)CattyHotkeyAction.QuickCapture, mods, VK_C);
            _registered = true;
        }
        else if (!enabled && _registered)
        {
            UnregisterAll();
        }
    }

    private void UnregisterAll()
    {
        if (_hwnd == IntPtr.Zero) return;
        foreach (CattyHotkeyAction action in Enum.GetValues<CattyHotkeyAction>())
            UnregisterHotKey(_hwnd, (int)action);
        _registered = false;
    }

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == WM_HOTKEY)
        {
            var id = wParam.ToInt32();
            if (Enum.IsDefined(typeof(CattyHotkeyAction), id))
            {
                HotkeyPressed?.Invoke((CattyHotkeyAction)id);
                handled = true;
            }
        }
        return IntPtr.Zero;
    }

    public void Dispose()
    {
        UnregisterAll();
        _source?.RemoveHook(WndProc);
    }
}
