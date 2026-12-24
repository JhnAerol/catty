using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Catty.Models;
using Catty.Services;
using Brush = System.Windows.Media.Brush;
using Brushes = System.Windows.Media.Brushes;
using Color = System.Windows.Media.Color;
using Forms = System.Windows.Forms;
using Point = System.Windows.Point;
using Timer = System.Windows.Threading.DispatcherTimer;

namespace Catty.Views;

public partial class OverlayWindow : Window
{
    private enum CatState
    {
        Sitting,
        Walking,
        Warning,
        JumpingSwat,
        Sleeping
    }

    private readonly SettingsService _settings;
    private readonly SoundService _sound;
    private readonly BrowserBridgeServer _bridge;
    private readonly ProductivityService _productivity;
    private readonly AmbientAudioService _ambientAudio;

    // Sprites
    private BitmapImage? _sprSit;
    private BitmapImage? _sprWalk1;
    private BitmapImage? _sprWalk2;
    private BitmapImage? _sprHold;
    private BitmapImage? _sprJumpSwat;
    private BitmapImage? _sprSleep;

    // Animation loop
    private readonly Timer _animTimer;
    private readonly Timer _pomodoroTimer;
    private readonly Timer _fallbackMonitorTimer;
    private readonly Random _rng = new();

    private CatState _state = CatState.Sitting;
    private double _catX;
    private double _catY;
    private int _walkDir = 1; // 1 = right, -1 = left
    private double _stateTimerSec = 3.0;
    private double _walkFrameAccum;
    private bool _walkFrameToggle;
    private double _bobPhase;

    // Drag state for cat and timer card
    private bool _draggingCat;
    private Point _catDragOffset;
    private bool _draggingTimer;
    private Point _timerDragOffset;

    // Speech bubble state
    private double _bubbleRemainingSec;

    // Pomodoro state
    private bool _isBreak;
    private bool _timerRunning;
    private int _remainingSeconds;
    private int _totalSeconds;
    private bool _timerOnlyMode;

    // Distraction / warning / jump-swat state
    private DateTime _snoozeUntil = DateTime.MinValue;
    private DateTime _lastSwatTime = DateTime.MinValue;
    private int? _pendingTabId;
    private bool _pendingIsFallback;
    private string _pendingSiteName = string.Empty;
    private double _pendingTargetXFraction = 0.5;
    private double _warningRemainingSec;
    private int _lastDisplayedWarningSec = -1;
    private string _sitePassKey = string.Empty;
    private DateTime _sitePassUntil = DateTime.MinValue;
    private bool _pausedByIdle;
    private int _healthTickSeconds;
    private int _healthMessageIndex;
    private int _saveFocusSecondsAccum;
    private bool _isFullscreenPaused;

    private static readonly string[] HealthTips =
    [
        "Hydration check! Sip some water.",
        "20-20-20 rule: look 20ft away!",
        "Stretch your shoulders & neck.",
        "Posture check, hooman!"
    ];

    // Jump arc animation
    private double _jumpProgress;
    private double _jumpStartX;
    private double _jumpStartY;
    private double _jumpTargetX;
    private double _jumpTargetY;
    private bool _swatTriggeredAtApex;
    private bool _isDemoSwat;

    // Track last Brave extension tab report so we don't double-trigger
    private string? _lastReportedSite;
    private int? _lastReportedTabId;

    private static readonly Brush AccentOrange = new SolidColorBrush(Color.FromRgb(226, 118, 22));
    private static readonly Brush DarkText = new SolidColorBrush(Color.FromRgb(30, 30, 30));

    public OverlayWindow(
        SettingsService settings,
        SoundService sound,
        BrowserBridgeServer bridge,
        ProductivityService productivity,
        AmbientAudioService ambientAudio)
    {
        InitializeComponent();
        _settings = settings;
        _sound = sound;
        _bridge = bridge;
        _productivity = productivity;
        _ambientAudio = ambientAudio;

        LoadSprites();
        FitToWorkArea();

        _totalSeconds = Math.Max(1, _settings.Current.FocusMinutes) * 60;
        _remainingSeconds = _totalSeconds;
        UpdateTimerUI();
        UpdateCurrentTaskUI();

        // Position cat near bottom-right above taskbar
        _catX = Math.Max(40, Width - 340);
        _catY = GroundY;
        ApplyScale();
        UpdateCatVisuals();
        PositionCat();

        // Position Pomodoro card near bottom-right, slightly left of corner
        Canvas.SetLeft(TimerGroup, Math.Max(20, Width - 256));
        Canvas.SetTop(TimerGroup, Math.Max(20, Height - 220));

        // Events
        _bridge.TabUpdated += OnBridgeTabUpdated;
        _settings.SettingsChanged += OnSettingsChanged;
        _productivity.DataChanged += OnProductivityDataChanged;
        Microsoft.Win32.SystemEvents.DisplaySettingsChanged += OnDisplaySettingsChanged;

        // Greet user briefly
        ShowBubble("Sit. Stay.", "Focus.", 3.5, highlightSecond: false);

        // ~30fps smooth animation tick
        _animTimer = new Timer { Interval = TimeSpan.FromMilliseconds(33) };
        _animTimer.Tick += AnimTimer_Tick;
        _animTimer.Start();

        // 1s Pomodoro tick
        _pomodoroTimer = new Timer { Interval = TimeSpan.FromSeconds(1) };
        _pomodoroTimer.Tick += PomodoroTimer_Tick;
        _pomodoroTimer.Start();

        // 1s Win32 fallback watcher (active only when Brave extension is not connected)
        _fallbackMonitorTimer = new Timer { Interval = TimeSpan.FromMilliseconds(900) };
        _fallbackMonitorTimer.Tick += FallbackMonitorTimer_Tick;
        _fallbackMonitorTimer.Start();
    }

    private double CatWidth => 165 * _settings.Current.PetScale;
    private double CatHeight => 165 * _settings.Current.PetScale;
    private double GroundY => Math.Max(0, Height - CatHeight + 6);

    private void FitToWorkArea()
    {
        var mode = _settings.Current.MonitorMode ?? "Primary";
        if (string.Equals(mode, "All", StringComparison.OrdinalIgnoreCase))
        {
            Left = SystemParameters.VirtualScreenLeft;
            Top = SystemParameters.VirtualScreenTop;
            Width = SystemParameters.VirtualScreenWidth;
            Height = SystemParameters.VirtualScreenHeight - 40;
            return;
        }

        if (int.TryParse(mode, out var idx))
        {
            var screens = Forms.Screen.AllScreens;
            if (idx >= 0 && idx < screens.Length)
            {
                var waScreen = screens[idx].WorkingArea;
                var dpi = VisualTreeHelper.GetDpi(this);
                Left = waScreen.Left / dpi.DpiScaleX;
                Top = waScreen.Top / dpi.DpiScaleY;
                Width = waScreen.Width / dpi.DpiScaleX;
                Height = waScreen.Height / dpi.DpiScaleY;
                return;
            }
        }

        var wa = SystemParameters.WorkArea;
        Left = wa.Left;
        Top = wa.Top;
        Width = wa.Width;
        Height = wa.Height;
    }

    private void OnProductivityDataChanged()
    {
        Dispatcher.Invoke(UpdateCurrentTaskUI);
    }

    private void UpdateCurrentTaskUI()
    {
        if (_timerOnlyMode)
        {
            CurrentTaskText.Visibility = Visibility.Collapsed;
            return;
        }

        var task = _productivity.GetCurrentFocusTask();
        if (task == null)
        {
            CurrentTaskText.Visibility = Visibility.Collapsed;
            CurrentTaskText.Text = string.Empty;
        }
        else
        {
            CurrentTaskText.Text = "★ " + task.Text;
            CurrentTaskText.Visibility = Visibility.Visible;
        }
    }

    private void OnDisplaySettingsChanged(object? sender, EventArgs e)
    {
        Dispatcher.Invoke(() =>
        {
            FitToWorkArea();
            _catX = Math.Clamp(_catX, 10, Math.Max(10, Width - CatWidth - 10));
            _catY = GroundY;
            PositionCat();
        });
    }

    private void OnSettingsChanged(AppSettings s)
    {
        Dispatcher.Invoke(() =>
        {
            FitToWorkArea();
            ApplyScale();
            if (!_timerRunning && !_isBreak)
            {
                _totalSeconds = Math.Max(1, s.FocusMinutes) * 60;
                _remainingSeconds = _totalSeconds;
                UpdateTimerUI();
            }

            if (_timerRunning && !_isBreak)
                _ambientAudio.SetMode(s.AmbientSound);
            else if (s.AmbientSound == "Off")
                _ambientAudio.SetMode("Off");
        });
    }

    private void ApplyScale()
    {
        var w = CatWidth;
        var h = CatHeight;
        CatImage.Width = w;
        CatImage.Height = h;
        _catY = _state == CatState.JumpingSwat ? _catY : GroundY;
        PositionCat();
    }

    private void LoadSprites()
    {
        var dir = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Assets", "sprites");
        _sprSit = LoadBitmap(Path.Combine(dir, "cat_sit.png"));
        _sprWalk1 = LoadBitmap(Path.Combine(dir, "cat_walk_1.png")) ?? _sprSit;
        _sprWalk2 = LoadBitmap(Path.Combine(dir, "cat_walk_2.png")) ?? _sprWalk1;
        _sprHold = LoadBitmap(Path.Combine(dir, "cat_hold.png")) ?? _sprSit;
        _sprJumpSwat = LoadBitmap(Path.Combine(dir, "cat_jump_swat.png")) ?? _sprSit;
        _sprSleep = LoadBitmap(Path.Combine(dir, "cat_sleep.png")) ?? _sprSit;

        HoldCatImage.Source = _sprHold;
    }

    private static BitmapImage? LoadBitmap(string path)
    {
        if (!File.Exists(path)) return null;
        try
        {
            var bmp = new BitmapImage();
            bmp.BeginInit();
            bmp.UriSource = new Uri(path, UriKind.Absolute);
            bmp.CacheOption = BitmapCacheOption.OnLoad;
            bmp.EndInit();
            bmp.Freeze();
            return bmp;
        }
        catch
        {
            return null;
        }
    }

    #region Enforcement Logic

    private bool IsEnforcementActive(string? siteName = null)
    {
        var s = _settings.Current;
        if (!s.FocusEnforcementEnabled) return false;
        if (_isBreak) return false;
        if (_isFullscreenPaused && s.AutoPauseOnFullscreen) return false;
        if (DateTime.Now < _snoozeUntil) return false;

        if (!string.IsNullOrEmpty(siteName) &&
            DateTime.Now < _sitePassUntil &&
            string.Equals(_sitePassKey, siteName, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        if (s.RequireActiveTimerForEnforcement)
            return _timerRunning;

        return _timerRunning || s.IsWithinWorkHours(DateTime.Now);
    }

    private void OnBridgeTabUpdated(BrowserTabEvent evt)
    {
        Dispatcher.Invoke(() =>
        {
            var matched = _settings.Current.MatchBlockedDomain(evt.Url, evt.Title);
            _lastReportedSite = matched;
            _lastReportedTabId = evt.TabId;

            if (matched == null)
            {
                // User switched away or navigated to a safe page during the warning!
                if (_state == CatState.Warning && !_pendingIsFallback)
                {
                    CancelWarningWithPraise();
                }
                return;
            }

            if (!IsEnforcementActive(matched)) return;
            if ((DateTime.Now - _lastSwatTime).TotalSeconds < 2.5) return;

            BeginDistractionWarning(matched, evt.TabId, evt.TabXFraction, isFallback: false);
        });
    }

    private void FallbackMonitorTimer_Tick(object? sender, EventArgs e)
    {
        // Use Win32 title watcher only if the Brave extension isn't connected.
        if (_bridge.IsConnected || !_settings.Current.EnableWin32Fallback)
            return;

        if (!IsEnforcementActive())
        {
            if (_state == CatState.Warning && _pendingIsFallback)
                CancelWarningWithPraise();
            return;
        }

        var win = ActiveWindowMonitor.GetActiveWindow();
        if (win == null || !win.IsBrowser)
        {
            if (_state == CatState.Warning && _pendingIsFallback)
                CancelWarningWithPraise();
            return;
        }

        var matched = _settings.Current.MatchBlockedWindowTitle(win.Title);
        if (matched == null)
        {
            if (_state == CatState.Warning && _pendingIsFallback)
                CancelWarningWithPraise();
            return;
        }
        if (!IsEnforcementActive(matched))
            return;

        if ((DateTime.Now - _lastSwatTime).TotalSeconds < 2.5) return;
        BeginDistractionWarning(matched, tabId: null, targetXFraction: 0.48, isFallback: true);
    }

    private void BeginDistractionWarning(string siteName, int? tabId, double targetXFraction, bool isFallback)
    {
        if (_state == CatState.JumpingSwat) return;

        // Already warning about this exact tab/site
        if (_state == CatState.Warning &&
            _pendingSiteName == siteName &&
            _pendingTabId == tabId)
        {
            return;
        }

        _pendingSiteName = siteName;
        _pendingTabId = tabId;
        _pendingTargetXFraction = Math.Clamp(targetXFraction, 0.12, 0.88);
        _pendingIsFallback = isFallback;
        _warningRemainingSec = Math.Max(1.5, _settings.Current.WarningSeconds);
        _lastDisplayedWarningSec = -1;

        _state = CatState.Warning;
        _catY = GroundY;
        CatFlipTransform.ScaleX = 1;
        CatTiltTransform.Angle = 0;
        UpdateCatVisuals();
        _sound.PlayWarning();
        UpdateWarningBubble();
    }

    private void CancelWarningWithPraise()
    {
        _pendingSiteName = string.Empty;
        _pendingTabId = null;
        _state = CatState.Sitting;
        _stateTimerSec = 3.0;
        UpdateCatVisuals();
        _productivity.RecordDistractionResisted();
        ShowBubble("Good hooman.", "+1 treat!", 2.5, highlightSecond: true);
    }

    private void UpdateWarningBubble()
    {
        int sec = Math.Max(1, (int)Math.Ceiling(_warningRemainingSec));
        if (sec == _lastDisplayedWarningSec) return;
        _lastDisplayedWarningSec = sec;

        var custom = _settings.Current.GetCustomSiteMessage(_pendingSiteName);
        BubbleText.Inlines.Clear();
        BubbleText.Inlines.Add(new Run(_pendingSiteName) { Foreground = AccentOrange });
        BubbleText.Inlines.Add(new Run($" — {custom} ({sec}s)") { Foreground = DarkText });

        SpeechBubble.Visibility = Visibility.Visible;
        _bubbleRemainingSec = Math.Max(_warningRemainingSec + 0.5, 1.5);
        PositionSpeechBubble();
    }

    private void LaunchJumpSwat(bool isDemo = false)
    {
        _isDemoSwat = isDemo;
        _state = CatState.JumpingSwat;
        _jumpProgress = 0;
        _swatTriggeredAtApex = false;

        _jumpStartX = _catX;
        _jumpStartY = _catY;
        _jumpTargetX = Math.Clamp(Width * _pendingTargetXFraction - CatWidth * 0.5, 20, Math.Max(20, Width - CatWidth - 20));
        _jumpTargetY = 8; // Top area near browser tabs!

        // Face direction of the jump
        CatFlipTransform.ScaleX = _jumpTargetX >= _jumpStartX ? 1 : -1;
        UpdateCatVisuals();
    }

    private async Task ExecuteTabCloseAsync()
    {
        _lastSwatTime = DateTime.Now;
        _sound.PlaySwat();

        if (_isDemoSwat)
        {
            ShowBubble("Swat!", "Demo mode.", 2.4, highlightSecond: false);
            return;
        }

        bool closed = false;
        if (_pendingTabId.HasValue && _bridge.IsConnected)
        {
            closed = await _bridge.SendCloseTabAsync(_pendingTabId.Value, _pendingSiteName);
        }
        else if (_pendingIsFallback)
        {
            var win = ActiveWindowMonitor.GetActiveWindow();
            if (win is { IsBrowser: true })
            {
                ActiveWindowMonitor.SendCloseTabToForeground();
                closed = true;
            }
        }

        if (closed)
        {
            _productivity.RecordTabSwatted();
            ShowBubble("No " + _pendingSiteName, " during focus!", 2.8, highlightSecond: false, highlightFirst: true);
        }
        else
            ShowBubble("Focus!", "Close that tab.", 2.6, highlightSecond: false);

        _pendingTabId = null;
        _pendingSiteName = string.Empty;
    }

    #endregion

    #region Animation Loop

    private void AnimTimer_Tick(object? sender, EventArgs e)
    {
        const double dt = 0.033;
        _bobPhase += dt * 4.5;

        // Speech bubble timeout
        if (_bubbleRemainingSec > 0)
        {
            _bubbleRemainingSec -= dt;
            if (_bubbleRemainingSec <= 0 && _state != CatState.Warning)
                SpeechBubble.Visibility = Visibility.Collapsed;
        }

        if (_isFullscreenPaused && _settings.Current.AutoPauseOnFullscreen)
            return;

        if (_draggingCat)
        {
            PositionSpeechBubble();
            return;
        }

        switch (_state)
        {
            case CatState.Sitting:
                _catY = GroundY;
                CatTiltTransform.Angle = Math.Sin(_bobPhase * 0.4) * 1.1;
                _stateTimerSec -= dt;
                if (_stateTimerSec <= 0)
                {
                    if (_isBreak)
                    {
                        _state = CatState.Sleeping;
                        _stateTimerSec = 10.0;
                        UpdateCatVisuals();
                    }
                    else if (_settings.Current.WalkingEnabled)
                    {
                        _state = CatState.Walking;
                        _walkDir = _rng.Next(0, 2) == 0 ? 1 : -1;
                        _stateTimerSec = _rng.Next(3, 7);
                        UpdateCatVisuals();
                    }
                    else
                    {
                        _stateTimerSec = 4.0;
                    }
                }
                break;

            case CatState.Walking:
                var speed = 78.0; // px/s
                _catX += _walkDir * speed * dt;
                _catY = GroundY - Math.Abs(Math.Sin(_bobPhase * 2.2)) * 4.5;

                // Bounce softly off screen edges
                var minX = 16.0;
                var maxX = Math.Max(minX, Width - CatWidth - 16.0);
                if (_catX <= minX) { _catX = minX; _walkDir = 1; }
                if (_catX >= maxX) { _catX = maxX; _walkDir = -1; }

                CatFlipTransform.ScaleX = _walkDir;
                CatTiltTransform.Angle = Math.Sin(_bobPhase * 2.0) * 1.5;

                _walkFrameAccum += dt;
                if (_walkFrameAccum >= 0.22)
                {
                    _walkFrameAccum = 0;
                    _walkFrameToggle = !_walkFrameToggle;
                    CatImage.Source = _walkFrameToggle ? _sprWalk2 : _sprWalk1;
                }

                _stateTimerSec -= dt;
                if (_stateTimerSec <= 0)
                {
                    _state = CatState.Sitting;
                    _stateTimerSec = _rng.Next(4, 9);
                    CatFlipTransform.ScaleX = 1;
                    CatTiltTransform.Angle = 0;
                    UpdateCatVisuals();
                }
                break;

            case CatState.Warning:
                _warningRemainingSec -= dt;
                // Little impatient wiggle
                CatTiltTransform.Angle = Math.Sin(_bobPhase * 6.0) * 2.5;
                UpdateWarningBubble();

                if (_warningRemainingSec <= 0)
                {
                    CatTiltTransform.Angle = 0;
                    LaunchJumpSwat(isDemo: false);
                }
                break;

            case CatState.JumpingSwat:
                _jumpProgress += dt * 1.25; // ~0.8s leap up and back down
                if (_jumpProgress < 0.5)
                {
                    // Going up smoothly toward tab bar
                    var t = _jumpProgress / 0.5;
                    var ease = 1 - Math.Pow(1 - t, 3);
                    _catX = _jumpStartX + (_jumpTargetX - _jumpStartX) * ease;
                    _catY = _jumpStartY + (_jumpTargetY - _jumpStartY) * ease;
                    CatTiltTransform.Angle = (_jumpTargetX >= _jumpStartX ? -8 : 8) * ease;
                }
                else if (_jumpProgress < 1.0)
                {
                    if (!_swatTriggeredAtApex)
                    {
                        _swatTriggeredAtApex = true;
                        _ = ExecuteTabCloseAsync();
                    }

                    // Smooth drop back to taskbar
                    var t = (_jumpProgress - 0.5) / 0.5;
                    var ease = t * t;
                    _catX = _jumpTargetX;
                    _catY = _jumpTargetY + (GroundY - _jumpTargetY) * ease;
                    CatTiltTransform.Angle = (_jumpTargetX >= _jumpStartX ? -8 : 8) * (1 - ease);
                }
                else
                {
                    _catY = GroundY;
                    CatTiltTransform.Angle = 0;
                    CatFlipTransform.ScaleX = 1;
                    _state = CatState.Sitting;
                    _stateTimerSec = 4.0;
                    _isDemoSwat = false;
                    UpdateCatVisuals();
                }
                break;

            case CatState.Sleeping:
                _catY = GroundY + 6;
                CatTiltTransform.Angle = 0;
                if (!_isBreak)
                {
                    _state = CatState.Sitting;
                    _stateTimerSec = 3.0;
                    UpdateCatVisuals();
                }
                break;
        }

        PositionCat();
        PositionSpeechBubble();
    }

    private void UpdateCatVisuals()
    {
        CatImage.Source = _state switch
        {
            CatState.Walking => _walkFrameToggle ? _sprWalk2 : _sprWalk1,
            CatState.JumpingSwat => _sprJumpSwat,
            CatState.Sleeping => _sprSleep,
            _ => _sprSit
        };
    }

    private void PositionCat()
    {
        Canvas.SetLeft(CatContainer, _catX);
        Canvas.SetTop(CatContainer, _catY);
    }

    private void PositionSpeechBubble()
    {
        if (SpeechBubble.Visibility != Visibility.Visible) return;

        SpeechBubble.UpdateLayout();
        var bw = SpeechBubble.ActualWidth;
        var bh = SpeechBubble.ActualHeight;
        if (bw <= 0) bw = 180;
        if (bh <= 0) bh = 52;

        var bx = _catX + (CatWidth - bw) / 2.0;
        var by = _catY - bh - 4;

        bx = Math.Clamp(bx, 8, Math.Max(8, Width - bw - 8));
        by = Math.Max(8, by);

        Canvas.SetLeft(SpeechBubble, bx);
        Canvas.SetTop(SpeechBubble, by);
    }

    public void ShowBubble(string firstPart, string secondPart, double seconds = 3.0, bool highlightSecond = true, bool highlightFirst = false)
    {
        BubbleText.Inlines.Clear();
        BubbleText.Inlines.Add(new Run(firstPart)
        {
            Foreground = highlightFirst ? AccentOrange : DarkText
        });
        if (!string.IsNullOrEmpty(secondPart))
        {
            BubbleText.Inlines.Add(new Run(" " + secondPart)
            {
                Foreground = highlightSecond ? AccentOrange : DarkText
            });
        }

        SpeechBubble.Visibility = Visibility.Visible;
        _bubbleRemainingSec = seconds;
        PositionSpeechBubble();
    }

    #endregion

    #region Pomodoro Timer

    private void PomodoroTimer_Tick(object? sender, EventArgs e)
    {
        // Fullscreen / gaming / meeting auto-pause
        if (_settings.Current.AutoPauseOnFullscreen)
        {
            _isFullscreenPaused = SystemStateMonitor.IsFullscreenAppActive();
        }
        else
        {
            _isFullscreenPaused = false;
        }

        // Idle detection (auto-pause active focus timer after N idle minutes)
        if (_settings.Current.AutoPauseOnIdle && _timerRunning && !_isBreak)
        {
            var idle = SystemStateMonitor.GetIdleDuration();
            if (idle.TotalMinutes >= Math.Max(1, _settings.Current.IdlePauseMinutes))
            {
                _timerRunning = false;
                _pausedByIdle = true;
                _ambientAudio.SetMode("Off");
                UpdateTimerUI();
                ShowBubble("Idle detected.", "Timer paused.", 3.5, highlightSecond: false);
                return;
            }
        }
        else if (_pausedByIdle && SystemStateMonitor.GetIdleDuration().TotalSeconds < 5)
        {
            _pausedByIdle = false;
            _timerRunning = true;
            if (!_isBreak)
                _ambientAudio.SetMode(_settings.Current.AmbientSound);
            UpdateTimerUI();
            ShowBubble("Welcome back!", "Resuming focus.", 2.5, highlightSecond: true);
        }

        // Active site pass countdown
        if (DateTime.Now >= _sitePassUntil && !string.IsNullOrEmpty(_sitePassKey))
        {
            _sitePassKey = string.Empty;
        }

        if (!_timerRunning) return;

        // Track focus seconds & periodic persistence
        if (!_isBreak)
        {
            _productivity.RecordFocusSeconds(1);
            _saveFocusSecondsAccum++;
            if (_saveFocusSecondsAccum >= 30)
            {
                _saveFocusSecondsAccum = 0;
                _productivity.Save(notify: false);
            }

            // Health micro-break reminders
            if (_settings.Current.HealthRemindersEnabled && _settings.Current.HealthReminderMinutes > 0)
            {
                _healthTickSeconds++;
                if (_healthTickSeconds >= _settings.Current.HealthReminderMinutes * 60)
                {
                    _healthTickSeconds = 0;
                    var tip = HealthTips[_healthMessageIndex % HealthTips.Length];
                    _healthMessageIndex++;
                    ShowBubble("Break tip:", tip, 4.5, highlightSecond: true);
                }
            }
        }

        if (_remainingSeconds > 0)
        {
            _remainingSeconds--;
            UpdateTimerUI();
            return;
        }

        _sound.PlayTimerDone();
        if (!_isBreak)
            _productivity.RecordPomodoroCompleted();
        SwitchPhase();
    }

    private void SwitchPhase()
    {
        _isBreak = !_isBreak;
        _totalSeconds = Math.Max(1, _isBreak ? _settings.Current.BreakMinutes : _settings.Current.FocusMinutes) * 60;
        _remainingSeconds = _totalSeconds;
        _healthTickSeconds = 0;

        if (!_settings.Current.AutoStartNextSession)
            _timerRunning = false;

        UpdateTimerUI();

        if (_isBreak)
        {
            _ambientAudio.SetMode("Off");
            _state = CatState.Sleeping;
            UpdateCatVisuals();
            ShowBubble("Break time!", "+5 treats!", 4.0, highlightSecond: true, highlightFirst: true);
        }
        else
        {
            if (_timerRunning)
                _ambientAudio.SetMode(_settings.Current.AmbientSound);
            _state = CatState.Sitting;
            _stateTimerSec = 3.0;
            UpdateCatVisuals();
            ShowBubble("Focus time!", "No distractions.", 4.0, highlightSecond: false, highlightFirst: true);
        }
    }

    private void UpdateTimerUI()
    {
        var ts = TimeSpan.FromSeconds(Math.Max(0, _remainingSeconds));
        TimerText.Text = $"{(int)ts.TotalMinutes:00}:{ts.Seconds:00}";
        TimerPhaseText.Text = _isBreak ? "Break" : "Focus";
        PlayPauseBtn.Content = _timerRunning ? "⏸" : "▶";

        var progress = _totalSeconds > 0 ? 1.0 - (double)_remainingSeconds / _totalSeconds : 0.0;
        var trackWidth = 176.0;
        ProgressFill.Width = Math.Max(10, trackWidth * Math.Clamp(progress, 0.0, 1.0));
        ProgressFill.Background = _isBreak
            ? new SolidColorBrush(Color.FromRgb(76, 166, 118))
            : AccentOrange;
    }

    public bool IsStrictLocked => _settings.Current.StrictFocusMode && _timerRunning && !_isBreak;

    public void ToggleTimer()
    {
        if (_timerRunning && IsStrictLocked)
        {
            ShowBubble("Strict mode!", "Finish this session.", 2.6, highlightSecond: false, highlightFirst: true);
            return;
        }

        _pausedByIdle = false;
        _timerRunning = !_timerRunning;
        if (_timerRunning && !_isBreak)
            _ambientAudio.SetMode(_settings.Current.AmbientSound);
        else
            _ambientAudio.SetMode("Off");

        UpdateTimerUI();
        ShowBubble(_timerRunning ? "Let's focus!" : "Paused.", "", 2.0, highlightSecond: false);
    }

    public void ResetTimer()
    {
        _timerRunning = false;
        _isBreak = false;
        _totalSeconds = Math.Max(1, _settings.Current.FocusMinutes) * 60;
        _remainingSeconds = _totalSeconds;
        UpdateTimerUI();
    }

    public void SetTimerCardVisible(bool visible)
    {
        TimerGroup.Visibility = visible ? Visibility.Visible : Visibility.Collapsed;
    }

    public bool IsTimerOnlyMode => _timerOnlyMode;
    public event Action<bool>? TimerOnlyModeChanged;

    public void SetTimerOnlyMode(bool compact)
    {
        if (_timerOnlyMode == compact) return;
        _timerOnlyMode = compact;

        var currentTop = Canvas.GetTop(TimerGroup);
        var currentLeft = Canvas.GetLeft(TimerGroup);
        if (double.IsNaN(currentTop)) currentTop = 0;
        if (double.IsNaN(currentLeft)) currentLeft = 0;

        if (_timerOnlyMode)
        {
            // Keep the roaming cat visible; shrink card to a small timer-only pill
            HoldCatImage.Visibility = Visibility.Collapsed;
            CurrentTaskText.Visibility = Visibility.Collapsed;
            ProgressTrack.Visibility = Visibility.Collapsed;
            TimerActionsRow.Visibility = Visibility.Collapsed;

            TimerCard.Width = 126;
            TimerCard.Padding = new Thickness(12, 6, 10, 6);
            TimerCard.CornerRadius = new CornerRadius(14);
            TimerCard.Margin = new Thickness(0, 0, 0, 0);

            TimerText.FontSize = 22;
            TimerText.HorizontalAlignment = System.Windows.HorizontalAlignment.Left;
            TimerText.Margin = new Thickness(2, 0, 22, 0);

            MinimizeBtn.Content = "⤢";
            MinimizeBtn.Margin = new Thickness(0, 0, 0, 0);
            MinimizeBtn.VerticalAlignment = VerticalAlignment.Center;
            MinimizeBtn.ToolTip = "Expand timer card";

            // Shift gently so the compact pill stays near the card's top-right edge
            Canvas.SetTop(TimerGroup, currentTop + 78);
            Canvas.SetLeft(TimerGroup, Math.Min(Math.Max(0, Width - 130), currentLeft + 90));
            TimerGroup.Visibility = Visibility.Visible;
        }
        else
        {
            HoldCatImage.Visibility = Visibility.Visible;
            ProgressTrack.Visibility = Visibility.Visible;
            TimerActionsRow.Visibility = Visibility.Visible;
            UpdateCurrentTaskUI();

            TimerCard.Width = 216;
            TimerCard.Padding = new Thickness(18, 14, 18, 14);
            TimerCard.CornerRadius = new CornerRadius(18);
            TimerCard.Margin = new Thickness(0, 78, 0, 0);

            TimerText.FontSize = 44;
            TimerText.HorizontalAlignment = System.Windows.HorizontalAlignment.Center;
            TimerText.Margin = new Thickness(0, 8, 0, 6);

            MinimizeBtn.Content = "—";
            MinimizeBtn.Margin = new Thickness(0, -6, -8, 0);
            MinimizeBtn.VerticalAlignment = VerticalAlignment.Top;
            MinimizeBtn.ToolTip = "Compact timer";

            Canvas.SetTop(TimerGroup, Math.Max(0, currentTop - 78));
            Canvas.SetLeft(TimerGroup, Math.Max(0, currentLeft - 90));
        }

        TimerOnlyModeChanged?.Invoke(_timerOnlyMode);
    }

    public void ToggleTimerOnlyMode() => SetTimerOnlyMode(!_timerOnlyMode);

    public void SnoozeMinutes(int minutes)
    {
        if (IsStrictLocked)
        {
            ShowBubble("Strict mode!", "No snoozing right now.", 2.8, highlightSecond: false, highlightFirst: true);
            return;
        }

        _snoozeUntil = DateTime.Now.AddMinutes(minutes);
        if (_state == CatState.Warning)
        {
            _state = CatState.Sitting;
            UpdateCatVisuals();
        }
        ShowBubble($"Snoozed {minutes}m.", "Nap time...", 3.0, highlightSecond: false);
    }

    public void GrantSitePassMinutes(int minutes)
    {
        if (IsStrictLocked)
        {
            ShowBubble("Strict mode!", "No site pass during lock.", 2.8, highlightSecond: false, highlightFirst: true);
            return;
        }

        var site = !string.IsNullOrEmpty(_pendingSiteName)
            ? _pendingSiteName
            : (!string.IsNullOrEmpty(_lastReportedSite) ? _lastReportedSite : "YouTube");

        var remaining = _productivity.GetSitePassRemainingSeconds(site, _settings.Current.DailySitePassMinutes);
        if (remaining <= 0)
        {
            ShowBubble("Pass used up!", $"{site} budget is 0m.", 3.0, highlightSecond: false, highlightFirst: true);
            return;
        }

        int grantSec = Math.Min(minutes * 60, remaining);
        _sitePassKey = site;
        _sitePassUntil = DateTime.Now.AddSeconds(grantSec);
        _productivity.RecordSitePassUsed(site, grantSec);

        if (_state == CatState.Warning)
        {
            _state = CatState.Sitting;
            UpdateCatVisuals();
        }

        int grantMin = Math.Max(1, grantSec / 60);
        ShowBubble($"{grantMin}m pass:", site, 3.0, highlightSecond: true);
    }

    public void ShowDailySummaryBubble()
    {
        var summary = _productivity.BuildDailySummaryLine();
        ShowBubble("Today:", summary, 4.5, highlightSecond: true);
    }

    public void ToggleVisibility()
    {
        if (IsVisible)
            Hide();
        else
            Show();
    }

    public void OpenTasksWindow()
    {
        var win = new QuickTasksWindow(_productivity, item =>
        {
            _sound.PlayTimerDone();
            ShowBubble("Purr! Done:", "+2 treats!", 3.0, highlightSecond: true);
        });
        win.Show();
        win.Activate();
    }

    public void OpenStatsWindow()
    {
        _productivity.Save(notify: false);
        var win = new StatsWindow(_productivity);
        win.Show();
        win.Activate();
    }

    public void TriggerDemoSwat()
    {
        _pendingSiteName = "YouTube";
        _pendingTargetXFraction = 0.55;
        _pendingTabId = null;
        LaunchJumpSwat(isDemo: true);
    }

    #endregion

    #region Mouse Dragging & Buttons

    private void CatContainer_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        _draggingCat = true;
        _catDragOffset = e.GetPosition(CatContainer);
        CatContainer.CaptureMouse();
        e.Handled = true;
    }

    private void CatContainer_MouseMove(object sender, System.Windows.Input.MouseEventArgs e)
    {
        if (!_draggingCat) return;
        var pos = e.GetPosition(RootCanvas);
        _catX = Math.Clamp(pos.X - _catDragOffset.X, 0, Math.Max(0, Width - CatWidth));
        _catY = Math.Clamp(pos.Y - _catDragOffset.Y, 0, GroundY);
        PositionCat();
        PositionSpeechBubble();
    }

    private void CatContainer_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (!_draggingCat) return;
        _draggingCat = false;
        CatContainer.ReleaseMouseCapture();
        _catY = GroundY;
        PositionCat();
    }

    private static bool IsInsideButton(DependencyObject? source)
    {
        while (source != null)
        {
            if (source is System.Windows.Controls.Button)
                return true;
            source = VisualTreeHelper.GetParent(source);
        }
        return false;
    }

    private void TimerGroup_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (IsInsideButton(e.OriginalSource as DependencyObject)) return;
        _draggingTimer = true;
        _timerDragOffset = e.GetPosition(TimerGroup);
        TimerGroup.CaptureMouse();
        e.Handled = true;
    }

    private void TimerGroup_MouseMove(object sender, System.Windows.Input.MouseEventArgs e)
    {
        if (!_draggingTimer) return;
        var pos = e.GetPosition(RootCanvas);
        var w = TimerGroup.ActualWidth > 0 ? TimerGroup.ActualWidth : (_timerOnlyMode ? 126 : 216);
        var h = TimerGroup.ActualHeight > 0 ? TimerGroup.ActualHeight : (_timerOnlyMode ? 48 : 200);
        Canvas.SetLeft(TimerGroup, Math.Clamp(pos.X - _timerDragOffset.X, 0, Math.Max(0, Width - w)));
        Canvas.SetTop(TimerGroup, Math.Clamp(pos.Y - _timerDragOffset.Y, 0, Math.Max(0, Height - h)));
    }

    private void TimerGroup_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (!_draggingTimer) return;
        _draggingTimer = false;
        TimerGroup.ReleaseMouseCapture();
    }

    private void PlayPauseBtn_Click(object sender, RoutedEventArgs e) => ToggleTimer();
    private void ResetBtn_Click(object sender, RoutedEventArgs e) => ResetTimer();
    private void SkipBtn_Click(object sender, RoutedEventArgs e) => SwitchPhase();
    private void MinimizeBtn_Click(object sender, RoutedEventArgs e) => ToggleTimerOnlyMode();

    private void CurrentTaskText_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        e.Handled = true;
        OpenTasksWindow();
    }

    private void MenuToggleTimer_Click(object sender, RoutedEventArgs e) => ToggleTimer();
    private void MenuResetTimer_Click(object sender, RoutedEventArgs e) => ResetTimer();
    private void MenuTasks_Click(object sender, RoutedEventArgs e) => OpenTasksWindow();
    private void MenuStats_Click(object sender, RoutedEventArgs e) => OpenStatsWindow();
    private void MenuSummary_Click(object sender, RoutedEventArgs e) => ShowDailySummaryBubble();
    private void MenuToggleCard_Click(object sender, RoutedEventArgs e) =>
        SetTimerCardVisible(TimerGroup.Visibility != Visibility.Visible);
    private void MenuCompactPill_Click(object sender, RoutedEventArgs e) => ToggleTimerOnlyMode();
    private void MenuSitePass_Click(object sender, RoutedEventArgs e) => GrantSitePassMinutes(5);
    private void MenuSnooze5_Click(object sender, RoutedEventArgs e) => SnoozeMinutes(5);
    private void MenuDemoSwat_Click(object sender, RoutedEventArgs e) => TriggerDemoSwat();
    private void MenuSettings_Click(object sender, RoutedEventArgs e)
    {
        var win = new SettingsWindow(_settings, _bridge.IsConnected);
        win.Show();
        win.Activate();
    }
    private void MenuQuit_Click(object sender, RoutedEventArgs e)
    {
        if (IsStrictLocked)
        {
            ShowBubble("Strict mode!", "Finish focus to quit.", 2.8, highlightSecond: false, highlightFirst: true);
            return;
        }
        System.Windows.Application.Current.Shutdown();
    }

    #endregion

    protected override void OnClosed(EventArgs e)
    {
        _animTimer.Stop();
        _pomodoroTimer.Stop();
        _fallbackMonitorTimer.Stop();
        _bridge.TabUpdated -= OnBridgeTabUpdated;
        _settings.SettingsChanged -= OnSettingsChanged;
        _productivity.DataChanged -= OnProductivityDataChanged;
        Microsoft.Win32.SystemEvents.DisplaySettingsChanged -= OnDisplaySettingsChanged;
        _productivity.Save(notify: false);
        base.OnClosed(e);
    }
}
