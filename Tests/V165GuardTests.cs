using System.Text;
using System.Text.Json;
using UnattendLocal.Core;
using UnattendLocal.Localization;

internal static class V165GuardTests
{
    public static int Run(GeneratorService generator)
    {
        var failures = new List<string>();
        int count = 0;
        void Check(bool ok, string description) { if (!ok) failures.Add(description); count++; }
        var dir = Directory.CreateTempSubdirectory();
        var previous = UiText.Language;
        var originalManifest = JsonSerializer.Serialize(UiText.Languages);
        try
        {
            var manifest = Path.Combine(dir.FullName, "languages.json");
            string name = UiText.Languages.Single(x=>x.Code=="en-US").Name;
            string cancel = UiText.SourceResources.Single(x=>x.Value=="取消").Key;
            foreach(var text in new[]{"a\u202eb", "a\u0000b", "a\u2066b", "a\u0007b"})
                Check(!UiText.IsValidEntry(cancel,text), "control / direction override in translation");
            foreach(var bad in new[]{"en-us", "en-US\n", "con", "nul", "aux"})
            {
                File.WriteAllText(manifest,JsonSerializer.Serialize(new[] {
                    new { Code="zh-CN", Name="简体中文" }, new { Code="en-US", Name=name }, new { Code=bad, Name="Other" } }));
                Check(!UiText.LoadLanguageManifest(manifest,out _), "unsafe or ambiguous manifest name: "+bad.Trim());
            }
            foreach (string source in new[] { "zh-CN", "zh-Hant", "en-US", "ja-JP", "ko-KR", "id-ID" })
            foreach (var comp in new[]{"Microsoft-Windows-PnpCustomizationsWinPE","Microsoft-Windows-PnpCustomizationsNonWinPE"})
            {
                string xml=$"""
                <unattend xmlns="urn:schemas-microsoft-com:unattend"><settings pass="offlineServicing">
                 <component name="{comp}" processorArchitecture="amd64"><DriverPaths>
                  <PathAndCredentials><Credentials><Password>example-only</Password></Credentials></PathAndCredentials>
                 </DriverPaths></component></settings></unattend>
                """;
                UiText.SetLanguage(source);
                var sanitized=GeneratorService.Preview(Encoding.UTF8.GetBytes(xml),null,UiText.Get);
                UiText.SetLanguage(source == "ko-KR" ? "ja-JP" : "ko-KR");
                Check(!sanitized.Contains("example-only"),"driver password visible");
                var plan=XmlPlanImport.Import(sanitized[sanitized.IndexOf("<unattend",StringComparison.Ordinal)..],generator);
                Check(plan.ImportedXml!.Blockers.Contains(UiText.Source("import.credentials.driver")), "driver placeholder accepted: "+comp);
            }
        }
        finally
        {
            File.WriteAllText(Path.Combine(dir.FullName,"restore.json"),originalManifest);
            UiText.LoadLanguageManifest(Path.Combine(dir.FullName,"restore.json"),out _);
            UiText.SetLanguage(previous);
            dir.Delete(true);
        }
        if (failures.Count>0) throw new Exception(string.Join(", ",failures));
        return count;
    }
}
