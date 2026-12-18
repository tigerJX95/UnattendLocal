using System.Text;
using System.Xml;
using System.Xml.Linq;
using UnattendLocal.Core;
using UnattendLocal.Desktop;
using UnattendLocal.Localization;

internal static class StorageRegionalTests
{
    public static int Run(GeneratorService g)
    {
        int count = 0;
        void Check(bool ok, string name)
        {
            if (!ok) throw new Exception("Storage and regional preferences: " + name);
            count++;
        }
        void Reject(Action action, string field)
        {
            try { action(); }
            catch (ConfigurationValidationException) { count++; return; }
            throw new Exception("Expected invalid field " + field);
        }
        string Generate(InstallPlan plan) => Encoding.UTF8.GetString(g.Generate(plan));
        var p = InstallPlan.New();
        p.Users[0].Password = "Example-Prefs-123!";
        Check(!Generate(p).Contains("UL-StorageSense") && !Generate(p).Contains("UL-RegionalFormats"),"existing defaults unchanged");
        XNamespace ns = "http://schemas.microsoft.com/winfx/2006/xaml/presentation";
        XNamespace x = "http://schemas.microsoft.com/winfx/2006/xaml";
        var view = XDocument.Load(Path.Combine(AppContext.BaseDirectory,"../../../../Desktop/MainWindow.xaml"));
        void VerifyPicker(string property, IEnumerable<string> choices)
        {
            var picker = view.Descendants(ns+"ComboBox").Single(e => (string?)e.Attribute(x+"Name") == property);
            Check((string?)picker.Attribute("SelectedValue") == "{Binding Plan." + property + "}" &&
                choices.SequenceEqual(picker.Elements(ns+"ComboBoxItem").Select(e => (string?)e.Attribute("Tag"))), property + " choices and binding");
            Check(ConfigurationErrorLocation.FromField(property)?.Setting.Target == property, property + " navigation");
        }
        foreach (var policy in StorageSense.Policies)
        {
            VerifyPicker(policy.Property, policy.Choices.Select(c=>c.Id));
            foreach (var choice in policy.Choices)
            {
                var sample = new InstallPlan();
                policy.Write(sample,choice.Id);
                string? script = StorageSense.BuildScript(sample);
                if (choice.Id == StorageSense.Default) { Check(script == null, "default omitted"); continue; }
                var copy = new InstallPlan();
                Check(script != null && script.Split('\n').Length == 2 && script.Contains("'" + policy.RegistryName + "', " + choice.Number + ",")
                    && StorageSense.TryImport(copy,script) && policy.Read(copy)==choice.Id, policy.Property+" "+choice.Id);
                Check(!StorageSense.TryImport(copy,script+"\n# changed") && policy.Read(copy)==choice.Id,"modified policy preserved");
            }
            var invalid = new InstallPlan();
            policy.Write(invalid, "UnknownChoice");
            Reject(()=>StorageSense.BuildScript(invalid),policy.Property);
        }
        VerifyPicker(nameof(p.ShortDateFormat), RegionalFormats.Dates.Select(c=>c.Id));
        VerifyPicker(nameof(p.ClockFormat), RegionalFormats.Clocks.Select(c=>c.Id));
        foreach (var date in RegionalFormats.Dates)
        foreach (var clock in RegionalFormats.Clocks)
        {
            var sample = new InstallPlan { ShortDateFormat = date.Id, ClockFormat = clock.Id };
            var body = RegionalFormats.BuildScript(sample);
            if (date.Id == "Default" && clock.Id == "Default") { Check(body==null,"default formats"); continue; }
            var copy = new InstallPlan();
            Check(body!=null && RegionalFormats.TryImport(copy,body.ReplaceLineEndings("\r\n")) &&
                copy.ShortDateFormat==date.Id && copy.ClockFormat==clock.Id,"format recognition");
            Check(body!.Contains("::Set(0x001F") == (date.Id != "Default") && body.Contains("::Set(0x1003") == (clock.Id != "Default")
                && body.Contains("::Set(0x0079") == (clock.Id != "Default"), "independent settings");
            Check(!RegionalFormats.TryImport(copy,body+"\n# changed"),"changed regional script preserved");
        }
        Reject(()=>RegionalFormats.BuildScript(new InstallPlan { ClockFormat="other" }),nameof(p.ClockFormat));
        Reject(()=>RegionalFormats.BuildScript(new InstallPlan { ShortDateFormat="other" }),nameof(p.ShortDateFormat));
        p.StorageSensePolicy = "Disable";
        p.StorageSenseCadence = "Weekly";
        p.StorageSenseRecycleBin = "Days30";
        p.StorageSenseDownloads = "Never";
        p.StorageSenseTemporaryFiles = "Enable";
        Check(StorageSense.BuildScript(p)!.Split('\n').Length == 2,"disabled master suppresses all dependent settings");
        var saved = PlanStore.Deserialize(PlanStore.Serialize(p,true));
        Check(saved.StorageSenseCadence=="Weekly" && saved.StorageSenseDownloads=="Never","inactive drafts saved only in JSON");
        var disabled = Generate(p);
        Check(!disabled.Contains("ConfigStorageSense") && XmlPlanImport.Import(disabled,g).StorageSenseDownloads == "Default","disabled draft not deployed");
        p.StorageSensePolicy = "Enable";
        p.ShortDateFormat = "ISO";
        p.ClockFormat = "Hour24";
        p.SetInitialVolume = true;
        p.ClipboardSyncPolicy = ClipboardPolicies.Block;
        p.PowerDisplayAcMinutes = "15";
        p.Scripts.Add(new ScriptEntry { Type="Ps1", Phase="FirstLogon", Content="Write-Output 'unrelated'" });
        var search = new SettingsSearchSession(p,g);
        search.Request("",null,configuredOnly:true,changedOnly:true);
        search.Refresh();
        foreach (string target in StorageSense.Policies.Select(q=>q.Property).Append(nameof(p.ShortDateFormat)).Append(nameof(p.ClockFormat)))
            Check(search.Results.Count(r=>r.Target==target && r.HasValue)==1,"search " + target);
        string summary = UiText.EnglishText(Recommendations.Summary(p));
        Check(summary.Contains("Storage Sense") && summary.Contains("24-hour") && summary.Contains("2026-12-31"),"translated review");
        foreach (string architecture in new[]{"amd64","arm64","x86"})
        {
            p.Architecture = architecture;
            string xml = Generate(p);
            Check(xml.Contains("ConfigStorageSenseDownloadsCleanupThreshold', 0,") && xml.Contains("ConfigStorageSenseGlobalCadence', 7,") &&
                xml.Contains("yyyy-MM-dd") && xml.Contains("HH:mm:ss"),"generated policy and date values");
            foreach (bool snapshot in new[]{true,false})
            {
                var doc = XmlMerge.Read(xml);
                if(!snapshot)foreach(XmlComment comment in doc.SelectNodes("//comment()")!.Cast<XmlComment>().ToArray())comment.ParentNode!.RemoveChild(comment);
                var imported = XmlPlanImport.Import(doc.OuterXml,g);
                Check(imported.ImportedXml!.Blockers.Length==0 && imported.ClockFormat=="Hour24" && imported.ShortDateFormat=="ISO" &&
                    imported.StorageSenseCadence=="Weekly" && imported.StorageSensePolicy=="Enable" && imported.StorageSenseDownloads=="Never" &&
                    imported.StorageSenseRecycleBin=="Days30" && imported.StorageSenseTemporaryFiles=="Enable" &&
                    imported.Scripts.Count==1 && imported.SetInitialVolume, "XML round trip " + architecture + snapshot);
                imported.StorageSenseCadence = "Monthly";
                imported.ClockFormat = "Hour12";
                string changed = Generate(imported);
                Check(changed.Contains("ConfigStorageSenseGlobalCadence', 30,") && changed.Contains("h:mm:ss tt")
                    && changed.Split("UL-StorageSense.ps1").Length==3 && changed.Split("UL-RegionalFormats.ps1").Length==3, "edited once");
                foreach (var policy in StorageSense.Policies) policy.Write(imported,"Default");
                imported.ShortDateFormat = imported.ClockFormat = "Default";
                string removed = Generate(imported);
                Check(!removed.Contains("UL-StorageSense.ps1") && !removed.Contains("UL-RegionalFormats.ps1") && removed.Contains("unrelated"),
                    "removing settings keeps other scripts");
            }
            if(architecture!="amd64")continue;
            foreach(string suffix in new[]{"UL-StorageSense.ps1","UL-RegionalFormats.ps1"})
            {
                var doc = XmlMerge.Read(xml);
                var file = doc.GetElementsByTagName("*").OfType<XmlElement>().Single(e=>e.GetAttribute("path").EndsWith(suffix,StringComparison.Ordinal));
                file.InnerText += "\n# customized manually";
                var custom = XmlPlanImport.Import(doc.OuterXml,g);
                Check(custom.ImportedXml!.Notices.Any(n=>n.Contains(suffix)) && Generate(custom).Contains("# customized manually"),"preserve changed payload");
                if(suffix=="UL-StorageSense.ps1")custom.StorageSensePolicy="Disable";else custom.ClockFormat="Hour12";
                try { _=Generate(custom); throw new Exception("Unexpected overwrite"); } catch(ArgumentException) {count++;}
            }
        }
        return count;
    }
}
