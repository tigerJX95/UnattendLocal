using System.Text;
using System.Xml;
using System.Xml.Linq;
using UnattendLocal.Core;
using UnattendLocal.Desktop;
using UnattendLocal.Localization;

internal static class TaskbarPreferenceTests
{
    public static int Run(GeneratorService generator)
    {
        int count = 0;
        void Check(bool ok, string message)
        {
            if (!ok) throw new Exception("Taskbar preferences: " + message);
            count++;
        }
        static InstallPlan Fresh()
        {
            var plan = InstallPlan.New();
            plan.Users[0].Password = "Fixture_Taskbar169!";
            return plan;
        }
        const string file = "UL-TaskbarPreferences.ps1";
        var old = PlanStore.Deserialize("""{"SchemaVersion":1,"Users":[]}""");
        Check(TaskbarPreferences.Build(old) == null && !TaskbarPreferences.Describe(old).Any(), "legacy plan defaults");
        XNamespace x = "http://schemas.microsoft.com/winfx/2006/xaml";
        XNamespace ns = "http://schemas.microsoft.com/winfx/2006/xaml/presentation";
        var view = XDocument.Load(Path.Combine(AppContext.BaseDirectory, "../../../../Desktop/MainWindow.xaml"));
        void Picker(string field, IEnumerable<string> values)
        {
            var combo = view.Descendants(ns + "ComboBox").Single(c => (string?)c.Attribute(x + "Name") == field);
            Check((string?)combo.Attribute("SelectedValue") == "{Binding Plan." + field + ",Mode=TwoWay}" &&
                (string?)combo.Attribute("SelectedValuePath") == "Tag" &&
                values.SequenceEqual(combo.Elements(ns + "ComboBoxItem").Select(c => (string?)c.Attribute("Tag"))), field + " picker");
            Check(ConfigurationErrorLocation.FromField(field)?.Setting.Target == field, field + " error location");
            var invalid = Fresh();
            typeof(InstallPlan).GetProperty(field)!.SetValue(invalid, "unknown");
            try { generator.Generate(invalid); throw new Exception("Invalid option accepted"); }
            catch (ConfigurationValidationException ex)
            {
                Check(ex.Field == field && ConfigurationErrorLocation.FromException(ex)?.Setting.Target == field, field + " validation");
            }
        }
        Picker(nameof(InstallPlan.TaskbarCalendar), TaskbarPreferences.CalendarOptions.Select(c => c.Id));
        Picker(nameof(InstallPlan.NotificationCenter), TaskbarPreferences.CenterOptions.Select(c => c.Id));

        foreach (var (calendar, _) in TaskbarPreferences.CalendarOptions)
        foreach (var (center, _) in TaskbarPreferences.CenterOptions)
        {
            var plan = Fresh();
            plan.TaskbarCalendar = calendar;
            plan.NotificationCenter = center;
            var bytes = generator.Generate(plan);
            string xml = Encoding.UTF8.GetString(bytes);
            var doc = XmlMerge.Read(xml);
            string label = $"{calendar}/{center}";
            var script = TaskbarPreferences.Build(plan);
            bool keep = calendar == "keep" && center == "keep";
            Check((script == null) == keep && xml.Contains(file) == !keep, label + " opt in");
            Check(plan.ShortDateFormat == RegionalFormats.Default && !xml.Contains("UL-RegionalFormats"), label + " independent dates");
            if (script != null)
            {
                var files = doc.SelectNodes("//*[local-name()='File']")!.Cast<XmlElement>().ToArray();
                Check(files.Count(e => e.GetAttribute("path").EndsWith(file, StringComparison.Ordinal)) == 1 &&
                    files.Single(e => e.InnerText.Contains(file)).GetAttribute("path").EndsWith("DefaultUser.ps1", StringComparison.Ordinal),
                    label + " owned profile stage");
                Check(script.Contains(@"Registry::HKEY_USERS\DefaultUser") && !script.Contains("HKCU:") &&
                    !script.Contains("Remove-") && !script.Contains("ToastEnabled") && !script.Contains("Restart-"), label + " scope");
                Check(script.Contains("Set-TaskbarPolicy Settings AllowConfigureTaskbarCalendar ") == (calendar != "keep") &&
                    script.Contains("Set-TaskbarPolicy Settings AllowConfigureTaskbarCalendar 0") == (calendar == "gregorian") &&
                    script.Contains("Set-TaskbarPolicy Settings AllowConfigureTaskbarCalendar 1") == calendar.StartsWith("lunar") &&
                    script.Contains("Set-TaskbarPolicy Settings ConfigureTaskbarCalendar 2") == (calendar == "lunarSimplified") &&
                    script.Contains("Set-TaskbarPolicy Settings ConfigureTaskbarCalendar 3") == (calendar == "lunarTraditional"),
                    label + " ADMX pairs");
                Check(script.Contains("Set-TaskbarPolicy Explorer DisableNotificationCenter 0") == (center == "on") &&
                    script.Contains("Set-TaskbarPolicy Explorer DisableNotificationCenter 1") == (center == "off") &&
                    script.Contains("DisableNotificationCenter") == (center != "keep"), label + " center polarity");
            }
            var json = PlanStore.Deserialize(PlanStore.Serialize(plan, true));
            Check(json.TaskbarCalendar == calendar && json.NotificationCenter == center, label + " JSON");
            foreach (bool withComments in new[] { true, false })
            {
                if (!withComments)
                    foreach (XmlComment comment in doc.SelectNodes("//comment()")!.Cast<XmlComment>().ToArray())
                        comment.ParentNode!.RemoveChild(comment);
                var restored = XmlPlanImport.Import(doc.OuterXml, generator);
                Check(restored.TaskbarCalendar == calendar && restored.NotificationCenter == center, label + " XML " + withComments);
                Check(Encoding.UTF8.GetString(generator.Generate(restored)).Split(file).Length == (keep ? 1 : 3), label + " single call");
            }
            var summary = InstallationReview.ForExport(bytes, plan).Preferences;
            Check((summary.Length == 0) == keep, label + " summary");
            Check(summary.Contains(UiText.Source("v169.center.conflict")) == (center == "off" && calendar != "keep") &&
                  summary.Contains(UiText.Source("v169.center.warning")) == (center == "off" && calendar == "keep"), label + " warning");
        }

        var vm = new MainViewModel { Plan = Fresh() };
        vm.Plan.TaskbarCalendar = "lunarSimplified";
        vm.Plan.NotificationCenter = "off";
        vm.Plan.ExplorerRecent = "on";
        vm.Plan.ShortDateFormat = "ISO";
        Check(vm.HasCalendarWarning, "live warning");
        var source = Encoding.UTF8.GetString(generator.Generate(vm.Plan));
        var imported = XmlPlanImport.Import(source, generator);
        Check(imported.TaskbarCalendar == "lunarSimplified" && imported.NotificationCenter == "off" &&
              imported.ExplorerRecent == "on" && imported.ShortDateFormat == "ISO", "three deployment stages");
        imported.NotificationCenter = imported.TaskbarCalendar = "keep";
        string removed = Encoding.UTF8.GetString(generator.Generate(imported));
        Check(!removed.Contains(file) && removed.Contains("UL-ExplorerHome.ps1") && removed.Contains("UL-RegionalFormats.ps1"),
            "clear only the owned script");
        string edited = source.Replace("Settings ConfigureTaskbarCalendar 2", "Settings ConfigureTaskbarCalendar 99");
        var custom = XmlPlanImport.Import(edited, generator);
        Check(TaskbarPreferences.Build(custom) == null && custom.ImportedXml!.Notices.Any(n => n.Contains(file)),
            "preserve modified payload");
        Check(Encoding.UTF8.GetString(generator.Generate(custom)).Contains("Settings ConfigureTaskbarCalendar 99"), "foreign content preserved");
        var originalLanguage = UiText.Language;
        try
        {
            foreach (string lang in UiText.BuiltInCodes)
            {
                UiText.SetLanguage(lang);
                Check(UiText.Translate(vm.CalendarWarning) == UiText.Get("v169.center.conflict"), lang + " live warning");
                var summary = UiText.Translate(InstallationReview.ForExport(generator.Generate(vm.Plan), vm.Plan).Preferences);
                foreach (var key in new[] { "v169.center.off", "v169.calendar.simplified", "v169.center.conflict", "v169.calendar.scope" })
                    Check(summary.Contains(UiText.Get(key)), lang + " export " + key);
                foreach (var (key, field) in new[] { ("v169.center.title", "NotificationCenter"), ("v169.calendar.title", "TaskbarCalendar") })
                    Check(SettingsSearchCatalog.Search(UiText.Get(key)).Any(s => s.Target == field), lang + " search " + field);
            }
        }
        finally { UiText.SetLanguage(originalLanguage); }
        vm.Plan.NotificationCenter = "on";
        Check(!vm.HasCalendarWarning && vm.Plan.TaskbarCalendar == "lunarSimplified", "enable preserves calendar");
        vm.Plan.NotificationCenter = "keep";
        Check(!vm.HasCalendarWarning && vm.Plan.TaskbarCalendar == "lunarSimplified", "keep preserves calendar");
        return count;
    }
}
