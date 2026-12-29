using System.Text;
using UnattendLocal.Core;
using UnattendLocal.Desktop;
using UnattendLocal.Localization;

internal static class V169Tests
{
    public static int Run(GeneratorService generator)
    {
        int count = 0;
        void Check(bool ok, string label)
        {
            if (!ok) throw new Exception("V1.69: " + label);
            count++;
        }
        static InstallPlan Fresh()
        {
            var p = InstallPlan.New();
            p.Users[0].Password = "Fixture_169!";
            return p;
        }
        var p = Fresh();
        p.EditionMode = UiText.Source("text.cc706914a2ad");
        p.ImageSelection = UiText.Source("text.9cbbdbe44e5d");
        p.ImageIndex = 8;
        var images = WimCatalog.Parse("""
            <WIM><IMAGE INDEX="8"><NAME>Home</NAME><WINDOWS><EDITIONID>Professional</EDITIONID></WINDOWS></IMAGE>
            <IMAGE INDEX="1"><NAME>Pro</NAME><WINDOWS><EDITIONID>Core</EDITIONID></WINDOWS></IMAGE></WIM>
            """);
        var match = WimCatalog.Match(p, images);
        Check(match == images[0], "select by actual index, not position");
        foreach (var sku in generator.Editions)
        {
            p.EditionId = sku.Id;
            Check(WimCatalog.CompareEdition(p, match) == (sku.Id == "pro" ?
                WimCatalog.EditionResult.Compatible : WimCatalog.EditionResult.Conflict), "known SKU " + sku.Id);
        }
        p.EditionId = "home";
        string original = PlanStore.Serialize(p, true);
        string priorLanguage = UiText.Language;
        try
        {
            foreach (string code in UiText.BuiltInCodes)
            {
                UiText.SetLanguage(code);
                string summary = UiText.Translate(WimCatalog.EditionReview(p, match));
                Check(summary.Contains("Professional") && summary.Contains("Home") && summary.Contains('8') &&
                      !summary.Contains("{0}") && !summary.Contains(generator.GenericInstallationKey("home")), code + " SKU summary");
                string[] picker = SetupLogPreview.DialogFilter.Split('|');
                Check(picker.Length == 10 && picker[1] == SetupLogPreview.FilePatterns && picker[9] == "UserOnce.log" &&
                      picker[8].Contains(UiText.Get("v169.log.once")), code + " log picker");
                Check(SetupLogPreview.Stage("USERONCE.LOG") == UiText.Get("v169.log.once"), code + " stage");
                Check(UiText.Translate(AppRemovalReview.For("RemoveStore", true).Labels).Contains(UiText.Get("v169.apps.extra")), code + " store");
                foreach (string key in new[] { "v169.ex.cloud", "v169.ex.compact", "v169.ex.recent", "v169.ex.frequent", "v169.sleep.title" })
                    Check(SettingsSearchCatalog.Search(UiText.Get(key)).Any(i => i.Title == UiText.Source(key)), code + " search " + key);
            }
        }
        finally { UiText.SetLanguage(priorLanguage); }
        Check(PlanStore.Serialize(p, true) == original, "WIM review is read only");
        foreach (string edition in new[] { "", "ProfessionalX", "CompanyCustom", "ServerStandard" })
            Check(WimCatalog.CompareEdition(p, images[0] with { Edition = edition }) == WimCatalog.EditionResult.Unknown, "unknown edition");
        foreach (string mode in new[] { "安装时输入密钥", "使用 BIOS/UEFI 固件密钥", "指定自己的产品密钥" })
        {
            p.EditionMode = mode;
            Check(WimCatalog.CompareEdition(p, match) == WimCatalog.EditionResult.Unknown, "no inference from key");
        }
        Check(WimCatalog.EditionReview(p, null) == "", "no SKU conclusion for ambiguous image");

        p.UseGeneratedPe = true;
        Check(WimCatalog.EditionReview(p, match) == UiText.Source("v169.wim.pe"), "PE uses index");
        p.UseGeneratedPe = false;
        p.ImageSelection = UiText.Source("text.5965e61aee4c");
        p.ImageName = "Home";
        Check(WimCatalog.Match(p, images)?.Index == 8 && WimCatalog.Match(p, [images[0], images[0] with { Index = 9 }]) == null,
              "use actual names and reject ambiguous names");
        var cleanLog = new SetupLogPreview("0 errors\n0 failures\nOK", false);
        Check(cleanLog.Filter("", true, out int? errors).Length == 0 && errors == 0, "no success verdict for empty matches");
        var folder = Directory.CreateTempSubdirectory("ul169-");
        try
        {
            foreach (string name in new[] { "SPECIALIZE.log", "DefaultUser.log", "FirstLogon.log", "UserOnce.log" })
            {
                string file = Path.Combine(folder.FullName, name);
                const string sample = "step started\nERROR step one\nstep finished\nstep Failed\nSystem.IO.IOException\n错误\n오류";
                File.WriteAllText(file, sample, Encoding.Unicode);
                var preview = SetupLogPreview.Read(file);
                Check(SetupLogPreview.FilePatterns.Split(';').Contains(name, StringComparer.OrdinalIgnoreCase) &&
                      SetupLogPreview.Stage(name).Length != 0, name + " whitelist");
                Check(preview.Filter("step", true, out var n) == "ERROR step one" + Environment.NewLine + "step Failed" && n == 2,
                    name + " keyword AND errors, in order");
                Check(preview.Filter("", true, out n).Length > 0 && n == 5, name + " errors only");
                Check(preview.Filter("", false, out n) == sample && n == null, name + " clear");
            }
        }
        finally { folder.Delete(true); }

        p = Fresh();
        var bytes = generator.Generate(p);
        Check(InstallationReview.ForExport(bytes, p).CopyScope == UiText.Source("v169.copy.off"), "setup off");
        p.UseConfigurationSet = true;
        bytes = generator.Generate(p);
        var imported = XmlPlanImport.Import(Encoding.UTF8.GetString(bytes), generator);
        Check(InstallationReview.ForExport(bytes, p).CopyScope == UiText.Source("v169.copy.setup") &&
              ConfigurationSetReview.CopyWarning(imported) == UiText.Source("v169.copy.setup"), "setup warning after XML import");
        Check(ConfigurationSetReview.CopyWarning(PlanStore.Deserialize(PlanStore.Serialize(p, true))) ==
              UiText.Source("v169.copy.setup"), "setup warning after JSON import");
        var external = Encoding.UTF8.GetBytes($"<unattend xmlns='{XmlMerge.Namespace}'><PEScriptCopy>custom</PEScriptCopy></unattend>");
        Check(InstallationReview.ForExport(external).CopyScope == UiText.Source("v169.copy.external"), "unrecognized external PE");
        p.UseGeneratedPe = true;
        p.Architecture = "amd64";
        p.KeepSensitiveFiles = true;
        p.DiskMode = InstallationSettings.Wipe;
        p.DiskLayout = "UEFI / GPT";
        p.TargetDiskId = 0;
        p.ImageSelection = UiText.Source("text.9cbbdbe44e5d");
        p.ImageIndex = 1;
        p.EditionMode = UiText.Source("text.5056d73b13ec");
        p.BypassHardware = p.BypassTPMCheck = p.BypassSecureBootCheck = p.BypassRAMCheck = false;
        foreach (bool enabled in new[] { true, false })
        {
            p.UseConfigurationSet = enabled;
            p.ConfirmWipeDisk = true;
            Check(InstallationReview.ForExport(generator.Generate(p), p).CopyScope ==
                  UiText.Source(enabled ? "v169.copy.pe" : "v169.copy.peOff"), "PE copy " + enabled);
        }
        var vm = new MainViewModel { Plan = Fresh() };
        vm.Plan.RemovedApps = new(["RemoveStore", "RemoveYourPhone", "RemoveCalculator"]);
        original = PlanStore.Serialize(vm.Plan, true);
        var store = vm.AppRemovalChoices.Single(c => c.Id == "RemoveStore");
        Check(store.ImpactHelp.Contains(UiText.Source("v169.apps.store")) && !store.TooltipDescription.Contains(UiText.Source("v169.apps.store")),
            "impact explanation remains separate from original matching identifiers");
        vm.OnlySelected = true;
        vm.ImpactFilter = "system";
        Check(vm.FilteredAppRemovalChoices.Single().Id == "RemoveStore" && vm.AppRemovalFilterSummary.Contains('2'), "hidden selected");
        vm.ImpactFilter = "all";
        vm.RecoveryFilter = "extra";
        Check(vm.FilteredAppRemovalChoices.Count == 3 && PlanStore.Serialize(vm.Plan, true) == original, "store dependency and no plan edits");
        vm.Plan.RemovedApps.Remove("RemoveStore");
        Check(vm.FilteredAppRemovalChoices.Count == 0, "recovery method recomputed");
        vm.RecoveryFilter = "storeRoute";
        Check(vm.FilteredAppRemovalChoices.Count == 2, "two selected store candidates");
        vm.AppRemovalFilter = "RemoveYourPhone";
        vm.SelectFilteredApps(false);
        Check(vm.Plan.RemovedApps.SequenceEqual(["RemoveCalculator"]), "batch edits visible IDs only");

        p = PlanStore.Deserialize("""{"SchemaVersion":1,"Users":[]}""");
        Check(ExplorerHome.Build(p) == null && Hibernation.Build(p) == null, "legacy JSON defaults");
        p = Fresh();
        var unchanged = Encoding.UTF8.GetString(generator.Generate(p));
        Check(!unchanged.Contains("UL-Hibernation") && !unchanged.Contains("UL-ExplorerHome"), "defaults emit no scripts");
        p.DisableHibernation = true;
        foreach (bool ac in new[] { true, false })
        {
            p.LidAc = ac ? "2" : "keep"; p.LidDc = ac ? "keep" : "2";
            try { generator.Generate(p); throw new Exception("Missing lid conflict"); }
            catch (ConfigurationValidationException ex)
            {
                Check(ex.Field == (ac ? nameof(p.LidAc) : nameof(p.LidDc)), "lid conflict target");
            }
        }
        p.LidAc = p.LidDc = "keep";
        p.PowerHibernateAcMinutes = "0";
        Check(!Hibernation.TimerConflict(p), "adaptive timer");
        p.PowerHibernateDcMinutes = "15";
        Check(Hibernation.TimerConflict(p), "battery timer warning");
        p.ExplorerCompact = p.ExplorerFrequent = "on";
        p.ExplorerRecent = p.ExplorerCloud = "off";
        bytes = generator.Generate(p);
        var xml = Encoding.UTF8.GetString(bytes);
        var doc = XmlMerge.Read(xml);
        string Stage(string name) => doc.SelectSingleNode($"//*[local-name()='File' and contains(@path,'{name}.ps1')]")!.InnerText;
        Check(Stage("Specialize").Contains("UL-Hibernation.ps1") && Stage("UserOnce").Contains("UL-ExplorerHome.ps1"), "correct deployment stages");
        Check(xml.Split("/hibernate off").Length == 2 && !xml.Contains("/hibernate on"), "one disable command");
        string explorer = Stage("UL-ExplorerHome");
        Check(explorer.Contains("HKCU:") && !explorer.Contains("Remove-") &&
              explorer.Contains("'ShowRecent' 0") && explorer.Contains("'ShowFrequent' 1") &&
              explorer.Contains("'UseCompactMode' 1 22000") && explorer.Contains("'ShowCloudFilesInQuickAccess' 0 22621"), "explicit per-user settings");
        Check(InstallationReview.ForExport(bytes, p).Describe().Contains(UiText.Source("v169.sleep.timer")), "export timer warning");
        foreach (var q in new[] { PlanStore.Deserialize(PlanStore.Serialize(p, true)), XmlPlanImport.Import(xml, generator) })
        {
            Check(q.DisableHibernation && q.PowerHibernateDcMinutes == "15" && q.ExplorerRecent == "off" && q.ExplorerCompact == "on" &&
                  q.ExplorerFrequent == "on" && q.ExplorerCloud == "off", "round trip " + (q.ImportedXml == null ? "JSON" : "XML"));
            Check(Encoding.UTF8.GetString(generator.Generate(q)).Split("/hibernate off").Length == 2, "no duplicate on export");
        }
        var modified = XmlPlanImport.Import(xml.Replace("'ShowRecent' 0", "'ShowRecent' 9"), generator);
        Check(modified.ExplorerRecent == "keep", "unknown script does not become owned");
        Check(!InstallationReview.ForExport(bytes, p).Preferences.Contains(UiText.Source("v169.sleep.review")), "one owned command");
        var custom = Fresh();
        custom.DisableHibernation = true;
        custom.DisableFastStartup = true;
        custom.Scripts.Add(new ScriptEntry { Content = "powercfg.exe /h on" });
        var combined = generator.Generate(custom);
        Check(InstallationReview.ForExport(combined, custom).Preferences.Contains(UiText.Source("v169.sleep.review")) &&
              Encoding.UTF8.GetString(combined).Contains("powercfg.exe /h on"), "preserve and review conflicting command");
        var restored = XmlPlanImport.Import(xml, generator);
        restored.DisableHibernation = false;
        restored.ExplorerCompact = restored.ExplorerRecent = restored.ExplorerFrequent = restored.ExplorerCloud = "keep";
        string cleared = Encoding.UTF8.GetString(generator.Generate(restored));
        Check(!cleared.Contains("/hibernate") && !cleared.Contains("UL-ExplorerHome") && !cleared.Contains("UL-Hibernation"),
            "remove only the owned commands without forcing the reverse");
        var singles = Fresh();
        foreach (string compact in new[] { "keep", "on", "off" })
        foreach (string recent in new[] { "keep", "on", "off" })
        foreach (string frequent in new[] { "keep", "on", "off" })
        foreach (string cloud in new[] { "keep", "on", "off" })
        {
            singles.ExplorerCompact = compact;
            singles.ExplorerRecent = recent;
            singles.ExplorerFrequent = frequent;
            singles.ExplorerCloud = cloud;
            string script = ExplorerHome.Build(singles) ?? "";
            bool Option(string name, string choice) => choice == "keep" ? !script.Contains("Set-ExplorerPreference '" + name + "'")
                : script.Contains($"Set-ExplorerPreference '{name}' {(choice == "on" ? 1 : 0)} ");
            Check(Option("UseCompactMode", compact) && Option("ShowRecent", recent) && Option("ShowFrequent", frequent) &&
                  Option("ShowCloudFilesInQuickAccess", cloud), "independent Explorer settings");
        }
        p.ExplorerCloud = "unexpected";
        try { generator.Generate(p); throw new Exception("Missing invalid option rejection"); }
        catch (ConfigurationValidationException ex) { Check(ex.Field == nameof(p.ExplorerCloud), "invalid Explorer option"); }
        return count + TaskbarPreferenceTests.Run(generator);
    }
}
