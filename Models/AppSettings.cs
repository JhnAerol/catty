using System.Text.Json.Serialization;

namespace Catty.Models;

public sealed class AppSettings
{
    public bool FocusEnforcementEnabled { get; set; } = true;
    public bool RequireActiveTimerForEnforcement { get; set; } = false;
    public bool EnforceDuringWorkHours { get; set; } = true;
    public string WorkHoursStart { get; set; } = "09:00";
    public string WorkHoursEnd { get; set; } = "18:00";

    public int FocusMinutes { get; set; } = 25;
    public int BreakMinutes { get; set; } = 5;
    public int WarningSeconds { get; set; } = 3;
    public bool AutoStartNextSession { get; set; } = false;

    // Smarter distraction control
    public bool StrictFocusMode { get; set; } = false;
    public int DailySitePassMinutes { get; set; } = 15;
    public bool AutoPauseOnFullscreen { get; set; } = true;

    // Health & idle
    public bool HealthRemindersEnabled { get; set; } = true;
    public int HealthReminderMinutes { get; set; } = 20;
    public bool AutoPauseOnIdle { get; set; } = true;
    public int IdlePauseMinutes { get; set; } = 5;

    // Quality of life
    public bool LaunchAtStartup { get; set; } = false;
    public bool GlobalHotkeysEnabled { get; set; } = true;
    public string MonitorMode { get; set; } = "Primary"; // "Primary", "All", or screen index "0","1",...
    public string AmbientSound { get; set; } = "Off";    // "Off", "Rain", "Purr", "Hum"

    public Dictionary<string, string> CustomSiteMessages { get; set; } = new(StringComparer.OrdinalIgnoreCase)
    {
        ["youtube"] = "Another rabbit hole?",
        ["reddit"] = "Back to earth, hooman.",
        ["tiktok"] = "No doomscrolling!",
        ["instagram"] = "Focus beats reels.",
        ["x"] = "Still arguing online?",
        ["twitter"] = "Still arguing online?",
        ["twitch"] = "Stream can wait.",
        ["netflix"] = "Binge after work!"
    };

    public double PetScale { get; set; } = 1.0;
    public bool WalkingEnabled { get; set; } = true;
    public bool SoundEnabled { get; set; } = true;
    public bool EnableWin32Fallback { get; set; } = true;
    public int WebSocketPort { get; set; } = 47321;

    public List<string> BlockedDomains { get; set; } =
    [
        "youtube.com",
        "youtu.be",
        "reddit.com",
        "tiktok.com",
        "instagram.com",
        "facebook.com",
        "x.com",
        "twitter.com",
        "twitch.tv",
        "netflix.com"
    ];

    public List<string> AllowedKeywords { get; set; } =
    [
        "tutorial",
        "lecture",
        "course",
        "documentation",
        "docs"
    ];

    public List<string> BlockedTitleKeywords { get; set; } =
    [
        "youtube",
        "reddit",
        "tiktok",
        "instagram",
        "facebook",
        "twitch",
        "netflix"
    ];

    [JsonIgnore]
    public TimeSpan ParsedWorkStart =>
        TimeSpan.TryParse(WorkHoursStart, out var ts) ? ts : new TimeSpan(9, 0, 0);

    [JsonIgnore]
    public TimeSpan ParsedWorkEnd =>
        TimeSpan.TryParse(WorkHoursEnd, out var ts) ? ts : new TimeSpan(18, 0, 0);

    public bool IsWithinWorkHours(DateTime now)
    {
        if (!EnforceDuringWorkHours)
            return false;

        var start = ParsedWorkStart;
        var end = ParsedWorkEnd;
        var time = now.TimeOfDay;

        if (start <= end)
            return time >= start && time <= end;

        // Overnight schedule (e.g. 22:00 - 06:00)
        return time >= start || time <= end;
    }

    public string? MatchBlockedDomain(string? url, string? title)
    {
        if (string.IsNullOrWhiteSpace(url))
            return null;

        var titleLower = (title ?? string.Empty).ToLowerInvariant();
        foreach (var allow in AllowedKeywords)
        {
            if (!string.IsNullOrWhiteSpace(allow) &&
                titleLower.Contains(allow.Trim().ToLowerInvariant()))
            {
                return null;
            }
        }

        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri))
            return null;

        var host = uri.Host.ToLowerInvariant();
        if (host.StartsWith("www."))
            host = host[4..];

        foreach (var raw in BlockedDomains)
        {
            var domain = raw.Trim().ToLowerInvariant();
            if (domain.StartsWith("www."))
                domain = domain[4..];
            if (string.IsNullOrEmpty(domain))
                continue;

            if (host == domain || host.EndsWith("." + domain))
                return FormatDisplayName(domain);
        }

        return null;
    }

    public string? MatchBlockedWindowTitle(string? title)
    {
        if (string.IsNullOrWhiteSpace(title))
            return null;

        var lower = title.ToLowerInvariant();
        foreach (var allow in AllowedKeywords)
        {
            if (!string.IsNullOrWhiteSpace(allow) &&
                lower.Contains(allow.Trim().ToLowerInvariant()))
            {
                return null;
            }
        }

        foreach (var raw in BlockedTitleKeywords)
        {
            var kw = raw.Trim().ToLowerInvariant();
            if (string.IsNullOrEmpty(kw))
                continue;

            if (lower.Contains(kw))
                return FormatDisplayName(kw);
        }

        return null;
    }

    private static string FormatDisplayName(string domainOrKeyword)
    {
        var key = domainOrKeyword.Split('.')[0].ToLowerInvariant();
        return key switch
        {
            "youtube" or "youtu" => "YouTube",
            "reddit" => "Reddit",
            "tiktok" => "TikTok",
            "instagram" => "Instagram",
            "facebook" => "Facebook",
            "x" or "twitter" => "X / Twitter",
            "twitch" => "Twitch",
            "netflix" => "Netflix",
            _ => key.Length > 0 ? char.ToUpper(key[0]) + key[1..] : domainOrKeyword
        };
    }

    public string GetCustomSiteMessage(string siteName)
    {
        var key = siteName.Split(' ', '.', '/')[0].ToLowerInvariant();
        if (CustomSiteMessages.TryGetValue(key, out var msg) && !string.IsNullOrWhiteSpace(msg))
            return msg;
        return "again?";
    }

    public AppSettings Clone()
    {
        return new AppSettings
        {
            FocusEnforcementEnabled = FocusEnforcementEnabled,
            RequireActiveTimerForEnforcement = RequireActiveTimerForEnforcement,
            EnforceDuringWorkHours = EnforceDuringWorkHours,
            WorkHoursStart = WorkHoursStart,
            WorkHoursEnd = WorkHoursEnd,
            FocusMinutes = FocusMinutes,
            BreakMinutes = BreakMinutes,
            WarningSeconds = WarningSeconds,
            AutoStartNextSession = AutoStartNextSession,
            StrictFocusMode = StrictFocusMode,
            DailySitePassMinutes = DailySitePassMinutes,
            AutoPauseOnFullscreen = AutoPauseOnFullscreen,
            HealthRemindersEnabled = HealthRemindersEnabled,
            HealthReminderMinutes = HealthReminderMinutes,
            AutoPauseOnIdle = AutoPauseOnIdle,
            IdlePauseMinutes = IdlePauseMinutes,
            LaunchAtStartup = LaunchAtStartup,
            GlobalHotkeysEnabled = GlobalHotkeysEnabled,
            MonitorMode = MonitorMode,
            AmbientSound = AmbientSound,
            CustomSiteMessages = new Dictionary<string, string>(CustomSiteMessages, StringComparer.OrdinalIgnoreCase),
            PetScale = PetScale,
            WalkingEnabled = WalkingEnabled,
            SoundEnabled = SoundEnabled,
            EnableWin32Fallback = EnableWin32Fallback,
            WebSocketPort = WebSocketPort,
            BlockedDomains = [.. BlockedDomains],
            AllowedKeywords = [.. AllowedKeywords],
            BlockedTitleKeywords = [.. BlockedTitleKeywords]
        };
    }
}
