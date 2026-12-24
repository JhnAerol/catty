using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Catty.Services;
using Color = System.Windows.Media.Color;

namespace Catty.Views;

public partial class StatsWindow : Window
{
    public StatsWindow(ProductivityService productivity)
    {
        InitializeComponent();

        var today = productivity.EnsureToday();
        var data = productivity.Data;

        MoodBadgeText.Text = $"Mood: {productivity.GetCatMood()}";
        StreakSubtitle.Text = $"Streak: {data.CurrentStreakDays}d · Best: {data.BestStreakDays}d · {data.Treats} treats";

        TodayFocusMinText.Text = $"{today.FocusedSeconds / 60}m";
        TodayPomosText.Text = today.CompletedPomodoros.ToString();
        TodayResistedText.Text = today.DistractionsResisted.ToString();
        TodaySwattedText.Text = today.TabsSwatted.ToString();
        TasksCompletedText.Text = $"Tasks completed today: {today.TasksCompleted}";

        BuildChart(productivity.GetRecentDays(7));
    }

    private void BuildChart(List<Models.DailyStats> days)
    {
        ChartGrid.ColumnDefinitions.Clear();
        ChartGrid.Children.Clear();

        int maxMin = Math.Max(15, days.Max(d => d.FocusedSeconds / 60));
        double maxBarHeight = 132;

        for (int i = 0; i < days.Count; i++)
        {
            ChartGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            var d = days[i];
            int mins = d.FocusedSeconds / 60;
            bool isToday = d.Date == DateTime.Today.ToString("yyyy-MM-dd");
            double barHeight = mins <= 0 ? 4 : Math.Max(8, maxBarHeight * mins / maxMin);

            var stack = new StackPanel
            {
                VerticalAlignment = VerticalAlignment.Bottom,
                HorizontalAlignment = System.Windows.HorizontalAlignment.Center
            };

            stack.Children.Add(new TextBlock
            {
                Text = mins > 0 ? $"{mins}m" : "",
                FontSize = 10.5,
                Foreground = new SolidColorBrush(Color.FromRgb(105, 95, 85)),
                HorizontalAlignment = System.Windows.HorizontalAlignment.Center,
                Margin = new Thickness(0, 0, 0, 4)
            });

            stack.Children.Add(new Border
            {
                Width = 34,
                Height = barHeight,
                CornerRadius = new CornerRadius(6, 6, 2, 2),
                Background = isToday
                    ? new SolidColorBrush(Color.FromRgb(226, 118, 22))
                    : new SolidColorBrush(Color.FromRgb(234, 189, 141))
            });

            var label = DateTime.TryParse(d.Date, out var dt) ? dt.ToString("ddd") : d.Date;
            stack.Children.Add(new TextBlock
            {
                Text = isToday ? "Today" : label,
                FontSize = 11,
                FontWeight = isToday ? FontWeights.Bold : FontWeights.Normal,
                Foreground = new SolidColorBrush(isToday ? Color.FromRgb(36, 31, 26) : Color.FromRgb(120, 110, 100)),
                HorizontalAlignment = System.Windows.HorizontalAlignment.Center,
                Margin = new Thickness(0, 6, 0, 0)
            });

            Grid.SetColumn(stack, i);
            ChartGrid.Children.Add(stack);
        }
    }

    private void Close_Click(object sender, RoutedEventArgs e) => Close();
}
