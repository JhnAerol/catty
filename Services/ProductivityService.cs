using System.IO;
using System.Text.Json;
using Catty.Models;

namespace Catty.Services;

public sealed class ProductivityService
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true
    };

    private readonly string _dataPath;
    public CattyDataStore Data { get; private set; }

    public event Action? DataChanged;

    public ProductivityService()
    {
        var dir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "Catty");
        Directory.CreateDirectory(dir);
        _dataPath = Path.Combine(dir, "data.json");
        Data = Load();
        EnsureToday();
    }

    private CattyDataStore Load()
    {
        try
        {
            if (File.Exists(_dataPath))
            {
                var json = File.ReadAllText(_dataPath);
                var loaded = JsonSerializer.Deserialize<CattyDataStore>(json, JsonOptions);
                if (loaded != null) return loaded;
            }
        }
        catch { }

        return new CattyDataStore();
    }

    public void Save(bool notify = true)
    {
        try
        {
            var json = JsonSerializer.Serialize(Data, JsonOptions);
            File.WriteAllText(_dataPath, json);
        }
        catch { }

        if (notify)
            DataChanged?.Invoke();
    }

    public DailyStats EnsureToday()
    {
        var key = DateTime.Today.ToString("yyyy-MM-dd");
        var today = Data.History.FirstOrDefault(h => h.Date == key);
        if (today == null)
        {
            today = new DailyStats { Date = key };
            Data.History.Add(today);
            // Keep up to 60 days of history
            if (Data.History.Count > 60)
                Data.History = Data.History.OrderByDescending(h => h.Date).Take(60).OrderBy(h => h.Date).ToList();
        }
        return today;
    }

    public TodoItem? GetCurrentFocusTask() =>
        Data.Todos.FirstOrDefault(t => t.IsCurrentFocus && !t.IsCompleted)
        ?? Data.Todos.FirstOrDefault(t => !t.IsCompleted);

    public TodoItem AddTodo(string text, bool setAsCurrent = false)
    {
        var item = new TodoItem
        {
            Text = text.Trim(),
            IsCurrentFocus = setAsCurrent
        };

        if (setAsCurrent)
        {
            foreach (var t in Data.Todos) t.IsCurrentFocus = false;
        }
        else if (!Data.Todos.Any(t => t.IsCurrentFocus && !t.IsCompleted))
        {
            item.IsCurrentFocus = true;
        }

        Data.Todos.Add(item);
        Save();
        return item;
    }

    public void SetCurrentFocusTask(string id)
    {
        foreach (var t in Data.Todos)
            t.IsCurrentFocus = (t.Id == id);
        Save();
    }

    public bool ToggleTodo(string id)
    {
        var item = Data.Todos.FirstOrDefault(t => t.Id == id);
        if (item == null) return false;

        item.IsCompleted = !item.IsCompleted;
        item.CompletedAt = item.IsCompleted ? DateTime.Now : null;

        bool newlyRewarded = false;
        if (item.IsCompleted)
        {
            item.IsCurrentFocus = false;
            if (!item.RewardClaimed)
            {
                var today = EnsureToday();
                today.TasksCompleted++;
                Data.Treats += 2;
                item.RewardClaimed = true;
                newlyRewarded = true;
            }
        }
        Save();
        return newlyRewarded;
    }

    public void DeleteTodo(string id)
    {
        Data.Todos.RemoveAll(t => t.Id == id);
        Save();
    }

    public void RecordFocusSeconds(int seconds)
    {
        if (seconds <= 0) return;
        var today = EnsureToday();
        today.FocusedSeconds += seconds;
        UpdateStreak();
        // Save periodically by caller for low I/O
    }

    public void RecordPomodoroCompleted()
    {
        var today = EnsureToday();
        today.CompletedPomodoros++;
        Data.Treats += 5;
        UpdateStreak();
        Save();
    }

    public void RecordTabSwatted()
    {
        var today = EnsureToday();
        today.TabsSwatted++;
        Save();
    }

    public void RecordDistractionResisted()
    {
        var today = EnsureToday();
        today.DistractionsResisted++;
        Data.Treats += 1;
        Save();
    }

    public void RecordSitePassUsed(string siteKey, int seconds)
    {
        var today = EnsureToday();
        today.SitePassUsedSeconds.TryGetValue(siteKey, out var used);
        today.SitePassUsedSeconds[siteKey] = used + seconds;
        Save();
    }

    public int GetSitePassRemainingSeconds(string siteKey, int dailyLimitMinutes)
    {
        var today = EnsureToday();
        today.SitePassUsedSeconds.TryGetValue(siteKey, out var used);
        return Math.Max(0, dailyLimitMinutes * 60 - used);
    }

    public string GetCatMood()
    {
        var today = EnsureToday();
        if (today.CompletedPomodoros >= 4) return "Ecstatic";
        if (today.CompletedPomodoros >= 2 || today.TasksCompleted >= 2) return "Happy";
        if (today.FocusedSeconds >= 600) return "Focused";
        if (today.TabsSwatted >= 3) return "Grumpy Boss";
        return "Alert";
    }

    public string BuildDailySummaryLine()
    {
        var today = EnsureToday();
        var mins = today.FocusedSeconds / 60;
        return $"{mins}m focused · {today.CompletedPomodoros} poms · {today.DistractionsResisted} resisted";
    }

    private void UpdateStreak()
    {
        var todayKey = DateTime.Today.ToString("yyyy-MM-dd");
        var yesterdayKey = DateTime.Today.AddDays(-1).ToString("yyyy-MM-dd");

        if (Data.LastActiveFocusDate == todayKey)
            return;

        if (Data.LastActiveFocusDate == yesterdayKey)
            Data.CurrentStreakDays++;
        else
            Data.CurrentStreakDays = 1;

        if (Data.CurrentStreakDays > Data.BestStreakDays)
            Data.BestStreakDays = Data.CurrentStreakDays;

        Data.LastActiveFocusDate = todayKey;
    }

    public List<DailyStats> GetRecentDays(int count = 7)
    {
        var result = new List<DailyStats>();
        for (int i = count - 1; i >= 0; i--)
        {
            var key = DateTime.Today.AddDays(-i).ToString("yyyy-MM-dd");
            var existing = Data.History.FirstOrDefault(h => h.Date == key);
            result.Add(existing ?? new DailyStats { Date = key });
        }
        return result;
    }
}
