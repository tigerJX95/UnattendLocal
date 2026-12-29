using UnattendLocal.Localization;

namespace UnattendLocal.Core;

public partial class InstallPlan
{
    private string taskbarCalendar = TaskbarPreferences.Keep, notificationCenter = TaskbarPreferences.Keep;
    public string TaskbarCalendar { get => taskbarCalendar; set => Set(ref taskbarCalendar, value); }
    public string NotificationCenter { get => notificationCenter; set => Set(ref notificationCenter, value); }
}

// Match Taskbar.admx user policy values. The management CSP's single calendar enum
// must not be written directly into the ADMX boolean AllowConfigureTaskbarCalendar.
public static class TaskbarPreferences
{
    public const string Keep = "keep";
    private static readonly (string Id, string Key)[] Calendars =
    [
        (Keep, "power.timeout.keep"), ("gregorian", "v169.calendar.solar"),
        ("lunarSimplified", "v169.calendar.simplified"), ("lunarTraditional", "v169.calendar.traditional")
    ];
    private static readonly (string Id, string Key)[] Centers =
    [
        (Keep, "power.timeout.keep"), ("on", "v169.center.on"), ("off", "v169.center.off")
    ];
    public static IEnumerable<(string Id, string Label)> CalendarOptions =>
        Calendars.Select(c => (c.Id, UiText.Source(c.Key)));
    public static IEnumerable<(string Id, string Label)> CenterOptions =>
        Centers.Select(c => (c.Id, UiText.Source(c.Key)));

    // Run only while Setup has loaded the default profile. Never write HKLM,
    // create a missing hive, or require elevated access during a user's logon.
    private const string Header = """
        & {
            $ErrorActionPreference = 'Stop'
            try {
                $os = Get-ItemProperty -LiteralPath 'HKLM:\SOFTWARE\Microsoft\Windows NT\CurrentVersion'
                $root = 'Registry::HKEY_USERS\DefaultUser'
                $build = 0
                if ($os.InstallationType -ne 'Client' -or ![int]::TryParse([string]$os.CurrentBuildNumber, [ref]$build) -or $build -lt 10240 -or
                    $os.EditionID -notmatch '^(Professional(Education|Workstation)?|Education|Enterprise(S|G)?|IoTEnterpriseS?)N?$') {
                    Write-Warning 'UL-TaskbarPreferences: unsupported Windows edition or build'
                    return
                }
                if (!(Test-Path -LiteralPath $root)) { Write-Warning 'UL-TaskbarPreferences: DefaultUser unavailable'; return }
                function Set-TaskbarPolicy ([string]$Subkey, [string]$Name, [int]$Value) {
                    $path = "$root\Software\Policies\Microsoft\Windows\$Subkey"
                    if (!(Test-Path -LiteralPath $path)) { New-Item -Path $path -Force | Out-Null }
                    New-ItemProperty -LiteralPath $path -Name $Name -PropertyType DWord -Value $Value -Force | Out-Null
                }
            } catch { Write-Warning "UL-TaskbarPreferences: $($_.Exception.Message)"; return }
        """;

    private static string? Render(string calendar, string center)
    {
        if (!Calendars.Any(c => c.Id == calendar))
            throw new ConfigurationValidationException(nameof(InstallPlan.TaskbarCalendar), UiText.Source("v169.calendar.invalid"));
        if (!Centers.Any(c => c.Id == center))
            throw new ConfigurationValidationException(nameof(InstallPlan.NotificationCenter), UiText.Source("v169.center.invalid"));
        if (calendar == Keep && center == Keep) return null;
        var lines = new List<string> { Header.Replace("\r\n", "\n") };
        if (calendar != Keep)
        {
            lines.Add("    if ($build -ge 15063) {");
            lines.Add("        try {");
            if (calendar != "gregorian")
                lines.Add($"            Set-TaskbarPolicy Settings ConfigureTaskbarCalendar {(calendar == "lunarSimplified" ? 2 : 3)}");
            lines.Add($"            Set-TaskbarPolicy Settings AllowConfigureTaskbarCalendar {(calendar == "gregorian" ? 0 : 1)}");
            lines.Add("        } catch { Write-Warning \"UL-TaskbarCalendar: $($_.Exception.Message)\" }");
            lines.Add("    } else { Write-Warning 'UL-TaskbarCalendar: unsupported Windows build' }");
        }
        if (center != Keep)
        {
            lines.Add("    try {");
            lines.Add("        $device = 'HKLM:\\SOFTWARE\\Policies\\Microsoft\\Windows\\Explorer'");
            lines.Add("        if ((Test-Path -LiteralPath $device) -and $null -ne (Get-ItemProperty -LiteralPath $device).DisableNotificationCenter) {");
            lines.Add("            Write-Warning 'UL-NotificationCenter: device policy present'");
            lines.Add("        } else {");
            lines.Add($"            Set-TaskbarPolicy Explorer DisableNotificationCenter {(center == "on" ? 0 : 1)}");
            lines.Add("        }");
            lines.Add("    } catch { Write-Warning \"UL-NotificationCenter: $($_.Exception.Message)\" }");
        }
        lines.Add("}");
        return string.Join('\n', lines);
    }

    public static string? Build(InstallPlan plan) => Render(plan.TaskbarCalendar, plan.NotificationCenter);
    internal static void Clear(InstallPlan plan) => plan.TaskbarCalendar = plan.NotificationCenter = Keep;

    internal static bool Read(InstallPlan plan, string body)
    {
        if (body.Length > 4096) return false;
        foreach (var calendar in Calendars)
        foreach (var center in Centers)
        {
            if (Render(calendar.Id, center.Id) != body) continue;
            plan.TaskbarCalendar = calendar.Id;
            plan.NotificationCenter = center.Id;
            return true;
        }
        return false;
    }

    public static string Warning(InstallPlan p) => p.NotificationCenter != "off" ? "" :
        UiText.Source(p.TaskbarCalendar == Keep ? "v169.center.warning" : "v169.center.conflict");

    public static IEnumerable<string> Describe(InstallPlan p)
    {
        if (p.TaskbarCalendar != Keep)
            yield return Line("v169.calendar.title", p.TaskbarCalendar, Calendars);
        if (p.NotificationCenter != Keep)
            yield return Line("v169.center.title", p.NotificationCenter, Centers);
        if (Warning(p) is { Length: > 0 } warning) yield return warning;
    }

    private static string Line(string title, string id, (string Id, string Key)[] choices) =>
        UiText.Join(" · ", new[] { UiText.Source(title), UiText.Source(choices.FirstOrDefault(c => c.Id == id).Key ?? "v163.search.unrecognized") });
}
