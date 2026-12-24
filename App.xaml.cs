using System.Drawing;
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
    private ProductivityService? _productivity;
    private AmbientAudioService? _ambientAudio;
    private GlobalHotkeyService? _hotkeys;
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
        _productivity = new ProductivityService();
        _ambientAudio = new AmbientAudioService();
        _hotkeys = new GlobalHotkeyService();

        _overlay = new OverlayWindow(_settings, _sound, _bridge, _productivity, _ambientAudio);
        _overlay.Show();

        _hotkeys.Attach(_overlay);
        _hotkeys.SetEnabled(_settings.Current.GlobalHotkeysEnabled);
        _hotkeys.HotkeyPressed += action =>
        {
            Dispatcher.Invoke(() =>
            {
                switch (action)
                {
                    case CattyHotkeyAction.ToggleTimer:
                        _overlay.ToggleTimer();
                        break;
                    case CattyHotkeyAction.ToggleCompactPill:
                        _overlay.ToggleTimerOnlyMode();
                        break;
                    case CattyHotkeyAction.Snooze5:
                        _overlay.SnoozeMinutes(5);
                        break;
                    case CattyHotkeyAction.ToggleVisibility:
                        _overlay.ToggleVisibility();
                        break;
                    case CattyHotkeyAction.QuickCapture:
                        _overlay.OpenTasksWindow();
                        break;
                }
            });
        };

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

        var startFocusItem = new Forms.ToolStripMenuItem("Start / Pause Focus Timer (Ctrl+Alt+P)");
        startFocusItem.Click += (_, _) => _overlay?.ToggleTimer();

        var resetTimerItem = new Forms.ToolStripMenuItem("Reset Timer");
        resetTimerItem.Click += (_, _) => _overlay?.ResetTimer();

        var tasksItem = new Forms.ToolStripMenuItem("Focus Tasks... (Ctrl+Alt+C)");
        tasksItem.Click += (_, _) => _overlay?.OpenTasksWindow();

        var statsItem = new Forms.ToolStripMenuItem("Focus Stats...");
        statsItem.Click += (_, _) => _overlay?.OpenStatsWindow();

        var summaryItem = new Forms.ToolStripMenuItem("Daily Summary Bubble");
        summaryItem.Click += (_, _) => _overlay?.ShowDailySummaryBubble();

        _timerCardMenuItem = new Forms.ToolStripMenuItem("Show Pomodoro Card")
        {
            CheckOnClick = true,
            Checked = true
        };
        _timerCardMenuItem.Click += (_, _) => _overlay?.SetTimerCardVisible(_timerCardMenuItem.Checked);

        _timerOnlyMenuItem = new Forms.ToolStripMenuItem("Compact Timer Pill (Ctrl+Alt+M)")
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

        var hideShowItem = new Forms.ToolStripMenuItem("Hide / Show Catty (Ctrl+Alt+H)");
        hideShowItem.Click += (_, _) => _overlay?.ToggleVisibility();

        var passItem = new Forms.ToolStripMenuItem("Grant 5-Min Site Pass");
        passItem.Click += (_, _) => _overlay?.GrantSitePassMinutes(5);

        var snoozeItem = new Forms.ToolStripMenuItem("Snooze 5 Minutes (Ctrl+Alt+S)");
        snoozeItem.Click += (_, _) => _overlay?.SnoozeMinutes(5);

        var ambientMenu = new Forms.ToolStripMenuItem("Ambient Focus Audio");
        foreach (var mode in new[] { "Off", "Rain", "Purr", "Hum" })
        {
            var m = mode;
            var item = new Forms.ToolStripMenuItem(m);
            item.Click += (_, _) =>
            {
                if (_settings == null) return;
                var updated = _settings.Current.Clone();
                updated.AmbientSound = m;
                _settings.Save(updated);
                _ambientAudio?.SetMode(m);
            };
            ambientMenu.DropDownItems.Add(item);
        }

        var demoSwatItem = new Forms.ToolStripMenuItem("Test Tab-Swat Animation");
        demoSwatItem.Click += (_, _) => _overlay?.TriggerDemoSwat();

        var settingsItem = new Forms.ToolStripMenuItem("Settings...");
        settingsItem.Click += (_, _) => OpenSettings();

        var quitItem = new Forms.ToolStripMenuItem("Quit Catty");
        quitItem.Click += (_, _) =>
        {
            if (_overlay is { IsStrictLocked: true })
            {
                _overlay.ShowBubble("Strict mode!", "Finish focus to quit.", 2.8, highlightSecond: false, highlightFirst: true);
                return;
            }
            Shutdown();
        };

        menu.Items.Add(_focusMenuItem);
        menu.Items.Add(new Forms.ToolStripSeparator());
        menu.Items.Add(startFocusItem);
        menu.Items.Add(resetTimerItem);
        menu.Items.Add(tasksItem);
        menu.Items.Add(statsItem);
        menu.Items.Add(summaryItem);
        menu.Items.Add(new Forms.ToolStripSeparator());
        menu.Items.Add(_timerCardMenuItem);
        menu.Items.Add(_timerOnlyMenuItem);
        menu.Items.Add(hideShowItem);
        menu.Items.Add(passItem);
        menu.Items.Add(snoozeItem);
        menu.Items.Add(ambientMenu);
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
        _trayIcon.DoubleClick += (_, _) => _overlay?.OpenStatsWindow();

        if (_settings != null)
        {
            _settings.SettingsChanged += s =>
            {
                Dispatcher.Invoke(() =>
                {
                    if (_focusMenuItem != null)
                        _focusMenuItem.Checked = s.FocusEnforcementEnabled;
                    _hotkeys?.SetEnabled(s.GlobalHotkeysEnabled);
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
            using var bmp = new Bitmap(32, 32);
            using var g = Graphics.FromImage(bmp);
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            g.Clear(Color.Transparent);

            using var furBrush = new SolidBrush(Color.FromArgb(238, 148, 62));
            using var innerEarBrush = new SolidBrush(Color.FromArgb(252, 198, 165));
            using var darkBrush = new SolidBrush(Color.FromArgb(45, 32, 22));

            g.FillPolygon(furBrush, [new(5, 14), new(8, 3), new(14, 11)]);
            g.FillPolygon(furBrush, [new(27, 14), new(24, 3), new(18, 11)]);
            g.FillPolygon(innerEarBrush, [new(7, 12), new(9, 6), new(12, 11)]);
            g.FillPolygon(innerEarBrush, [new(25, 12), new(23, 6), new(20, 11)]);

            g.FillEllipse(furBrush, 4, 9, 24, 20);
            g.FillEllipse(darkBrush, 10, 16, 4, 4);
            g.FillEllipse(darkBrush, 18, 16, 4, 4);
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
        _ambientAudio?.Dispose();
        _hotkeys?.Dispose();
        if (_trayIcon != null)
        {
            _trayIcon.Visible = false;
            _trayIcon.Dispose();
        }
        _bridge?.Dispose();
        _productivity?.Save(notify: false);
        _singleInstanceMutex?.Dispose();
        base.OnExit(e);
    }
}
