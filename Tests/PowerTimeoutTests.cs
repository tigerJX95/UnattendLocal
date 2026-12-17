using System.Text;
using System.Text.Json.Nodes;
using UnattendLocal.Core;
using UnattendLocal.Localization;

static class PowerTimeoutTests
{
    public static int Run(GeneratorService g)
    {
        int checks = 0;
        void Check(bool ok, string label)
        {
            if (!ok) throw new Exception("Power timeouts: " + label);
            checks++;
        }

        var p = QuickPresets.Create(QuickPresets.Minimal);
        Check(PowerTimeouts.BuildScript(p) == null && !Encoding.UTF8.GetString(g.Generate(p)).Contains("Set-UnattendTimeout"),
            "default leaves all timeouts untouched");
        p.PowerPlanMode = NativePreferences.Balanced;
        Check(PowerTimeouts.BuildScript(p) == null, "plan selection does not force timeouts");
        p.PowerSleepAcMinutes = "0";
        string never = PowerTimeouts.BuildScript(p)!;
        Check(never.Contains("'standby-timeout-ac' 0") && never.Split("-timeout-").Length == 2,
            "never differs from an omitted value and only affects one supply");
        p.PowerDisplayAcMinutes = "1";
        p.PowerDisplayDcMinutes = "3";
        p.PowerSleepDcMinutes = "7";
        p.PowerHibernateAcMinutes = "1440";
        p.PowerHibernateDcMinutes = "0";
        p.PowerDiskAcMinutes = "20";
        p.PowerDiskDcMinutes = "55";
        string all = PowerTimeouts.BuildScript(p)!;
        foreach (string pair in new[] { "'monitor-timeout-ac' 1", "'monitor-timeout-dc' 3",
            "'standby-timeout-ac' 0", "'standby-timeout-dc' 7", "'hibernate-timeout-ac' 1440",
            "'hibernate-timeout-dc' 0", "'disk-timeout-ac' 20", "'disk-timeout-dc' 55" })
            Check(all.Contains("Set-UnattendTimeout " + pair + "\n"), pair);
        Check(all.Contains("/change") && !all.Contains("/setactive") && !all.Contains("/hibernate") &&
            all.Contains("$LASTEXITCODE") && all.Contains("catch"), "current plan only, handles native failures");

        var copy = new InstallPlan { PowerPlanMode = NativePreferences.PowerSaver };
        foreach (string text in new[] { all, all.Replace("\n", "\r\n") })
            Check(PowerTimeouts.TryImport(copy, text) && PowerTimeouts.BuildScript(copy) == all &&
                copy.PowerPlanMode == NativePreferences.PowerSaver, "strict LF/CRLF round-trip retains plan selection");
        Check(PowerTimeouts.TryImport(copy, never) && PowerTimeouts.BuildScript(copy) == never, "omitted values reset");
        foreach (string modified in new[] { "", all + "\n", all + "; Write-Output custom", all.Replace("/change", "/query"),
            all.Replace("monitor-timeout-ac", "monitor-timeout-dc"), all.Replace("1440", "1441"),
            all.Replace("1440", "0; exit"), all.Replace("'disk-timeout-dc'", "'invalid'"), all[..^2] })
            Check(!PowerTimeouts.TryImport(copy, modified) && PowerTimeouts.BuildScript(copy) == never,
                "custom or malformed script rejected atomically");

        const string scriptName = "UL-PowerTimeouts.ps1";
        string Generate(InstallPlan plan) => Encoding.UTF8.GetString(g.Generate(plan));
        string xml = Generate(p);
        var files = XmlMerge.Read(xml).SelectNodes("//*[local-name()='File']")!.OfType<System.Xml.XmlElement>().ToArray();
        string Body(string name) => files.Single(f => f.GetAttribute("path").EndsWith("\\" + name, StringComparison.Ordinal))
            .InnerText.Replace("\r\n", "\n").Trim();
        Check(Body(scriptName) == all && Body("FirstLogon.ps1").Contains(scriptName),
            "generated script runs on first sign-in");
        var imported = XmlPlanImport.Import(xml, g);
        Check(imported.ImportedXml!.Blockers.Length == 0 && PowerTimeouts.BuildScript(imported) == all &&
              imported.PowerPlanMode == NativePreferences.Balanced, "XML round-trip retains timeouts and plan");
        imported.PowerDisplayDcMinutes = "27";
        var edited = XmlPlanImport.Import(Generate(imported), g);
        Check(edited.PowerDisplayDcMinutes == "27" && edited.PowerDisplayAcMinutes == "1",
            "editing battery timeout preserves plugged-in timeout");
        foreach (var field in typeof(InstallPlan).GetProperties().Where(f => f.Name.StartsWith("Power") && f.Name.EndsWith("Minutes")))
            field.SetValue(edited, "");
        Check(!Generate(edited).Contains(scriptName), "clearing all timeouts removes the generated action");

        string json = PlanStore.Serialize(p, true);
        Check(PowerTimeouts.BuildScript(PlanStore.Deserialize(json)) == all, "JSON round-trip");
        var legacy = JsonNode.Parse(json)!.AsObject();
        foreach (var key in legacy.Select(k => k.Key).Where(k => k.StartsWith("Power") && k.EndsWith("Minutes")).ToArray())
            legacy.Remove(key);
        Check(PowerTimeouts.BuildScript(PlanStore.Deserialize(legacy.ToJsonString())) == null, "old plans stay inert");

        foreach (string invalid in new[] { "1441", "-1", "01", "+1", "5.0", "1e2", " 1", "1\n", "１２", "5; exit", "2147483648" })
        {
            p.PowerDiskDcMinutes = invalid;
            try { PowerTimeouts.BuildScript(p); throw new Exception("Accepted invalid timeout " + invalid); }
            catch (ConfigurationValidationException ex)
            {
                Check(ex.Field == nameof(p.PowerDiskDcMinutes) && UiText.EnglishText(ex.Message).Contains("1440"),
                    "invalid input has a localized field-specific error");
            }
        }
        return checks;
    }
}
