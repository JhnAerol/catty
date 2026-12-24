namespace Catty.Models;

public sealed class TodoItem
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N")[..8];
    public string Text { get; set; } = string.Empty;
    public bool IsCompleted { get; set; }
    public bool IsCurrentFocus { get; set; }
    public bool RewardClaimed { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.Now;
    public DateTime? CompletedAt { get; set; }
}

public sealed class DailyStats
{
    public string Date { get; set; } = DateTime.Today.ToString("yyyy-MM-dd");
    public int FocusedSeconds { get; set; }
    public int CompletedPomodoros { get; set; }
    public int TabsSwatted { get; set; }
    public int DistractionsResisted { get; set; }
    public int TasksCompleted { get; set; }
    public Dictionary<string, int> SitePassUsedSeconds { get; set; } = new(StringComparer.OrdinalIgnoreCase);
}

public sealed class CattyDataStore
{
    public int Treats { get; set; }
    public int CurrentStreakDays { get; set; }
    public int BestStreakDays { get; set; }
    public string? LastActiveFocusDate { get; set; }
    public List<TodoItem> Todos { get; set; } = [];
    public List<DailyStats> History { get; set; } = [];
}
