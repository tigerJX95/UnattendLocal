using UnattendLocal.Localization;

namespace UnattendLocal.Core;

public partial class InstallPlan
{
    private string lidAc = LidActions.Keep, lidDc = LidActions.Keep;
    public string LidAc { get => lidAc; set => Set(ref lidAc, value); }
    public string LidDc { get => lidDc; set => Set(ref lidDc, value); }
}

public static class LidActions
{
    public const string Keep = "keep";
    private static readonly string[] Options = [Keep, "0", "1", "2", "3"];
    private static string Label(string action) => UiText.Source(action switch
    {
        Keep => "power.timeout.keep", "0" => "v167.noAction", "1" => "v167.sleep",
        "2" => "v167.hibernate", "3" => "v167.shutdown", _ => "v167.lidInvalid"
    });

    public static IEnumerable<string> Describe(InstallPlan p)
    {
        foreach (var (supply, action) in new[] { ("power.timeout.ac", p.LidAc), ("power.timeout.dc", p.LidDc) })
            if (action != Keep) yield return UiText.Join(" · ", new[] { UiText.Source("v167.lid"), UiText.Source(supply), Label(action) });
    }

    private const string Header = """
$lid = Get-CimInstance -ClassName Win32_PnPEntity -ErrorAction SilentlyContinue |
    Where-Object { $_.PNPDeviceID -like 'ACPI\PNP0C0D\*' -and $_.Present -ne $false } | Select-Object -First 1
$powercfg = Join-Path $env:SystemRoot 'System32\powercfg.exe'
if ($lid -and (Test-Path -LiteralPath $powercfg)) {
    $scheme = & $powercfg /getactivescheme
    if ($LASTEXITCODE -eq 0 -and $scheme -match '[0-9a-f]{8}-(?:[0-9a-f]{4}-){3}[0-9a-f]{12}') {
        $id = $Matches[0]
        $changed = $false
""";
    public static string? BuildScript(InstallPlan p)
    {
        if (p.LidAc == Keep && p.LidDc == Keep) return null;
        var lines = new List<string> { Header.Replace("\r\n", "\n") };
        void Add(string field, string supply, string value)
        {
            if (value == Keep) return;
            if (!Options.Contains(value)) throw new ConfigurationValidationException(field, UiText.Source("v167.lidInvalid"));
            lines.Add($"        & $powercfg /set{supply}valueindex $id SUB_BUTTONS LIDACTION {value}");
            lines.Add("        if ($LASTEXITCODE -eq 0) { $changed = $true }");
        }
        Add(nameof(p.LidAc), "ac", p.LidAc);
        Add(nameof(p.LidDc), "dc", p.LidDc);
        lines.Add("        if ($changed) { & $powercfg /setactive $id }\n    }\n}");
        return string.Join('\n', lines);
    }

    // Match only complete known scripts. Never interpret imported PowerShell.
    public static bool TryImport(InstallPlan p, string script)
    {
        if (script.Length > 2048) return false;
        var body = script.Replace("\r\n", "\n");
        var candidate = new InstallPlan();
        foreach (var ac in Options)
        foreach (var dc in Options)
        {
            candidate.LidAc = ac;
            candidate.LidDc = dc;
            if (body != BuildScript(candidate)) continue;
            p.LidAc = ac;
            p.LidDc = dc;
            return true;
        }
        return false;
    }
}
