using System.Diagnostics;
using System.IO;
using System.Windows;
using Catty.Models;
using Catty.Services;
using Brush = System.Windows.Media.Brush;
using Brushes = System.Windows.Media.Brushes;
using Color = System.Windows.Media.Color;
using Forms = System.Windows.Forms;
using MessageBox = System.Windows.MessageBox;

namespace Catty.Views;

public partial class SettingsWindow : Window
{
    private readonly SettingsService _settingsService;

    public SettingsWindow(SettingsService settingsService, bool bridgeConnected)
    {
        InitializeComponent();
        _settingsService = settingsService;

        BridgeStatusText.Text = bridgeConnected
            ? "Brave Extension: Connected"
            : "Brave Extension: Not connected (using fallback)";
        BridgeStatusText.Foreground = bridgeConnected
            ? new System.Windows.Media.SolidColorBrush(Color.FromRgb(42, 138, 78))
            : new System.Windows.Media.SolidColorBrush(Color.FromRgb(186, 108, 22));

        LoadIntoControls(_settingsService.Current);
    }

    private void LoadIntoControls(AppSettings s)
    {
        EnforcementCheck.IsChecked = s.FocusEnforcementEnabled;
        RequireTimerCheck.IsChecked = s.RequireActiveTimerForEnforcement;
        WorkHoursCheck.IsChecked = s.EnforceDuringWorkHours;
        FallbackCheck.IsChecked = s.EnableWin32Fallback;

        WorkStartBox.Text = s.WorkHoursStart;
        WorkEndBox.Text = s.WorkHoursEnd;

        FocusMinBox.Text = s.FocusMinutes.ToString();
        BreakMinBox.Text = s.BreakMinutes.ToString();
        WarningSecBox.Text = s.WarningSeconds.ToString();

        ScaleSlider.Value = Math.Clamp(s.PetScale, 0.6, 1.6);
        ScaleLabel.Text = $"{(int)Math.Round(ScaleSlider.Value * 100)}%";

        WalkingCheck.IsChecked = s.WalkingEnabled;
        SoundCheck.IsChecked = s.SoundEnabled;
        AutoStartCheck.IsChecked = s.AutoStartNextSession;
        StrictModeCheck.IsChecked = s.StrictFocusMode;
        FullscreenPauseCheck.IsChecked = s.AutoPauseOnFullscreen;
        HealthCheck.IsChecked = s.HealthRemindersEnabled;
        IdlePauseCheck.IsChecked = s.AutoPauseOnIdle;
        HotkeysCheck.IsChecked = s.GlobalHotkeysEnabled;
        StartupCheck.IsChecked = StartupService.IsEnabled();

        SitePassBox.Text = s.DailySitePassMinutes.ToString();
        HealthMinBox.Text = s.HealthReminderMinutes.ToString();
        IdleMinBox.Text = s.IdlePauseMinutes.ToString();

        MonitorCombo.Items.Clear();
        MonitorCombo.Items.Add(new System.Windows.Controls.ComboBoxItem { Content = "Primary", Tag = "Primary" });
        MonitorCombo.Items.Add(new System.Windows.Controls.ComboBoxItem { Content = "All Screens", Tag = "All" });
        var screens = Forms.Screen.AllScreens;
        for (int i = 0; i < screens.Length; i++)
        {
            MonitorCombo.Items.Add(new System.Windows.Controls.ComboBoxItem
            {
                Content = $"Display {i + 1} ({screens[i].Bounds.Width}x{screens[i].Bounds.Height})",
                Tag = i.ToString()
            });
        }
        MonitorCombo.SelectedIndex = 0;
        foreach (System.Windows.Controls.ComboBoxItem item in MonitorCombo.Items)
        {
            if (string.Equals(item.Tag?.ToString(), s.MonitorMode, StringComparison.OrdinalIgnoreCase))
            {
                MonitorCombo.SelectedItem = item;
                break;
            }
        }

        foreach (System.Windows.Controls.ComboBoxItem item in AmbientCombo.Items)
        {
            if (string.Equals(item.Content?.ToString(), s.AmbientSound, StringComparison.OrdinalIgnoreCase))
            {
                AmbientCombo.SelectedItem = item;
                break;
            }
        }
        if (AmbientCombo.SelectedItem == null && AmbientCombo.Items.Count > 0)
            AmbientCombo.SelectedIndex = 0;

        BlockedDomainsBox.Text = string.Join(Environment.NewLine, s.BlockedDomains);
        AllowedKeywordsBox.Text = string.Join(Environment.NewLine, s.AllowedKeywords);
    }

    private void ScaleSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (ScaleLabel != null)
            ScaleLabel.Text = $"{(int)Math.Round(ScaleSlider.Value * 100)}%";
    }

    private void OpenExtensionFolder_Click(object sender, RoutedEventArgs e)
    {
        var path = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Extension");
        if (!Directory.Exists(path))
            path = Path.Combine(Directory.GetCurrentDirectory(), "Extension");

        if (Directory.Exists(path))
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = path,
                UseShellExecute = true
            });
        }
        else
        {
            MessageBox.Show("Extension folder not found.", "Catty", MessageBoxButton.OK, MessageBoxImage.Information);
        }
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        var updated = _settingsService.Current.Clone();
        updated.FocusEnforcementEnabled = EnforcementCheck.IsChecked == true;
        updated.RequireActiveTimerForEnforcement = RequireTimerCheck.IsChecked == true;
        updated.EnforceDuringWorkHours = WorkHoursCheck.IsChecked == true;
        updated.EnableWin32Fallback = FallbackCheck.IsChecked == true;

        updated.WorkHoursStart = WorkStartBox.Text.Trim();
        updated.WorkHoursEnd = WorkEndBox.Text.Trim();

        if (int.TryParse(FocusMinBox.Text, out var fMin)) updated.FocusMinutes = Math.Clamp(fMin, 1, 180);
        if (int.TryParse(BreakMinBox.Text, out var bMin)) updated.BreakMinutes = Math.Clamp(bMin, 1, 60);
        if (int.TryParse(WarningSecBox.Text, out var wSec)) updated.WarningSeconds = Math.Clamp(wSec, 1, 30);

        updated.PetScale = Math.Round(ScaleSlider.Value, 2);
        updated.WalkingEnabled = WalkingCheck.IsChecked == true;
        updated.SoundEnabled = SoundCheck.IsChecked == true;
        updated.AutoStartNextSession = AutoStartCheck.IsChecked == true;
        updated.StrictFocusMode = StrictModeCheck.IsChecked == true;
        updated.AutoPauseOnFullscreen = FullscreenPauseCheck.IsChecked == true;
        updated.HealthRemindersEnabled = HealthCheck.IsChecked == true;
        updated.AutoPauseOnIdle = IdlePauseCheck.IsChecked == true;
        updated.GlobalHotkeysEnabled = HotkeysCheck.IsChecked == true;
        updated.LaunchAtStartup = StartupCheck.IsChecked == true;
        StartupService.SetEnabled(updated.LaunchAtStartup);

        if (int.TryParse(SitePassBox.Text, out var spMin)) updated.DailySitePassMinutes = Math.Clamp(spMin, 0, 180);
        if (int.TryParse(HealthMinBox.Text, out var hMin)) updated.HealthReminderMinutes = Math.Clamp(hMin, 5, 120);
        if (int.TryParse(IdleMinBox.Text, out var iMin)) updated.IdlePauseMinutes = Math.Clamp(iMin, 1, 60);

        if (MonitorCombo.SelectedItem is System.Windows.Controls.ComboBoxItem mItem && mItem.Tag is string tag)
            updated.MonitorMode = tag;
        if (AmbientCombo.SelectedItem is System.Windows.Controls.ComboBoxItem aItem && aItem.Content is string sound)
            updated.AmbientSound = sound;

        updated.BlockedDomains = BlockedDomainsBox.Text
            .Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        updated.AllowedKeywords = AllowedKeywordsBox.Text
            .Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        // Keep Win32 title keywords in sync with the first segment of blocked domains
        updated.BlockedTitleKeywords = updated.BlockedDomains
            .Select(d => d.Replace("www.", "", StringComparison.OrdinalIgnoreCase).Split('.')[0])
            .Where(k => k.Length >= 2)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        _settingsService.Save(updated);
        Close();
    }

    private void Cancel_Click(object sender, RoutedEventArgs e) => Close();
}
