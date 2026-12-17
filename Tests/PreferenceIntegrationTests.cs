using System.Text;
using System.Xml;
using UnattendLocal.Core;
using UnattendLocal.Desktop;
using UnattendLocal.Localization;

static class PreferenceIntegrationTests
{
    public static int Run(GeneratorService g)
    {
        int count = 0;
        void Check(bool ok, string label)
        {
            if (!ok) throw new Exception("Deployment settings: " + label);
            count++;
        }
        string Generate(InstallPlan p) => Encoding.UTF8.GetString(g.Generate(p));
        const string marker = "Write-Output 'keep-user-script'";
        string[] names = ["UL-Clipboard.ps1", "UL-PowerTimeouts.ps1", "UL-InitialAudio.ps1"];
        var plan = InstallPlan.New();
        plan.Users[0].Password = "Test-Preference-1!";
        plan.Scripts.Add(new ScriptEntry { Phase = "FirstLogon", Type = "Ps1", Content = marker, Enabled = true });
        var plain = Generate(plan);
        Check(!names.Any(plain.Contains), "no added script by default");
        plan.DisableStartupSound = plan.TurnOffSystemSounds = true;
        plan.SetInitialVolume = plan.MuteAtFirstLogon = true;
        plan.InitialVolume = 41;
        plan.PowerDisplayAcMinutes = "15";
        plan.PowerSleepDcMinutes = "0";
        plan.ClipboardSyncPolicy = ClipboardPolicies.Block;
        plan.ClipboardHistoryPolicy = ClipboardPolicies.Allow;
        string summary = UiText.EnglishText(Recommendations.Summary(plan));
        Check(summary.Contains("41%") && summary.Contains("15 min") && summary.Contains("Never")
              && summary.Contains("Clipboard history") && summary.Contains("Block"), "review lists effective choices in English");
        var xml = Generate(plan);
        foreach (bool reversible in new[] { true, false })
        {
            var doc = XmlMerge.Read(xml);
            if (!reversible)
                foreach (XmlComment c in doc.SelectNodes("//comment()")!.Cast<XmlComment>().ToArray()) c.ParentNode!.RemoveChild(c);
            var imported = XmlPlanImport.Import(doc.OuterXml, g);
            Check(imported.ImportedXml!.Blockers.Length == 0 && imported.DisableStartupSound && imported.TurnOffSystemSounds
                && imported.SetInitialVolume && imported.InitialVolume == 41 && imported.MuteAtFirstLogon
                && imported.PowerDisplayAcMinutes == "15" && imported.PowerSleepDcMinutes == "0"
                && imported.ClipboardHistoryPolicy == ClipboardPolicies.Allow && imported.ClipboardSyncPolicy == ClipboardPolicies.Block,
                "all settings imported, reversible=" + reversible);
            Check(imported.Scripts.Count == 1 && imported.Scripts.Single().Content.Trim() == marker, "user script retained separately");
            imported.PowerDisplayAcMinutes = "28";
            imported.ClipboardHistoryPolicy = ClipboardPolicies.Default;
            imported.MuteAtFirstLogon = false;
            var edited = Generate(imported);
            Check(names.All(n => edited.Split(n).Length == 3) && edited.Split(marker).Length == 2,
                "one call and payload per setting, no duplicate script");
            var read = XmlPlanImport.Import(edited, g);
            Check(read.PowerDisplayAcMinutes == "28" && read.ClipboardHistoryPolicy == ClipboardPolicies.Default &&
                !read.MuteAtFirstLogon && read.SetInitialVolume, "edits remain independent");
            read.PowerDisplayAcMinutes = read.PowerSleepDcMinutes = "";
            read.SetInitialVolume = false;
            read.ClipboardSyncPolicy = ClipboardPolicies.Default;
            var cleared = Generate(read);
            Check(!names.Any(cleared.Contains) && cleared.Split(marker).Length == 2, "clearing settings leaves unmodified user script");
        }
        var duplicate = XmlMerge.Read(xml);
        var duplicateCaller = duplicate.SelectNodes("//*[local-name()='File']")!.Cast<XmlElement>()
            .Single(f => f.InnerText.Trim() == marker);
        duplicateCaller.InnerText += @"
& 'c:\windows\setup\scripts\ul-powerTimeouts.ps1';";
        var ambiguous = XmlPlanImport.Import(duplicate.OuterXml, g);
        Check(ambiguous.PowerDisplayAcMinutes == "" && ambiguous.PowerSleepDcMinutes == "" && ambiguous.SetInitialVolume,
            "a second call differing only in case prevents automatic recognition of that setting");
        var changed = XmlMerge.Read(xml);
        var file = changed.SelectNodes("//*[local-name()='File']")!.Cast<XmlElement>()
            .Single(f => f.GetAttribute("path").EndsWith(names[1], StringComparison.Ordinal));
        file.InnerText += "\n# locally customized";
        var custom = XmlPlanImport.Import(changed.OuterXml, g);
        Check(custom.PowerDisplayAcMinutes == "" && custom.PowerSleepDcMinutes == "" &&
            custom.ImportedXml!.Notices.Any(n => n.Contains(names[1])), "custom payload takes precedence over snapshot");
        Check(Generate(custom).Contains("# locally customized"), "preserve an unrecognized payload");
        custom.PowerSleepAcMinutes = "21";
        try { Generate(custom); throw new Exception("Overwrote an unrecognized deployment script"); }
        catch (ArgumentException) { count++; }
        Check(ConfigurationErrorLocation.FromField(nameof(plan.PowerDiskDcMinutes))?.Setting.Target == "PowerTimeoutsPanel" &&
            ConfigurationErrorLocation.FromField(nameof(plan.InitialVolume))?.Setting.Target == "InitialVolumeEditor",
            "validation navigates to new controls");
        return count;
    }
}
