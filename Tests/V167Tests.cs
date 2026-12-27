using System.Text;
using System.Text.RegularExpressions;
using System.Xml;
using UnattendLocal.Core;
using UnattendLocal.Localization;

internal static class V167Tests
{
    public static int Run(GeneratorService generator)
    {
        int count = 0;
        void Check(bool test, string message)
        {
            if (!test) throw new Exception("V1.67: " + message);
            count++;
        }
        void Error(Action action, string key, string? field = null)
        {
            try { action(); }
            catch (ArgumentException error)
            {
                Check(UiText.Translate(UiText.DescribeError(error)) == UiText.Get(key), UiText.Language + " " + key);
                if (field != null) Check((error as ConfigurationValidationException)?.Field == field, field);
                return;
            }
            throw new Exception("Expected error " + key);
        }
        var original = UiText.Language;
        try
        {
            foreach (string code in new[] { "zh-CN", "zh-Hant", "en-US", "ja-JP", "ko-KR", "id-ID" })
            {
                UiText.SetLanguage(code);
                string example = Regex.Match(UiText.Get("text.1d216a991195"), @"[0-9A-Fa-f]{2}(?:-[0-9A-Fa-f]{2})+").Value;
                Check(StaticIPv4Settings.Mac(example) == StaticIPv4Settings.Mac("020000000010"), code + " MAC");
                foreach (string ext in new[] { ".ps1", ".cmd", ".reg", ".vbs" })
                {
                    var pair = UiText.Translate(UiText.Format("message.c12ca29aaaf7", ext, ext)).Split('|');
                    Check(pair.Length == 2 && pair[0].Contains("*" + ext) && pair[1] == "*" + ext, code + ext);
                }
                var p = new InstallPlan { AccountLockoutMode = "?" };
                Error(() => AccountLockoutPolicy.Build(p), "text.a53f372a4ed3", nameof(p.AccountLockoutMode));
                p.AccountLockoutMode = AccountLockoutPolicy.Custom;
                p.LockoutThreshold = 1000;
                Error(() => AccountLockoutPolicy.Build(p), "text.dd3fc2512015", nameof(p.LockoutThreshold));
                p.LockoutThreshold = 10;
                p.LockoutResetMinutes = 0;
                Error(() => AccountLockoutPolicy.Build(p), "text.991931b30f66", nameof(p.LockoutResetMinutes));
                p.LockoutResetMinutes = 11;
                p.LockoutDurationMinutes = 100000;
                Error(() => AccountLockoutPolicy.Build(p), "text.0fcfa052c65f", nameof(p.LockoutDurationMinutes));
                p.LockoutDurationMinutes = 10;
                Error(() => AccountLockoutPolicy.Build(p), "text.f332e8b5c672", nameof(p.LockoutResetMinutes));
                p.StickyKeysMode = "?";
                Error(() => StickyKeySettings.Build(p), "text.3ddacc7dfad5");
                Check(!UiText.DescribeError(new ArgumentException("private-draft")).Contains("private-draft"), "safe error");
                var xml = new XmlDocument { XmlResolver = null };
                xml.LoadXml(AdditionalXmlSettings.LocalizedExample());
                Check(xml.SelectSingleNode("//SupportProvider")!.InnerText == UiText.Get("v167.provider") &&
                    xml.SelectSingleNode("//SupportURL")!.InnerText == "https://example.com/support", "OEM example");
                Check(UiText.Translate(UiText.Format("v167.presetTitle", QuickPresets.Minimal)) ==
                    string.Format(UiText.Get("v167.presetTitle"), UiText.Translate(QuickPresets.Minimal)), "preset title");
                var sep = code is "id-ID" or "en-US" or "ko-KR" ? ", " : "、";
                Check(UiText.Translate(UiText.Join("、", new[] { "x1", "x2" })) == "x1" + sep + "x2", code + " list");
            }
        }
        finally { UiText.SetLanguage(original); }

        const string json = """{"SchemaVersion":1,"ImageName":"教育版 한국어 日本語"}""";
        int size = Encoding.UTF8.GetByteCount(json);
        Check(PlanStore.Deserialize(PlanFileImport.CheckSerializedSize(json, size)).ImageName == "教育版 한국어 日本語", "UTF-8 exact limit");
        var folder = Directory.CreateTempSubdirectory("ul-v167-");
        try
        {
            var target = Path.Combine(folder.FullName, "plan.json");
            File.WriteAllText(target, "previous");
            Error(() => AtomicFile.WriteAllText(target, PlanFileImport.CheckSerializedSize(json, size - 1),
                new UTF8Encoding(false)), "v167.planTooLarge");
            Check(File.ReadAllText(target) == "previous" && folder.GetFiles().Length == 1, "unchanged on failed save");
            var encoded = PlanStore.SerializeForFile(PlanStore.Deserialize(json), true);
            Check(encoded.Contains("\\u") && PlanFileImport.CheckSerializedSize(encoded, Encoding.UTF8.GetByteCount(encoded)) == encoded,
                "serialized, escaped text");
        }
        finally { folder.Delete(true); }

        bool Warn(string group, bool automatic, bool command, string domain = "")
        {
            var user = $"<UserAccounts><LocalAccounts><LocalAccount><Name>fixture123</Name><Group>{group}</Group></LocalAccount></LocalAccounts></UserAccounts>";
            var logon = automatic ? $"<AutoLogon><Enabled>true</Enabled><LogonCount>1</LogonCount><Username>fixture123</Username>{domain}</AutoLogon>" : "";
            var first = command ? "<FirstLogonCommands><SynchronousCommand><CommandLine>fixture123</CommandLine></SynchronousCommand></FirstLogonCommands>" : "";
            var doc = XmlMerge.Read($"<unattend xmlns='{XmlMerge.Namespace}'><settings pass='oobeSystem'><component name='Microsoft-Windows-Shell-Setup'>{user}{logon}{first}</component></settings></unattend>");
            var old = doc.OuterXml;
            var summary = DeploymentPhaseReview.Describe(doc, false);
            Check(old == doc.OuterXml && !summary.Contains("fixture123"), "review is read only");
            return summary.Contains(UiText.Source("v167.adminHint"));
        }
        Check(!Warn("Administrators", true, true) && Warn("Users", true, true) && Warn("Administrators", false, true)
            && !Warn("Users", false, false) && Warn("Administrators", true, true, "<Domain>example</Domain>"), "first logon permissions");

        const string sample = """
        <WIM><IMAGE INDEX="1"><NAME>Education</NAME><WINDOWS><ARCH>12</ARCH><EDITIONID>Education</EDITIONID></WINDOWS></IMAGE>
        <IMAGE INDEX="2"><NAME>Pro</NAME><WINDOWS><ARCH>9</ARCH><EDITIONID>Professional</EDITIONID><LANGUAGES><LANGUAGE>en-US</LANGUAGE></LANGUAGES></WINDOWS></IMAGE></WIM>
        """;
        var images = WimCatalog.Parse(sample);
        var plan = QuickPresets.Create(QuickPresets.Minimal);
        plan.ImageSelection = UiText.Source("text.9cbbdbe44e5d");
        plan.ImageIndex = 2;
        plan.Architecture = "arm64";
        plan.InteractiveLanguage = false;
        plan.ImageLanguage = "zh-CN";
        string before = PlanStore.Serialize(plan, true);
        string result = WimCatalog.Review(plan, images);
        Check(images[0].Edition == "Education" && images[1].Edition == "Professional" && images[1].Architecture == "amd64"
            && result.Contains(UiText.Source("v167.wimLanguage")) && result.Contains(UiText.Source("v167.wimArch")), "custom indexes");
        Check(PlanStore.Serialize(plan, true) == before, "inspection must not change plan");
        plan.ImageIndex = 99;
        Check(WimCatalog.Review(plan, images) == UiText.Source("v167.wimMissing"), "absent index");
        plan.ImageSelection = UiText.Source("text.5965e61aee4c");
        plan.ImageName = "education";
        Check(WimCatalog.Review(plan, images) == UiText.Format("v167.wimFound", "1"), "match by name");
        Check(WimCatalog.Review(plan, WimCatalog.Parse(sample.Replace(">Pro<", ">Education<"))) == UiText.Source("v167.wimMissing"), "ambiguous name");
        foreach (var bad in new[] { "<WIM/>", "<!DOCTYPE WIM><WIM/>", sample.Replace("INDEX=\"2\"", "INDEX=\"1\""), "<WIM><IMAGE INDEX='-1'/></WIM>" })
        {
            try { WimCatalog.Parse(bad); throw new Exception("Invalid WIM accepted"); }
            catch (Exception ex) when (ex is InvalidDataException or XmlException) { count++; }
        }

        plan = QuickPresets.Create(QuickPresets.Minimal);
        Check(LidActions.BuildScript(plan) == null && ShellSettings.PinsOnce(plan) == null, "opt-in defaults");
        var options = new[] { "keep", "0", "1", "2", "3" };
        foreach (var ac in options)
        foreach (var dc in options)
        {
            plan.LidAc = ac; plan.LidDc = dc;
            if (LidActions.BuildScript(plan) is not { } script) continue;
            var copy = new InstallPlan();
            Check(script.Contains("/setacvalueindex") == (ac != "keep") && script.Contains("/setdcvalueindex") == (dc != "keep")
                && script.Contains("PNP0C0D") && !script.Contains("/hibernate") && LidActions.TryImport(copy, script)
                && copy.LidAc == ac && copy.LidDc == dc && !LidActions.TryImport(copy, script + "\n# modified"), "lid AC/DC " + ac + dc);
        }
        plan.LidAc = "4";
        Error(() => LidActions.BuildScript(plan), "v167.lidInvalid", nameof(plan.LidAc));
        plan.LidAc = "0"; plan.LidDc = "1";
        plan.StartPinsMode = ShellSettings.CustomJson;
        plan.StartPinsJson = """{"pinnedList":[],"applyOnce":"false"}""";
        var draft = plan.StartPinsJson;
        ShellSettings.SetPinsOnce(plan, true);
        Check(ShellSettings.PinsOnce(plan) == null && plan.StartPinsJson == draft, "incomplete JSON unchanged");
        const string formatted = """{ "pinnedList" : [], "extra":{"applyOnce":false}, "note":"日本語", "applyOnce":false }""";
        plan.StartPinsJson = formatted;
        ShellSettings.SetPinsOnce(plan, true);
        Check(plan.StartPinsJson == formatted.Replace("false }","true }"), "preserve formatting and nested properties");
        ShellSettings.SetPinsOnce(plan, false);
        Check(plan.StartPinsJson == formatted, "toggle restores original bytes");
        plan.StartPinsJson = """{"pinnedList":[{"desktopAppId":"Example"}],"extra":12}""";
        ShellSettings.SetPinsOnce(plan, true);
        Check(ShellSettings.PinsOnce(plan) == true && plan.StartPinsJson.Contains("\"extra\":12"), "preserve custom JSON");
        InstallPlan RoundTrip(InstallPlan p) => XmlPlanImport.Import(Encoding.UTF8.GetString(generator.Generate(p)), generator);
        var imported = RoundTrip(plan);
        Check(imported.ImportedXml!.Blockers.Length == 0 && imported.LidAc == "0" && imported.LidDc == "1"
            && ShellSettings.PinsOnce(imported) == true, "XML round trip");
        ShellSettings.SetPinsOnce(imported, false);
        imported.LidAc = "keep";
        var edited = RoundTrip(imported);
        Check(ShellSettings.PinsOnce(edited) == false && edited.LidAc == "keep" && edited.LidDc == "1", "XML edit");
        draft = plan.StartPinsJson;
        plan.StartPinsMode = UiText.Source("text.3b7c66281c7d");
        ShellSettings.SetPinsOnce(plan, true);
        Check(plan.StartPinsJson == draft && RoundTrip(plan).StartPinsEmptyOnce &&
            PlanStore.Deserialize(PlanStore.Serialize(plan, false)).StartPinsEmptyOnce, "empty mode independent of custom draft");
        return count + WimInspectionTests.Run();
    }
}
