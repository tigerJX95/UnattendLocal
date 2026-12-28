using System.Globalization;
using System.Text.Json;
using UnattendLocal.Core;
using UnattendLocal.Desktop;
using UnattendLocal.Localization;

internal static class DisplayPreferenceTests
{
    public static int Run(GeneratorService generator)
    {
        int count = 0;
        void Check(bool condition, string detail)
        {
            if (!condition) throw new Exception("Display preferences: " + detail);
            count++;
        }
        const string auto = DisplayLanguage.SystemDefault;
        var initialLanguage = UiText.Language;
        var initialPreference = UiText.LanguagePreference;
        var initialCulture = CultureInfo.CurrentCulture;
        var originalUi = CultureInfo.CurrentUICulture;
        var originalDefault = CultureInfo.DefaultThreadCurrentUICulture;
        var directory = Directory.CreateTempSubdirectory("ul-display-");
        var path = Path.Combine(directory.FullName, "ui-preferences.json");
        try
        {
            Check(UiPreferences.LoadState(path) == new UiDisplayPreferences("System", "System") && !File.Exists(path),
                "fresh install follows both defaults without writing to disk");
            foreach (string invalid in new[] { "{broken", "[]", "{}", "{\"language\":0,\"theme\":false}", new string('x', 4097) })
            {
                File.WriteAllText(path, invalid);
                Check(UiPreferences.LoadState(path) == new UiDisplayPreferences(), "safe defaults");
            }
            foreach (string theme in new[] { "Light", "Dark", UiPreferences.SystemTheme })
            foreach (string lang in UiText.BuiltInCodes.Append(auto))
            {
                File.WriteAllText(path, JsonSerializer.Serialize(new { theme, language = lang }));
                Check(UiPreferences.LoadState(path) == new UiDisplayPreferences(theme, lang), theme + "/" + lang);
                Check(UiPreferences.SaveLanguage(auto, path) && UiPreferences.Load(path) == theme, "preserve theme");
                Check(UiPreferences.SaveLanguage(lang, path) && UiPreferences.Save(UiPreferences.SystemTheme, path)
                    && UiPreferences.LoadLanguage(path) == lang, "preserve language");
            }
            File.WriteAllText(path, """{"theme":"Dark","language":"../../bad"}""");
            Check(UiPreferences.LoadState(path) == new UiDisplayPreferences("Dark", auto), "unknown pack");
            File.WriteAllText(path, """{"theme":"Bogus","language":"ko-KR"}""");
            Check(UiPreferences.LoadState(path) == new UiDisplayPreferences("System", "ko-KR"), "invalid theme only");
            File.WriteAllText(path, """{"language":"zh-CN"}""");
            Check(UiPreferences.LoadState(path) == new UiDisplayPreferences("System", "zh-CN"), "keep explicit legacy Chinese");
            Check(!UiText.IsSupported(auto) && !UiPreferences.SaveLanguage("system", path), "automatic is not a pack");

            foreach (bool light in new[] { true, false })
            {
                Check(UiPreferences.ResolveTheme("System", light) == (light ? "Light" : "Dark"), "application mode");
                foreach (string fixedTheme in new[] { "Light", "Dark" })
                    Check(UiPreferences.ResolveTheme(fixedTheme, light) == fixedTheme, "manual theme wins");
            }
            foreach (var (os, expected) in new (string?, string)[] {
                ("zh-SG", "zh-CN"), ("zh-Hans", "zh-CN"), ("zh-Hans-HK", "zh-CN"), ("zh-Hant-CN", "zh-Hant"),
                ("ZH-tw", "zh-Hant"), ("zh-HK", "zh-Hant"), ("zh-MO", "zh-Hant"), ("zh-Hant", "zh-Hant"),
                ("en-GB", "en-US"), ("en", "en-US"), ("ko", "ko-KR"), ("ja", "ja-JP"), ("id", "id-ID"),
                ("zz-ZZ", "en-US"), (null, "en-US"), ("", "en-US") })
            {
                Check(DisplayLanguage.Resolve(auto, os) == expected, "match " + os);
                Check(DisplayLanguage.Resolve("ja-JP", os) == "ja-JP", "manual language wins");
            }

            var plan = InstallPlan.New();
            plan.Users[0].Password = "Dummy-Only123!";
            plan.ImageLanguage = "en-US";
            plan.InteractiveLanguage = false;
            string json = PlanStore.Serialize(plan, true);
            var baseline = generator.Generate(plan);
            static string IgnoreLayout(string value) => string.Concat(value.Where(ch => !char.IsWhiteSpace(ch)));
            foreach (string code in UiText.BuiltInCodes)
            {
                var pack = UiText.ResourcesFor(code);
                Check(pack.Keys.ToHashSet().SetEquals(UiText.SourceResources.Keys), code + " embedded keys");
                UiText.SetLanguagePreference(auto, code);
                Check(UiText.LanguagePreference == auto && UiText.Language == code &&
                    CultureInfo.CurrentUICulture.Name == code, code + " automatic resolution");
                UiText.SetLanguagePreference(code, code);
                Check(UiText.LanguagePreference == code, "same effective language can be pinned");
                UiText.SetLanguagePreference(auto, code);
                Check(UiText.LanguagePreference == auto && UiText.Language == code, "restore automatic with same language");
                foreach (var entry in pack)
                {
                    Check(UiText.IsValidEntry(entry.Key, entry.Value), code + " " + entry.Key);
                    Check(IgnoreLayout(UiText.Get(entry.Key)) == IgnoreLayout(entry.Value), code + " rendered " + entry.Key);
                }
                // Exercise both rendered help and the validator used for imported language packs.
                foreach (var (key, token, broken) in new[]
                {
                    ("text.85dea54e4351", "DISM /Get-ImageInfo", "DISM / Get-ImageInfo"),
                    ("text.85dea54e4351", "WIM", ""),
                    ("text.75629fb37adc", @"DISM /Get-ImageInfo /ImageFile:""D:\sources\install.wim""", "DISM /Get-ImageInfo / ImageFile:"),
                    ("text.4f318d67142c", @"setup.exe /Unattend:D:\notautounattend.xml", "setup.exe/Unattend:"),
                    ("text.66cbc0734496", "setup.exe /Unattend:", "setup.exe/Unattend:"),
                    ("text.8072410d481b", "/Compact", "/ Compact"),
                    ("v132.integrity.help", "/CheckIntegrity /Verify", "/CheckIntegrity / Verify")
                })
                {
                    Check(UiText.Get(key).Contains(token, StringComparison.Ordinal) &&
                        !UiText.IsValidEntry(key, pack[key].Replace(token, broken, StringComparison.Ordinal)),
                        code + " protected deployment help " + key + " " + token);
                }
                var names = UiText.BuiltInLanguages.Select(x => x.MenuLabel()).Append(UiText.Get("appearance.system")).ToArray();
                Check(names.Distinct(StringComparer.OrdinalIgnoreCase).Count() == names.Length, "distinct menu entries " + code);
                Check(UiText.BuiltInLanguages.All(x => pack["language.menu." + x.Code] == x.MenuLabel()), "localized menu " + code);
                Check(ReferenceEquals(CultureInfo.CurrentCulture, initialCulture), "numeric settings " + code);
                Check(PlanStore.Serialize(plan, true) == json && generator.Generate(plan).SequenceEqual(baseline),
                    "unchanged plan and XML " + code);
            }
            foreach (string host in UiText.BuiltInCodes)
            {
                CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo(host);
                foreach (string display in UiText.BuiltInCodes)
                {
                    UiText.SetLanguagePreference(auto, display);
                    Check(UiText.Language == display && CultureInfo.CurrentCulture.Name == host, host + "/" + display);
                    Check(PlanStore.Serialize(plan, true) == json && generator.Generate(plan).SequenceEqual(baseline),
                        "generated output " + host + "/" + display);
                }
            }
            Console.WriteLine($"Verified {UiText.BuiltInLanguages.Count} embedded languages and all UI/format pairs.");
            return count;
        }
        finally
        {
            CultureInfo.CurrentCulture = initialCulture;
            UiText.SetLanguagePreference(initialPreference, initialLanguage);
            CultureInfo.CurrentUICulture = originalUi;
            CultureInfo.DefaultThreadCurrentUICulture = originalDefault;
            directory.Delete(true);
        }
    }
}
