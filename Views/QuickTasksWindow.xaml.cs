using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Catty.Models;
using Catty.Services;
using Brushes = System.Windows.Media.Brushes;
using Color = System.Windows.Media.Color;
using Button = System.Windows.Controls.Button;
using CheckBox = System.Windows.Controls.CheckBox;

namespace Catty.Views;

public partial class QuickTasksWindow : Window
{
    private readonly ProductivityService _productivity;
    private readonly Action<TodoItem>? _onTaskCompleted;

    public QuickTasksWindow(ProductivityService productivity, Action<TodoItem>? onTaskCompleted = null)
    {
        InitializeComponent();
        _productivity = productivity;
        _onTaskCompleted = onTaskCompleted;
        RefreshList();
        Loaded += (_, _) => TaskInputBox.Focus();
    }

    private void RefreshList()
    {
        TasksPanel.Children.Clear();
        var items = _productivity.Data.Todos
            .OrderBy(t => t.IsCompleted)
            .ThenByDescending(t => t.IsCurrentFocus)
            .ThenByDescending(t => t.CreatedAt)
            .ToList();

        if (items.Count == 0)
        {
            TasksPanel.Children.Add(new TextBlock
            {
                Text = "No tasks yet. Type one above and press Enter!",
                Foreground = new SolidColorBrush(Color.FromRgb(140, 130, 120)),
                FontSize = 12,
                Margin = new Thickness(8, 18, 8, 8),
                HorizontalAlignment = System.Windows.HorizontalAlignment.Center
            });
        }

        foreach (var item in items)
        {
            var row = new Border
            {
                Margin = new Thickness(0, 0, 0, 6),
                Padding = new Thickness(8, 6, 8, 6),
                CornerRadius = new CornerRadius(8),
                Background = item.IsCurrentFocus && !item.IsCompleted
                    ? new SolidColorBrush(Color.FromRgb(255, 244, 232))
                    : new SolidColorBrush(Color.FromRgb(250, 248, 245)),
                BorderBrush = item.IsCurrentFocus && !item.IsCompleted
                    ? new SolidColorBrush(Color.FromRgb(235, 168, 92))
                    : new SolidColorBrush(Color.FromRgb(232, 226, 218)),
                BorderThickness = new Thickness(1)
            };

            var dock = new DockPanel();

            var deleteBtn = new Button
            {
                Content = "✕",
                Width = 22,
                Height = 22,
                Background = Brushes.Transparent,
                BorderThickness = new Thickness(0),
                Foreground = new SolidColorBrush(Color.FromRgb(160, 145, 135)),
                Cursor = System.Windows.Input.Cursors.Hand,
                ToolTip = "Delete task"
            };
            deleteBtn.Click += (_, _) =>
            {
                _productivity.DeleteTodo(item.Id);
                RefreshList();
            };
            DockPanel.SetDock(deleteBtn, Dock.Right);
            dock.Children.Add(deleteBtn);

            if (!item.IsCompleted)
            {
                var starBtn = new Button
                {
                    Content = item.IsCurrentFocus ? "★" : "☆",
                    Width = 24,
                    Height = 22,
                    Margin = new Thickness(0, 0, 2, 0),
                    Background = Brushes.Transparent,
                    BorderThickness = new Thickness(0),
                    Foreground = item.IsCurrentFocus
                        ? new SolidColorBrush(Color.FromRgb(226, 118, 22))
                        : new SolidColorBrush(Color.FromRgb(155, 145, 135)),
                    FontSize = 14,
                    Cursor = System.Windows.Input.Cursors.Hand,
                    ToolTip = "Set as current focus task"
                };
                starBtn.Click += (_, _) =>
                {
                    _productivity.SetCurrentFocusTask(item.Id);
                    RefreshList();
                };
                DockPanel.SetDock(starBtn, Dock.Right);
                dock.Children.Add(starBtn);
            }

            var check = new CheckBox
            {
                IsChecked = item.IsCompleted,
                VerticalAlignment = VerticalAlignment.Center,
                Content = new TextBlock
                {
                    Text = item.Text,
                    TextWrapping = TextWrapping.Wrap,
                    TextDecorations = item.IsCompleted ? TextDecorations.Strikethrough : null,
                    Foreground = item.IsCompleted
                        ? new SolidColorBrush(Color.FromRgb(150, 142, 134))
                        : new SolidColorBrush(Color.FromRgb(40, 34, 28)),
                    FontSize = 13
                }
            };
            check.Click += (_, _) =>
            {
                bool wasDone = item.IsCompleted;
                _productivity.ToggleTodo(item.Id);
                if (!wasDone)
                    _onTaskCompleted?.Invoke(item);
                RefreshList();
            };
            dock.Children.Add(check);

            row.Child = dock;
            TasksPanel.Children.Add(row);
        }

        var active = items.Count(t => !t.IsCompleted);
        var done = items.Count(t => t.IsCompleted);
        SummaryText.Text = $"{active} active · {done} completed · {_productivity.Data.Treats} treats";
    }

    private void AddCurrentInput()
    {
        var text = TaskInputBox.Text.Trim();
        if (string.IsNullOrEmpty(text)) return;
        _productivity.AddTodo(text);
        TaskInputBox.Clear();
        RefreshList();
    }

    private void AddBtn_Click(object sender, RoutedEventArgs e) => AddCurrentInput();

    private void TaskInputBox_KeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            AddCurrentInput();
            e.Handled = true;
        }
        else if (e.Key == Key.Escape)
        {
            Close();
        }
    }

    private void Close_Click(object sender, RoutedEventArgs e) => Close();
}
