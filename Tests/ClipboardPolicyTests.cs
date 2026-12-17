using System.Text;
using System.Xml;
using UnattendLocal.Core;
using static UnattendLocal.Core.ClipboardPolicies;

static class ClipboardPolicyTests
{
    public static int Run(GeneratorService g)
    {
        int count = 0;
        void Check(bool ok, string message)
        {
            if (!ok) throw new Exception("Clipboard policies: " + message);
            count++;
        }

        var plan = QuickPresets.Create(QuickPresets.Minimal);
        Check(BuildScript(plan) == null && BuildScript(PlanStore.Deserialize("""{"SchemaVersion":1}""")) == null,
            "new and legacy plans leave both policies unmanaged");
        string Generate(InstallPlan p) => Encoding.UTF8.GetString(g.Generate(p));
        string original = Generate(plan);
        Check(!original.Contains("AllowClipboardHistory") && !original.Contains("AllowCrossDeviceClipboard"),
            "no policy in default XML");

        string[] modes = [Default, Allow, Block];
        foreach (string history in modes)
        foreach (string sync in modes)
        {
            plan.ClipboardHistoryPolicy = history;
            plan.ClipboardSyncPolicy = sync;
            string? body = BuildScript(plan);
            if (history == Default && sync == Default) continue;
            const string key = @"HKEY_LOCAL_MACHINE\SOFTWARE\Policies\Microsoft\Windows\System";
            bool Matches(string name, string mode) => mode == Default ? !body!.Contains(name) :
                body!.Contains($"'{key}', '{name}', {(mode == Allow ? 1 : 0)}, [Microsoft.Win32.RegistryValueKind]::DWord");
            Check(body != null && Matches("AllowClipboardHistory", history) && Matches("AllowCrossDeviceClipboard", sync)
                && !body.Contains("HKEY_CURRENT_USER") && !body.Contains("HKCU"), $"device values for {history}/{sync}");
            foreach (string eol in new[] { "\n", "\r\n" })
            {
                var restored = new InstallPlan();
                Check(TryImport(restored, body!.ReplaceLineEndings(eol)) && restored.ClipboardHistoryPolicy == history
                    && restored.ClipboardSyncPolicy == sync, $"exact import of {history}/{sync}");
                Check(!TryImport(restored, body), "a second policy script cannot overwrite a previous import");
            }
        }

        plan.ClipboardHistoryPolicy = Allow;
        plan.ClipboardSyncPolicy = Block;
        string expected = BuildScript(plan)!;
        Check(BuildScript(PlanStore.Deserialize(PlanStore.Serialize(plan, false))) == expected, "plan persistence");
        string xml = Generate(plan);
        const string path = @"C:\Windows\Setup\Scripts\UL-Clipboard.ps1";
        var files = XmlMerge.Read(xml).SelectNodes("//*[local-name()='File']")!.Cast<XmlElement>().ToArray();
        Check(files.Single(f => f.GetAttribute("path") == path).InnerText.Trim().ReplaceLineEndings("\n") == expected &&
            files.Single(f => f.InnerText.Contains(path)).GetAttribute("path").EndsWith(@"\Specialize.ps1"),
            "the policy script runs once in specialize");
        var imported = XmlPlanImport.Import(xml, g);
        Check(imported.ImportedXml!.Blockers.Length == 0 && BuildScript(imported) == expected && !imported.Scripts.Any(),
            "XML restores policy controls without a duplicate custom script");
        imported.ClipboardHistoryPolicy = imported.ClipboardSyncPolicy = Default;
        Check(!Generate(imported).Contains(path), "removing imported policies removes both file and call");

        foreach (var altered in new[] { "", expected + "\nWrite-Output 1", expected.Replace("HKEY_LOCAL_MACHINE", "HKEY_CURRENT_USER"),
            expected.Replace("AllowCrossDeviceClipboard", "AllowClipboardHistory"), expected.Replace(", 1,", ", 2,") })
        {
            var untouched = new InstallPlan();
            Check(!TryImport(untouched, altered) && BuildScript(untouched) == null, "unrecognized script leaves both settings unchanged");
        }

        void Reject(InstallPlan invalid, string field)
        {
            try { BuildScript(invalid); }
            catch (ConfigurationValidationException e) when (e.Field == field) { count++; return; }
            throw new Exception("Expected invalid clipboard field " + field);
        }
        Reject(new InstallPlan { ClipboardHistoryPolicy = "allow" }, nameof(plan.ClipboardHistoryPolicy));
        Reject(new InstallPlan { ClipboardSyncPolicy = "0; Write-Output 1" }, nameof(plan.ClipboardSyncPolicy));
        return count;
    }
}
