using System.Globalization;
using UnattendLocal.Localization;

namespace UnattendLocal.Core;

public partial class InstallPlan
{
    // An empty entry leaves the existing value alone. Zero is an explicit change.
    private string _displayAc = "", _displayDc = "", _sleepAc = "", _sleepDc = "";
    private string _hibernateAc = "", _hibernateDc = "", _diskAc = "", _diskDc = "";
    public string PowerDisplayAcMinutes { get => _displayAc; set => Set(ref _displayAc, value); }
    public string PowerDisplayDcMinutes { get => _displayDc; set => Set(ref _displayDc, value); }
    public string PowerSleepAcMinutes { get => _sleepAc; set => Set(ref _sleepAc, value); }
    public string PowerSleepDcMinutes { get => _sleepDc; set => Set(ref _sleepDc, value); }
    public string PowerHibernateAcMinutes { get => _hibernateAc; set => Set(ref _hibernateAc, value); }
    public string PowerHibernateDcMinutes { get => _hibernateDc; set => Set(ref _hibernateDc, value); }
    public string PowerDiskAcMinutes { get => _diskAc; set => Set(ref _diskAc, value); }
    public string PowerDiskDcMinutes { get => _diskDc; set => Set(ref _diskDc, value); }
}

public static class PowerTimeouts
{
    private sealed record Setting(string Field, string Switch, string Label, Func<InstallPlan, string> Read, Action<InstallPlan, string> Write);
    private static readonly Setting[] Settings =
    [
        new(nameof(InstallPlan.PowerDisplayAcMinutes), "monitor-timeout-ac", "power.timeout.display", p => p.PowerDisplayAcMinutes, (p, v) => p.PowerDisplayAcMinutes = v),
        new(nameof(InstallPlan.PowerDisplayDcMinutes), "monitor-timeout-dc", "power.timeout.display", p => p.PowerDisplayDcMinutes, (p, v) => p.PowerDisplayDcMinutes = v),
        new(nameof(InstallPlan.PowerSleepAcMinutes), "standby-timeout-ac", "power.timeout.sleep", p => p.PowerSleepAcMinutes, (p, v) => p.PowerSleepAcMinutes = v),
        new(nameof(InstallPlan.PowerSleepDcMinutes), "standby-timeout-dc", "power.timeout.sleep", p => p.PowerSleepDcMinutes, (p, v) => p.PowerSleepDcMinutes = v),
        new(nameof(InstallPlan.PowerHibernateAcMinutes), "hibernate-timeout-ac", "power.timeout.hibernate", p => p.PowerHibernateAcMinutes, (p, v) => p.PowerHibernateAcMinutes = v),
        new(nameof(InstallPlan.PowerHibernateDcMinutes), "hibernate-timeout-dc", "power.timeout.hibernate", p => p.PowerHibernateDcMinutes, (p, v) => p.PowerHibernateDcMinutes = v),
        new(nameof(InstallPlan.PowerDiskAcMinutes), "disk-timeout-ac", "power.timeout.disk", p => p.PowerDiskAcMinutes, (p, v) => p.PowerDiskAcMinutes = v),
        new(nameof(InstallPlan.PowerDiskDcMinutes), "disk-timeout-dc", "power.timeout.disk", p => p.PowerDiskDcMinutes, (p, v) => p.PowerDiskDcMinutes = v)
    ];

    // /change takes minutes on the active plan. It never selects a different scheme
    // or turns on hibernation. Keep each failure local to the requested timeout.
    private const string Header = """
        & {
            function Set-UnattendTimeout ([string] $Setting, [int] $Minutes) {
                try {
                    & "$env:SystemRoot\System32\powercfg.exe" /change $Setting $Minutes
                    if ($LASTEXITCODE -ne 0) { Write-Warning "powercfg $Setting failed ($LASTEXITCODE)" }
                } catch {
                    Write-Warning "powercfg $Setting failed ($_)"
                }
            }
        """;

    private static bool Valid(string? value) =>
        value is { Length: >= 1 and <= 4 } && value.All(char.IsAsciiDigit)
        && int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out int minutes)
        && minutes <= 1440 && minutes.ToString(CultureInfo.InvariantCulture) == value;

    private static string Prefix(Setting setting) => $"    Set-UnattendTimeout '{setting.Switch}' ";

    internal static IEnumerable<string> Describe(InstallPlan p)
    {
        foreach (var setting in Settings)
        {
            string value = setting.Read(p);
            if (value == "") continue;
            string time = value == "0"
                ? UiText.Source(setting.Switch.StartsWith("hibernate-", StringComparison.Ordinal) ? "power.timeout.adaptive" : "power.timeout.never")
                : Valid(value) ? UiText.Format("power.timeout.minutes", value) : UiText.Source("v163.search.unrecognized");
            yield return UiText.Format("power.timeout.summary", UiText.Source(setting.Label),
                UiText.Source(setting.Switch.EndsWith("-ac", StringComparison.Ordinal) ? "power.timeout.ac" : "power.timeout.dc"), time);
        }
    }

    public static string? BuildScript(InstallPlan p)
    {
        var lines = new List<string>();
        foreach (var setting in Settings)
        {
            string value = setting.Read(p);
            if (value == "") continue;
            if (!Valid(value))
                throw new ConfigurationValidationException(setting.Field, UiText.Format("power.timeout.invalid",
                    UiText.Source(setting.Label), UiText.Source(setting.Switch.EndsWith("-ac", StringComparison.Ordinal)
                        ? "power.timeout.ac" : "power.timeout.dc")));
            lines.Add(Prefix(setting) + value);
        }
        return lines.Count == 0 ? null : Header.Replace("\r\n", "\n") + "\n" + string.Join('\n', lines) + "\n}";
    }

    public static bool TryImport(InstallPlan p, string script)
    {
        // Only consume an intact generated block. A custom script, even with
        // matching commands, must remain untouched and must not change the plan.
        if (script.Length > 2048) return false;
        string body = script.Replace("\r\n", "\n");
        string start = Header.Replace("\r\n", "\n") + "\n";
        if (!body.StartsWith(start, StringComparison.Ordinal) || !body.EndsWith("\n}", StringComparison.Ordinal)) return false;
        if (body.Length <= start.Length + 2) return false;
        var lines = body[start.Length..^2].Split('\n');
        var values = new Dictionary<Setting, string>();
        int index = 0;
        foreach (var setting in Settings)
        {
            string prefix = Prefix(setting);
            if (!lines[index].StartsWith(prefix, StringComparison.Ordinal)) continue;
            string value = lines[index][prefix.Length..];
            if (!Valid(value)) return false;
            values.Add(setting, value);
            if (++index == lines.Length) break;
        }
        if (index != lines.Length) return false;
        foreach (var setting in Settings) setting.Write(p, values.GetValueOrDefault(setting, ""));
        return true;
    }
}
