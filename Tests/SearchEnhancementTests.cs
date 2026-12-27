using UnattendLocal.Core;
using UnattendLocal.Desktop;
using UnattendLocal.Localization;

static class SearchEnhancementTests
{
    public static int Run(GeneratorService g)
    {
        int count = 0;
        void Check(bool ok, string message)
        {
            if (!ok) throw new Exception("Settings search: " + message);
            count++;
        }

        var plan = InstallPlan.New();
        var initial = new SettingsSearchSession(plan, g);
        initial.Request("", null, changedOnly: true);
        initial.Refresh();
        Check(initial.Results.Count == 0 && initial.Selected == null, "new plan is the baseline");
        initial.Request("", null, configuredOnly: true);
        initial.Refresh();
        Check(initial.Results.Count != 0 && initial.Results.All(s => s.IsConfigured && s.HasValue && !s.IsChanged),
            "configured defaults are distinct from changed values");

        const string secret = "Secret-DoNotIndex-7396";
        plan.TurnOffSystemSounds = true;
        plan.DisableStartupSound = true;
        plan.SetInitialVolume = true;
        plan.InitialVolume = 0;
        plan.MuteAtFirstLogon = true;
        plan.ClipboardHistoryPolicy = ClipboardPolicies.Block;
        plan.ClipboardSyncPolicy = ClipboardPolicies.Allow;
        plan.PowerDisplayAcMinutes = "0";
        plan.DisableFirstLogonAnimation = true;
        plan.UseCustomPageFile = true;
        plan.PageFileInitialMiB = 768;
        plan.UseActivationKey = true;
        plan.ActivationProductKey = secret;
        plan.WifiMode = WifiSettings.Wpa2;
        plan.WifiPassword = secret;
        plan.Ssid = secret;
        plan.Users[0].Password = secret;
        plan.Scripts.Add(new ScriptEntry { Content = secret });
        plan.XmlComponents.Add(new XmlComponentEntry { Content = secret });
        plan.StaticIPv6Address = secret; // deliberately dormant
        string app = AppRemovalSettings.Items.First(i => !plan.RemovedApps.Contains(i.Id)).Id;
        plan.RemovedApps.Add(app);

        var session = new SettingsSearchSession(plan, g);
        session.Request("", null);
        session.Refresh();
        var rows = session.Results;
        SettingSearchResult Row(string target) => rows.Single(r => r.Target == target);
        Check(rows.Count == SettingsSearchCatalog.All.Count && rows.All(r => !r.ToString().Contains(secret)),
            "no password, key, account, network, script or XML content is exposed");
        Check(Row("SettingAnchor047").CurrentValue == UiText.Source("v163.search.set") &&
            Row("WifiPassword").CurrentValue == UiText.Source("v163.search.set"), "credentials show only presence");
        Check(Row("LocalUsersList").IsChanged && Row("SettingAnchor231").IsConfigured &&
            Row("AdditionalXmlSection") is { IsChanged: true, IsConfigured: false }, "collections detect edits, including same-size changes");
        Check(Row("StaticIPv6AddressEditor") is { IsChanged: true, IsConfigured: false } &&
            Row("StaticIPv6AddressEditor").CurrentValue == UiText.Source("v163.search.inactive"),
            "inactive values remain comparable without being counted as enabled");
        Check(Row("PageFileInitialEditor").CurrentValue == "768 MiB", "enabled numeric details include their unit");
        Check(Row("InitialVolumeToggle") is { CurrentValue: "0%", IsConfigured: true, IsChanged: true } &&
            Row("InitialMuteToggle").IsConfigured && Row("DisableStartupSound").IsConfigured && Row("SettingAnchor123").IsConfigured,
            "zero volume is explicit and independent of mute, event sounds and startup sound");
        Check(Row("ClipboardHistoryPolicy").CurrentValue == UiText.Source("v163.clipboard.block") &&
            Row("ClipboardSyncPolicy").CurrentValue == UiText.Source("v163.clipboard.allow"),
            "clipboard choices show localized policy labels");
        Check(Row("PowerTimeoutsPanel") is { IsConfigured: true, IsChanged: true },
            "a zero timeout overrides the default");
        Check(!Row("SetupLogsButton").HasValue && !Row("SetupLogsButton").IsConfigured, "actions have no setting value");
        Check(SettingsSearchCatalog.All.All(item => !item.HasValue), "state is not written to the shared catalog");

        session.Request(secret, null);
        Check(session.IsPending && session.Selected == null, "a new filter invalidates the old selection");
        session.Refresh();
        Check(session.Results.Count == 0, "user values are never indexed");
        session.Request("", 7, configuredOnly: true, changedOnly: true);
        session.Refresh();
        Check(session.Results.Any(r => r.AppId == app) && session.Results.All(r => r.PageIndex == 7 && r.IsChanged && r.IsConfigured),
            "category, per-app selection and both filters compose");
        session.Request("", 6, configuredOnly: true, changedOnly: true);
        session.Refresh();
        Check(session.Results.SequenceEqual(rows.Where(r => r.PageIndex == 6 && r.IsConfigured && r.IsChanged)),
            "combined filters preserve ordering and navigation identity");

        var previous = UiText.Language;
        try
        {
            var title = UiText.Source("v159.firstLogonAnimation");
            var section = UiText.Source("setupLogs.section");
            foreach (var language in new[] { "zh-CN", "zh-Hant", "en-US", "ja-JP", "ko-KR", "id-ID" })
            {
                UiText.SetLanguage(language);
                void CheckHeading(string key, params string[] targets)
                {
                    var heading = UiText.Source(key);
                    foreach (var query in new[] { heading, UiText.EnglishText(heading), UiText.TraditionalChineseText(heading) })
                    {
                        session.Request(query, 6, configuredOnly: true, changedOnly: true);
                        session.Refresh();
                        Check(targets.All(target => session.Results.Any(r => r.Target == target)),
                            $"{language} finds all configured settings in {query}");
                    }
                }
                CheckHeading("v163.sound.title", "InitialVolumeToggle", "InitialMuteToggle", "DisableStartupSound", "SettingAnchor123");
                CheckHeading("v163.clipboard.title", "ClipboardHistoryPolicy", "ClipboardSyncPolicy");
                CheckHeading("power.timeout.title", "PowerTimeoutsPanel");
                foreach (var term in new[] { title, UiText.EnglishText(title), UiText.TraditionalChineseText(title) })
                {
                    session.Request(term, 6, configuredOnly: true, changedOnly: true);
                    session.Refresh();
                    Check(session.Selected?.Target == "DisableFirstLogonAnimation" &&
                        UiText.Translate(session.Selected.CurrentValue) == UiText.Get("v163.search.on"),
                        $"{language} matches and displays {term}");
                }
                foreach (var term in new[] { section, UiText.EnglishText(section), UiText.TraditionalChineseText(section) })
                    Check(SettingsSearchCatalog.Search(term, 14).Any(r => r.Target == "SetupLogsButton"), $"{language} finds heading {term}");
            }
        }
        finally { UiText.SetLanguage(previous); }

        plan.DisableFirstLogonAnimation = false;
        plan.Architecture = secret;
        var reopened = new SettingsSearchSession(plan, g);
        reopened.Request("", null);
        reopened.Refresh();
        Check(reopened.Results.Single(r => r.Target == "DisableFirstLogonAnimation").CurrentValue == UiText.Source("v163.search.off"),
            "reopening reads the current plan");
        Check(reopened.Results.Single(r => r.Target == "SettingAnchor009").CurrentValue == UiText.Source("v163.search.unrecognized"),
            "an unrecognized choice never echoes imported input");

        Console.WriteLine($"PASS enhanced settings search: {count} checks");
        return count;
    }
}
