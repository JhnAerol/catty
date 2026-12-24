using System.Drawing;
using System.IO;
using System.Threading;
using System.Windows;
using Catty.Services;
using Catty.Views;
using Forms = System.Windows.Forms;

namespace Catty;

public partial class App : System.Windows.Application
{
    private Mutex? _singleInstanceMutex;
    private SettingsService? _settings;
    private SoundService? _sound;
    private BrowserBridgeServer? _bridge;
    private OverlayWindow? _overlay;
    private Forms.NotifyIcon? _trayIcon;
    private Forms.ToolStripMenuItem? _focusMenuItem;
    private Forms.ToolStripMenuItem? _timerCardMenuItem;
    private Forms.ToolStripMenuItem? _timerOnlyMenuItem;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        _singleInstanceMutex = new Mutex(true, "CattyDesktopPet_SingleInstance", out bool createdNew);
        if (!createdNew)
        {
            Shutdown();
            return;
        }

        _settings = new SettingsService();
        _sound = new SoundService(_settings);
        _bridge = new BrowserBridgeServer(_settings.Current.WebSocketPort);

        _overlay = new OverlayWindow(_settings, _sound, _bridge);
        _overlay.Show();

        _bridge.Start();
        SetupTrayIcon();
    }

    private void SetupTrayIcon()
    {
        var menu = new Forms.ContextMenuStrip();

        _focusMenuItem = new Forms.ToolStripMenuItem("Enforce Focus Mode")
        {
            CheckOnClick = true,
            Checked = _settings?.Current.FocusEnforcementEnabled ?? true
        };
        _focusMenuItem.Click += (_, _) =>
        {
            if (_settings == null) return;
            var updated = _settings.Current.Clone();
            updated.FocusEnforcementEnabled = _focusMenuItem.Checked;
            _settings.Save(updated);
        };

        var startFocusItem = new Forms.ToolStripMenuItem("Start / Pause Focus Timer");
        startFocusItem.Click += (_, _) => _overlay?.ToggleTimer();

        var resetTimerItem = new Forms.ToolStripMenuItem("Reset Timer");
        resetTimerItem.Click += (_, _) => _overlay?.ResetTimer();

        _timerCardMenuItem = new Forms.ToolStripMenuItem("Show Pomodoro Card")
        {
            CheckOnClick = true,
            Checked = true
        };
        _timerCardMenuItem.Click += (_, _) => _overlay?.SetTimerCardVisible(_timerCardMenuItem.Checked);

        _timerOnlyMenuItem = new Forms.ToolStripMenuItem("Compact Timer Pill")
        {
            CheckOnClick = true,
            Checked = false
        };
        _timerOnlyMenuItem.Click += (_, _) => _overlay?.SetTimerOnlyMode(_timerOnlyMenuItem.Checked);
        if (_overlay != null)
        {
            _overlay.TimerOnlyModeChanged += enabled =>
            {
                Dispatcher.Invoke(() =>
                {
                    if (_timerOnlyMenuItem != null)
                        _timerOnlyMenuItem.Checked = enabled;
                    if (enabled && _timerCardMenuItem != null)
                        _timerCardMenuItem.Checked = true;
                });
            };
        }

        var snoozeItem = new Forms.ToolStripMenuItem("Snooze 5 Minutes");
        snoozeItem.Click += (_, _) => _overlay?.SnoozeMinutes(5);

        var demoSwatItem = new Forms.ToolStripMenuItem("Test Tab-Swat Animation");
        demoSwatItem.Click += (_, _) => _overlay?.TriggerDemoSwat();

        var settingsItem = new Forms.ToolStripMenuItem("Settings...");
        settingsItem.Click += (_, _) => OpenSettings();

        var quitItem = new Forms.ToolStripMenuItem("Quit Catty");
        quitItem.Click += (_, _) => Shutdown();

        menu.Items.Add(_focusMenuItem);
        menu.Items.Add(new Forms.ToolStripSeparator());
        menu.Items.Add(startFocusItem);
        menu.Items.Add(resetTimerItem);
        menu.Items.Add(_timerCardMenuItem);
        menu.Items.Add(_timerOnlyMenuItem);
        menu.Items.Add(snoozeItem);
        menu.Items.Add(new Forms.ToolStripSeparator());
        menu.Items.Add(demoSwatItem);
        menu.Items.Add(settingsItem);
        menu.Items.Add(new Forms.ToolStripSeparator());
        menu.Items.Add(quitItem);

        _trayIcon = new Forms.NotifyIcon
        {
            Text = "Catty - Desktop Productivity Cat",
            Icon = CreateTrayIcon(),
            ContextMenuStrip = menu,
            Visible = true
        };
        _trayIcon.DoubleClick += (_, _) => OpenSettings();

        if (_settings != null)
        {
            _settings.SettingsChanged += s =>
            {
                Dispatcher.Invoke(() =>
                {
                    if (_focusMenuItem != null)
                        _focusMenuItem.Checked = s.FocusEnforcementEnabled;
                });
            };
        }
    }

    private void OpenSettings()
    {
        if (_settings == null || _bridge == null) return;
        var win = new SettingsWindow(_settings, _bridge.IsConnected);
        win.Show();
        win.Activate();
    }

    private static Icon CreateTrayIcon()
    {
        try
        {
            // Draw a cute orange tabby cat silhouette icon for the system tray.
            using var bmp = new Bitmap(32, 32);
            using var g = Graphics.FromImage(bmp);
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            g.Clear(Color.Transparent);

            using var furBrush = new SolidBrush(Color.FromArgb(238, 148, 62));
            using var innerEarBrush = new SolidBrush(Color.FromArgb(252, 198, 165));
            using var darkBrush = new SolidBrush(Color.FromArgb(45, 32, 22));

            // Ears
            g.FillPolygon(furBrush, [new(5, 14), new(8, 3), new(14, 11)]);
            g.FillPolygon(furBrush, [new(27, 14), new(24, 3), new(18, 11)]);
            g.FillPolygon(innerEarBrush, [new(7, 12), new(9, 6), new(12, 11)]);
            g.FillPolygon(innerEarBrush, [new(25, 12), new(23, 6), new(20, 11)]);

            // Head
            g.FillEllipse(furBrush, 4, 9, 24, 20);
            // Eyes
            g.FillEllipse(darkBrush, 10, 16, 4, 4);
            g.FillEllipse(darkBrush, 18, 16, 4, 4);
            // Nose
            g.FillEllipse(new SolidBrush(Color.FromArgb(228, 125, 125)), 14.5f, 21f, 3f, 2.5f);

            var hIcon = bmp.GetHicon();
            return (Icon)Icon.FromHandle(hIcon).Clone();
        }
        catch
        {
            return SystemIcons.Application;
        }
    }

    protected override void OnExit(ExitEventArgs e)
    {
        if (_trayIcon != null)
        {
            _trayIcon.Visible = false;
            _trayIcon.Dispose();
        }
        _bridge?.Dispose();
        _singleInstanceMutex?.Dispose();
        base.OnExit(e);
    }
}
