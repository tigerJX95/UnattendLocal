using UnattendLocal.Localization;

namespace UnattendLocal.Core;

public partial class InstallPlan
{
    private bool disableHibernation;
    public bool DisableHibernation { get => disableHibernation; set => Set(ref disableHibernation, value); }

    private string compactView = "keep", recentFiles = "keep", frequentFolders = "keep", cloudFiles = "keep";
    public string ExplorerCompact { get => compactView; set => Set(ref compactView, value); }
    public string ExplorerRecent { get => recentFiles; set => Set(ref recentFiles, value); }
    public string ExplorerFrequent { get => frequentFolders; set => Set(ref frequentFolders, value); }
    public string ExplorerCloud { get => cloudFiles; set => Set(ref cloudFiles, value); }
}

public static class Hibernation
{
    private const string Body = """
        try {
            & "$env:SystemRoot\System32\powercfg.exe" /hibernate off
            if ($LASTEXITCODE -ne 0) { Write-Warning "powercfg /hibernate failed ($LASTEXITCODE)" }
        } catch {
            Write-Warning "Unable to disable hibernation ($_)"
        }
        """;

    public static string? Build(InstallPlan plan)
    {
        if (!plan.DisableHibernation) return null;
        if (plan.LidAc == "2") throw new ConfigurationValidationException(nameof(plan.LidAc), UiText.Source("v169.sleep.ac"));
        if (plan.LidDc == "2") throw new ConfigurationValidationException(nameof(plan.LidDc), UiText.Source("v169.sleep.dc"));
        return Body.Replace("\r\n", "\n");
    }

    internal static bool Read(InstallPlan plan, string body) =>
        plan.DisableHibernation = body == Body.Replace("\r\n", "\n");

    private static readonly System.Text.RegularExpressions.Regex PowerCommand = new(
        """\bpowercfg(?:\.exe)?["']?\s+[-/]h(?:ibernate)?\s+(on|off)\b""",
        System.Text.RegularExpressions.RegexOptions.IgnoreCase | System.Text.RegularExpressions.RegexOptions.CultureInvariant |
        System.Text.RegularExpressions.RegexOptions.NonBacktracking);

    // Examine the generated deployment payload, without running or rewriting custom commands.
    internal static bool NeedsReview(System.Xml.XmlDocument doc, bool builtIn)
    {
        bool found = false;
        foreach (System.Xml.XmlNode node in doc.SelectNodes("//*[local-name()='File' or local-name()='Path' or local-name()='CommandLine' or local-name()='PEScriptCopy']")!)
        {
            string text = node.InnerText;
            if (!text.Contains("powercfg", StringComparison.OrdinalIgnoreCase)) continue;
            foreach (System.Text.RegularExpressions.Match match in PowerCommand.Matches(text))
            {
                if (found || builtIn && match.Groups[1].Value.Equals("on", StringComparison.OrdinalIgnoreCase)) return true;
                found = true;
            }
        }
        return false;
    }

    public static bool TimerConflict(InstallPlan p) => p.DisableHibernation &&
        (int.TryParse(p.PowerHibernateAcMinutes, out int ac) && ac > 0 ||
         int.TryParse(p.PowerHibernateDcMinutes, out int dc) && dc > 0);

    public static IEnumerable<string> Describe(InstallPlan p)
    {
        if (!p.DisableHibernation) yield break;
        yield return UiText.Source("v169.sleep.title");
        if (p.LidAc == "2") yield return UiText.Source("v169.sleep.ac");
        if (p.LidDc == "2") yield return UiText.Source("v169.sleep.dc");
        if (TimerConflict(p)) yield return UiText.Source("v169.sleep.timer");
    }
}

public static class ExplorerHome
{
    private record Preference(string Field, string Title, string Value, int MinimumBuild,
        Func<InstallPlan, string> Get, Action<InstallPlan, string> Set);
    private static readonly Preference[] Options =
    [
        new(nameof(InstallPlan.ExplorerCompact), "v169.ex.compact", "UseCompactMode", 22000, p => p.ExplorerCompact, (p, v) => p.ExplorerCompact = v),
        new(nameof(InstallPlan.ExplorerRecent), "v169.ex.recent", "ShowRecent", 10240, p => p.ExplorerRecent, (p, v) => p.ExplorerRecent = v),
        new(nameof(InstallPlan.ExplorerFrequent), "v169.ex.frequent", "ShowFrequent", 10240, p => p.ExplorerFrequent, (p, v) => p.ExplorerFrequent = v),
        new(nameof(InstallPlan.ExplorerCloud), "v169.ex.cloud", "ShowCloudFilesInQuickAccess", 22621, p => p.ExplorerCloud, (p, v) => p.ExplorerCloud = v)
    ];

    // A private scope on the target user's first logon. No deletion, history reset or policy changes.
    private const string Header = """
        & {
            $os = Get-ItemProperty -LiteralPath 'HKLM:\SOFTWARE\Microsoft\Windows NT\CurrentVersion' -ErrorAction SilentlyContinue
            if ($os.InstallationType -ne 'Client' -or $os.CurrentBuildNumber -notmatch '^[0-9]+$') { return }
            $base = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Explorer'
            function Set-ExplorerPreference ([string]$Name, [int]$Value, [int]$Minimum) {
                if ([int]$os.CurrentBuildNumber -lt $Minimum) { Write-Verbose "Skipping unsupported $Name"; return }
                $path = if ($Name -eq 'UseCompactMode') { "$base\Advanced" } else { $base }
                try {
                    if (-not (Test-Path -LiteralPath $path)) { New-Item -Path $path -Force -ErrorAction Stop | Out-Null }
                    New-ItemProperty -LiteralPath $path -Name $Name -Value $Value -PropertyType DWord -Force -ErrorAction Stop | Out-Null
                } catch { Write-Warning "Cannot set $Name ($_) " }
            }
        """;

    private static string Line(Preference option, string mode) =>
        $"    Set-ExplorerPreference '{option.Value}' {(mode == "on" ? 1 : 0)} {option.MinimumBuild}";

    public static string? Build(InstallPlan plan)
    {
        var lines = new List<string>();
        foreach (var opt in Options)
        {
            string setting = opt.Get(plan);
            if (setting == "keep") continue;
            if (setting is not ("on" or "off"))
                throw new ConfigurationValidationException(opt.Field, UiText.Source("v169.ex.invalid"));
            lines.Add(Line(opt, setting));
        }
        return lines.Count == 0 ? null : Header.Replace("\r\n", "\n") + "\n" + string.Join('\n', lines) + "\n}";
    }

    internal static void Clear(InstallPlan plan)
    {
        foreach (var option in Options) option.Set(plan, "keep");
    }

    // Recognize only the exact generated body, including stage and ordering.
    internal static bool Read(InstallPlan plan, string body)
    {
        if (body.Length > 4096) return false;
        var candidate = new InstallPlan();
        var lines = body.Split('\n').ToHashSet(StringComparer.Ordinal);
        foreach (var opt in Options)
            foreach (var value in new[] { "on", "off" })
                if (lines.Contains(Line(opt, value))) opt.Set(candidate, value);
        if (Build(candidate) != body) return false;
        foreach (var opt in Options) opt.Set(plan, opt.Get(candidate));
        return true;
    }

    public static IEnumerable<string> Describe(InstallPlan plan)
    {
        foreach (var opt in Options)
        {
            string value = opt.Get(plan);
            if (value == "keep") continue;
            yield return UiText.Join(" · ", new[] { UiText.Source(opt.Title), UiText.Source(value switch {
                "on" => "v169.ex.on", "off" => "v169.ex.off", _ => "v163.search.unrecognized" }) });
        }
    }
}
