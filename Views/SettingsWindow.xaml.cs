using System.Diagnostics;
using System.IO;
using System.Windows;
using Catty.Models;
using Catty.Services;
using Brush = System.Windows.Media.Brush;
using Brushes = System.Windows.Media.Brushes;
using Color = System.Windows.Media.Color;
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
