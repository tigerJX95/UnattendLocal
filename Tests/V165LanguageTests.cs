using System.Text;
using System.Text.Json;
using System.Xml;
using UnattendLocal.Core;
using UnattendLocal.Desktop;
using UnattendLocal.Localization;

internal static class V165LanguageTests
{
    // These identifiers, command snippets and package names are copied by
    // users from help text and must not be translated as ordinary prose.
    private static readonly string[] Verbatim =
    [
        "specialize", "windowsPE", "generalize", "offlineServicing",
        "auditSystem", "auditUser", "oobeSystem", "netsh wlan export profile key=clear",
        "fsutil.exe behavior set disableLastAccess 1", "sources\\sxs", "Disable-ComputerRestore", "DisableWpbtExecution",
        "DisableStartupSound", "DriverPaths", "Set-AppLockerPolicy", "installerPath",
        "expectedSha256", "silentArguments", "Shift", "PersistentStore",
        "-WindowStyle Hidden", "Administrator", "Hidden", "System",
        "[REDACTED]", "Read-Host", "UnattendLocal", "$OEM$",
    ];

    private static string WithoutLayout(string value) =>
        string.Concat(value.Where(ch => !char.IsWhiteSpace(ch)));

    public static int Run(GeneratorService generator)
    {
        int count = 0;
        void Check(bool ok, string name)
        {
            if (!ok) throw new Exception("V1.65 localization: " + name);
            count++;
        }
        var folder = Directory.CreateTempSubdirectory();
        var previous = UiText.Language;
        var manifest = UiText.Languages.ToArray();
        string path = Path.Combine(folder.FullName, "pack.json");
        try
        {
            File.WriteAllText(path, JsonSerializer.Serialize(manifest.Where(x => x.Code is "zh-CN" or "zh-Hant" or "en-US")));
            Check(UiText.LoadLanguageManifest(path, out _) && UiText.Languages.Count >= 6 && UiText.IsSupported("id-ID"), "older external manifest retains built-in languages");
            UiText.SetLanguage("zh-CN");
            var model = new MainViewModel();
            const string secret = "OnlyForRegression!123";
            model.Plan.Users[0].Password = secret;
            byte[] bytes = generator.Generate(model.Plan);
            model.ShowXmlPreview(bytes);
            foreach (var (code, nativeName, pack) in new[] {
                ("ja-JP", "日本語", UiText.JapaneseResources),
                ("ko-KR", "한국어", UiText.KoreanResources),
                ("id-ID", "Bahasa Indonesia", UiText.IndonesianResources) })
            {
                Check(UiText.Languages.Any(x => x.Code == code && x.Name == nativeName), code + " native language name");
                UiText.SetLanguage(code);
                Check(UiText.Language == code && pack.Count == UiText.SourceResources.Count, code + " selected");
                foreach (var (key, source) in UiText.SourceResources)
                {
                    Check(pack.TryGetValue(key, out var value) && UiText.IsValidEntry(key, value)
                        && WithoutLayout(UiText.Get(key)) == WithoutLayout(value), code + " " + key);
                    foreach (string token in Verbatim)
                        if (source.Contains(token, StringComparison.Ordinal))
                            Check(pack[key].Contains(token, StringComparison.Ordinal), code + " " + key + " " + token);
                    const string prefix = "匹配项：";
                    int pos = source.IndexOf(prefix, StringComparison.Ordinal);
                    if (pos < 0) continue;
                    foreach (string id in source[(pos + prefix.Length)..].Trim().TrimEnd('。').Split('；'))
                        Check(pack[key].Contains(id, StringComparison.Ordinal), code + " package identifier " + id);
                }
                string prefs = Path.Combine(folder.FullName, code + ".json");
                Check(UiPreferences.SaveLanguage(code, prefs) && UiPreferences.LoadLanguage(prefs) == code, code + " preference");
                Check(UiText.Translate(UiText.DescribeError(new XmlException("private path"))) == pack["diagnostic.xml.syntax"], code + " XML error");
                Check(UiText.Translate(UiText.DescribeError(new JsonException("private path"))) == pack["diagnostic.json.syntax"], code + " JSON error");
                var msg = UiText.Translate(UiText.DescribeError(new XmlException("private path", null, 17, 32)));
                Check(msg.Contains("17") && msg.Contains("32") && !msg.Contains("private path"), code + " safe XML error location");
                foreach (var key in new[] { "storage.master", "v159.firstLogonAnimation" })
                    Check(SettingsSearchCatalog.Search(pack[key], 6).Any(item => item.Title == UiText.Source(key)), code + " search " + key);
                model.RefreshPreviewLanguage();
                string preview = model.Preview;
                Check(preview.Contains(pack["text.991932c052b6"].TrimEnd()) && preview.Contains(pack["text.a87e466de86e"])
                    && !preview.Contains(secret), code + " redacted preview");
                UiText.SetLanguage(code == "ja-JP" ? "ko-KR" : "ja-JP");
                var imported = XmlPlanImport.Import(preview[preview.IndexOf("<unattend", StringComparison.Ordinal)..], generator);
                Check(imported.ImportedXml!.Blockers.Contains(UiText.Source("import.credentials.local")), code + " cross-language password marker");
                UiText.SetLanguage(code);
                Check(bytes.SequenceEqual(generator.Generate(model.Plan)), code + " language switch does not change installation XML");
                File.WriteAllText(path, JsonSerializer.Serialize(new Dictionary<string,string> { ["text.a87e466de86e"] = "[X<&>]" }));
                Check(UiText.LoadExternalPack(code, path, out _) && UiText.Get("storage.master") == pack["storage.master"], code + " partial override");
                Check(model.Preview.Contains("[X&lt;&amp;&gt;]") && !model.Preview.Contains(secret), code + " preview escapes XML label");
                File.WriteAllText(path, "{}");
                Check(UiText.LoadExternalPack(code, path, out _) && model.Preview == preview, code + " clear override");
            }
            CheckLanguageMenu(Check);
            CheckEditions(generator, Check);
            var old = QuickPresets.Create(QuickPresets.LocalAccount);
            old.Users[0].Password = secret;
            old.Users[0].AllowEmptyPassword = false;
            old.ComputerNameMode = ComputerNamingSettings.Script;
            foreach (string version in new[] { "V164", "V165" })
            {
                using var resource = typeof(GeneratorService).Assembly.GetManifestResourceStream(
                    $"UnattendLocal.Core.Resources.ComputerNamePrompt{version}.ps1")!;
                using var reader = new StreamReader(resource);
                old.ComputerNameScript = reader.ReadToEnd();
                foreach (byte[] xml in new[] { generator.Generate(old), generator.GenerateStandalone(old) })
                {
                    var imported = XmlPlanImport.Import(Encoding.UTF8.GetString(xml), generator);
                    Check(imported.ComputerNameMode == ComputerNamingSettings.Prompt &&
                        imported.ComputerNameScript == "", version + " prompt import");
                }
            }
        }
        finally
        {
            File.WriteAllText(path, JsonSerializer.Serialize(manifest));
            UiText.LoadLanguageManifest(path, out _);
            UiText.SetLanguage(previous);
            folder.Delete(true);
        }
        return count;
    }

    private static void CheckLanguageMenu(Action<bool,string> check)
    {
        var expected = new Dictionary<string,string[]>
        {
            ["zh-CN"] = ["简体中文", "繁体中文", "英语", "日语", "韩国语", "印度尼西亚语"],
            ["zh-Hant"] = ["簡體中文", "繁體中文", "英語", "日語", "韓國語", "印尼語"],
            ["en-US"] = ["Simplified Chinese", "Traditional Chinese", "English", "Japanese", "Korean", "Indonesian"],
            ["ja-JP"] = ["中国語（簡体字）", "中国語（繁体字）", "英語", "日本語", "韓国語", "インドネシア語"],
            ["ko-KR"] = ["중국어(간체)", "중국어(번체)", "영어", "일본어", "한국어", "인도네시아어"],
            ["id-ID"] = ["Tionghoa Sederhana", "Tionghoa Tradisional", "Inggris", "Jepang", "Korea", "Bahasa Indonesia"]
        };
        string[] codes = ["zh-CN", "zh-Hant", "en-US", "ja-JP", "ko-KR", "id-ID"];
        foreach (string ui in codes)
        {
            UiText.SetLanguage(ui);
            for (int i = 0; i < codes.Length; i++)
            {
                var language = UiText.Languages.Single(x => x.Code == codes[i]);
                check(language.MenuLabel() == expected[ui][i], ui + " menu label " + codes[i]);
            }
            check(new UiText.UiLanguage("fr-FR", "Français").MenuLabel() == "Français", ui + " third-party label fallback");
        }
    }

    private static void CheckEditions(GeneratorService generator, Action<bool,string> check)
    {
        var vm = new MainViewModel();
        vm.Plan.Users[0].Password = "OnlyForRegression!123";
        var rows = vm.Editions;
        check(ReferenceEquals(rows, vm.Editions) && rows.Count == 13, "stable SKU catalog");
        check(vm.SelectedEdition?.Id == "pro" && vm.SelectedEditionKey == generator.GenericInstallationKey("pro"),
            "recommended plan displays its default Pro selection");
        foreach (var row in rows)
        {
            vm.SelectedEdition = row;
            check(vm.Plan.EditionId == row.Id && ReferenceEquals(row, vm.SelectedEdition), "select SKU " + row.Id);
            var xml = new XmlDocument();
            xml.LoadXml(Encoding.UTF8.GetString(generator.GenerateStandalone(vm.Plan)));
            var ns = new XmlNamespaceManager(xml.NameTable);
            ns.AddNamespace("u", XmlMerge.Namespace);
            var key = xml.SelectSingleNode("//u:UserData/u:ProductKey/u:Key", ns)?.InnerText;
            check(key == generator.GenericInstallationKey(row.Id) && key == vm.SelectedEditionKey, "SKU key export " + row.Id);
            vm.Plan.EditionId = row.Id.ToUpperInvariant();
            check(ReferenceEquals(row, vm.SelectedEdition) && vm.SelectedEditionKey == key, "case-insensitive SKU " + row.Id);
            foreach (string lang in new[] { "zh-CN", "zh-Hant", "en-US", "ja-JP", "ko-KR", "id-ID" })
            {
                UiText.SetLanguage(lang);
                check(!string.IsNullOrWhiteSpace(UiText.Translate(vm.SelectedEdition?.Label)) &&
                    vm.SelectedEditionKey == key && vm.Plan.EditionId == row.Id.ToUpperInvariant(), lang + " SKU " + row.Id);
            }
        }
        var saved = InstallPlan.New();
        saved.EditionId = "Pro";
        saved.Users[0].Password = "OnlyForRegression!123";
        vm.Plan = saved;
        var pro = rows.Single(entry => entry.Id == "pro");
        check(ReferenceEquals(vm.SelectedEdition, pro) && saved.EditionId == "Pro", "mixed-case plan preserved");
        check(SearchSetting.Snapshot(saved, generator).Single(x => x.Target == "SettingAnchor043").CurrentValue == pro.Label,
            "SKU in search matches selector");
        vm.Plan.EditionMode = UiText.Source("text.5056d73b13ec");
        check(vm.SelectedEditionKey == "" && saved.EditionId == "Pro", "inactive SKU key hidden, draft retained");
        vm.Plan.EditionMode = UiText.Source("text.cc706914a2ad");
        check(vm.SelectedEditionKey == generator.GenericInstallationKey("pro"), "restore draft SKU key");
        foreach (string id in new[] { "unknown", "", " " })
        {
            vm.Plan.EditionId = id;
            check(vm.SelectedEdition == null && vm.SelectedEditionKey == "", "unknown or empty SKU has no key");
            try { generator.Generate(vm.Plan); check(false, "invalid SKU must prevent export"); }
            catch (ConfigurationValidationException e)
            {
                check(ConfigurationErrorLocation.FromException(e)?.Setting.Target == "SettingAnchor043" &&
                    e.Message == UiText.Source("text.26bd7a690ba8"), "SKU error targets picker");
            }
        }
        vm.Plan = InstallPlan.NewCustom();
        check(vm.SelectedEdition == null && vm.SelectedEditionKey == "" && vm.Plan.EditionId == "", "blank custom plan");
        vm.SelectedEdition = pro;
        vm.SelectedEdition = null;
        check(vm.Plan.EditionId == "" && vm.SelectedEditionKey == "", "clearing SKU clears key");
    }
}
