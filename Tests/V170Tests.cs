using System.Text;
using System.Text.Json.Nodes;
using System.Xml;
using UnattendLocal.Core;
using UnattendLocal.Desktop;
using UnattendLocal.Localization;

internal static class V170Tests
{
    public static int Run(GeneratorService generator)
    {
        int count = 0;
        void Check(bool ok, string label)
        {
            if (!ok) throw new Exception("V1.70: " + label);
            count++;
        }
        static InstallPlan Fresh()
        {
            var plan = InstallPlan.New();
            plan.Users[0].Password = "Fixture_170!";
            return plan;
        }
        string Export(InstallPlan plan) => Encoding.UTF8.GetString(generator.Generate(plan));
        static string WithoutSnapshot(string xml)
        {
            var d = XmlMerge.Read(xml);
            foreach (var c in d.SelectNodes("//comment()")!.Cast<XmlComment>().ToArray()) c.ParentNode!.RemoveChild(c);
            return d.OuterXml;
        }
        const string meta = nameof(InstallPlan.PreventDeviceMetadataFromNetwork);
        const string co = nameof(InstallPlan.DisableCoInstallers);
        const string edge = nameof(InstallPlan.PreventEdgeDesktopShortcut);
        const string old = nameof(InstallPlan.PreventDeviceApps);
        const string policy = "CreateDesktopShortcutDefault";
        var assembly = typeof(V170Tests).Assembly;
        string fixture = assembly.GetManifestResourceNames().Single(n => n.EndsWith(".v169-device.json", StringComparison.Ordinal));
        using (var reader = new StreamReader(assembly.GetManifestResourceStream(fixture)!))
        {
            var original = PlanStore.Deserialize(reader.ReadToEnd());
            Check(original.PreventDeviceMetadataFromNetwork && original.DisableCoInstallers &&
                !original.DeleteEdgeDesktopIcon && !original.PreventEdgeDesktopShortcut &&
                original.Users.Single().NeedsPassword && original.Users.Single().Password == "", "sanitized V1.69 settings");
            original.DisableCoInstallers = false;
            var reloaded = PlanStore.Deserialize(PlanStore.Serialize(original, false));
            Check(reloaded.PreventDeviceMetadataFromNetwork && !reloaded.DisableCoInstallers, "one independent field after migration");
        }
        foreach (var plan in new[] { Fresh(), InstallPlan.NewCustom() })
            Check(!plan.PreventDeviceMetadataFromNetwork && !plan.DisableCoInstallers && !plan.PreventEdgeDesktopShortcut, "default");
        var legacy = JsonNode.Parse(PlanStore.Serialize(Fresh(), true))!.AsObject();
        legacy.Remove(meta);
        legacy.Remove(co);
        legacy.Remove(edge);
        foreach (bool state in new[] { true, false })
        {
            legacy[old] = state;
            var plan = PlanStore.Deserialize(legacy.ToJsonString());
            Check(plan.PreventDeviceMetadataFromNetwork == state && plan.DisableCoInstallers == state, "legacy JSON");
            legacy[co] = !state;
            plan = PlanStore.Deserialize(legacy.ToJsonString());
            Check(plan.PreventDeviceMetadataFromNetwork == state && plan.DisableCoInstallers != state, "mixed JSON precedence");
            legacy.Remove(co);
            Check(!JsonNode.Parse(PlanStore.Serialize(plan, false))!.AsObject().ContainsKey(old), "retire combined field");
        }
        legacy[old] = "true";
        try { PlanStore.Deserialize(legacy.ToJsonString()); throw new Exception("accepted malformed legacy preference"); }
        catch (ArgumentException) { count++; }

        foreach (string arch in new[] { "amd64", "x86", "arm64" })
        for (int mask = 0; mask < 16; mask++)
        {
            var p = Fresh();
            p.Architecture = arch;
            p.PreventDeviceMetadataFromNetwork = (mask & 1) != 0;
            p.DisableCoInstallers = (mask & 2) != 0;
            p.PreventEdgeDesktopShortcut = (mask & 4) != 0;
            p.DeleteEdgeDesktopIcon = (mask & 8) != 0;
            string xml = Export(p), plain = WithoutSnapshot(xml);
            string body = XmlMerge.Read(plain).InnerText;
            string tag = arch + " mask " + mask;
            Check(body.Contains(meta) == p.PreventDeviceMetadataFromNetwork && body.Contains(co) == p.DisableCoInstallers, "device " + tag);
            Check(body.Contains(policy) == p.PreventEdgeDesktopShortcut && body.Contains("Microsoft Edge.lnk") == p.DeleteEdgeDesktopIcon, "Edge " + tag);
            string summary = InstallationReview.ForExport(Encoding.UTF8.GetBytes(xml), p).Preferences;
            Check(summary.Contains(UiText.Source("v170.edge.summary")) == p.PreventEdgeDesktopShortcut &&
                  !summary.Contains(UiText.Source("v170.edge.review")) &&
                  summary.Contains(UiText.Source("v170.co.title")) == p.DisableCoInstallers &&
                  summary.Contains(UiText.Source("text.4d0d421c643c")) == p.PreventDeviceMetadataFromNetwork, "review " + tag);
            foreach (var restored in new[] { PlanStore.Deserialize(PlanStore.Serialize(p, false)),
                XmlPlanImport.Import(xml, generator), XmlPlanImport.Import(plain, generator) })
            {
                Check(restored.PreventDeviceMetadataFromNetwork == p.PreventDeviceMetadataFromNetwork &&
                    restored.DisableCoInstallers == p.DisableCoInstallers &&
                    restored.PreventEdgeDesktopShortcut == p.PreventEdgeDesktopShortcut &&
                    restored.DeleteEdgeDesktopIcon == p.DeleteEdgeDesktopIcon, "restore " + tag);
            }
            if (arch != "amd64") continue;
            var edit = XmlPlanImport.Import(plain, generator);
            edit.PreventDeviceMetadataFromNetwork = !p.PreventDeviceMetadataFromNetwork;
            edit.DisableCoInstallers = !p.DisableCoInstallers;
            edit.PreventEdgeDesktopShortcut = !p.PreventEdgeDesktopShortcut;
            string edited = XmlMerge.Read(Export(edit)).InnerText;
            Check(edited.Contains(meta) != p.PreventDeviceMetadataFromNetwork && edited.Contains(co) != p.DisableCoInstallers &&
                  edited.Contains(policy) != p.PreventEdgeDesktopShortcut &&
                  edited.Contains("Microsoft Edge.lnk") == p.DeleteEdgeDesktopIcon, "edit " + tag);
        }

        var sample = Fresh();
        sample.PreventDeviceMetadataFromNetwork = true;
        string source = WithoutSnapshot(Export(sample));
        string cmd = CommonSystemSettings.Items.Single(i => i.Property == meta).Commands.Single();
        Check(source.Contains(cmd), "standard command");
        foreach (string other in new[] { cmd + "\n\t\t" + cmd, cmd.Replace("/d 1", "/d 0"), "if ($false) { " + cmd + " }" })
        {
            var imported = XmlPlanImport.Import(source.Replace(cmd, other), generator);
            Check(!imported.PreventDeviceMetadataFromNetwork && imported.ImportedXml!.Notices.Any(n =>
                  n.Contains(UiText.Source("text.e107f7886578"))), "ambiguous marker");
            Check(XmlMerge.Read(Export(imported)).InnerText.Replace("\r\n", "\n").Contains(other), "preserve foreign command");
            imported.PreventDeviceMetadataFromNetwork = true;
            try { generator.Generate(imported); throw new Exception("overwrote ambiguous device command"); }
            catch (ArgumentException) { count++; }
        }
        foreach (var external in new[] {
            source.Replace("https://schneegans.de/windows/unattend-generator/", "urn:external"),
            source.Replace("""<File path="C:\Windows\Setup\Scripts\Specialize.ps1">""",
                """<File xmlns="urn:external" path="C:\Windows\Setup\Scripts\Specialize.ps1">"""),
            source.Replace(cmd, "<External>" + cmd + "</External>"),
            source.Replace("-File \"C:\\Windows\\Setup\\Scripts\\Specialize.ps1\"", "-NoExit")
        })
        {
            var notes = new List<string>();
            var inspected = CommonSystemSettings.Inspect(XmlMerge.Read(external), notes);
            Check(external != source && !inspected[meta] && notes.Count > 0, "external or inactive payload");
        }
        var lower = XmlPlanImport.Import(source, generator);
        var oldImport = JsonNode.Parse(PlanStore.Serialize(lower, true))!.AsObject();
        oldImport.Remove(meta);
        oldImport.Remove(co);
        oldImport[old] = false;
        oldImport["ImportedXml"]!["BaselineXml"] = Encoding.UTF8.GetString(generator.GenerateStandalone(Fresh()));
        var recovered = PlanStore.Deserialize(oldImport.ToJsonString());
        Check(recovered.PreventDeviceMetadataFromNetwork && !recovered.DisableCoInstallers, "recover single command from legacy XML plan");
        recovered.PreventDeviceMetadataFromNetwork = false;
        Check(!XmlMerge.Read(Export(recovered)).InnerText.Contains(meta), "editable recovered baseline");
        sample.DisableCoInstallers = sample.PreventEdgeDesktopShortcut = true;
        var diff = PlanComparison.FindChangedFields(sample, Fresh());
        Check(new[] { meta, co, edge }.All(diff.Contains) && !diff.Contains(old), "independent differences");
        Recommendations.Restore(sample, co);
        Check(!sample.DisableCoInstallers && sample.PreventDeviceMetadataFromNetwork && sample.PreventEdgeDesktopShortcut, "restore only selected");
        var conflict = WithoutSnapshot(Export(sample)).Replace(cmd, cmd + "\n\t\t# CreateDesktopShortcutDefault");
        Check(InstallationReview.ForExport(Encoding.UTF8.GetBytes(conflict), sample).Preferences.Contains(UiText.Source("v170.edge.review")), "policy review");
        var altered = XmlPlanImport.Import(WithoutSnapshot(Export(sample)).Replace("-Value 0", "-Value 1"), generator);
        Check(!altered.PreventEdgeDesktopShortcut && Export(altered).Contains("-Value 1"), "modified Edge script preserved");
        string language = UiText.Language;
        try
        {
            foreach (string code in UiText.BuiltInCodes)
            {
                UiText.SetLanguage(code);
                foreach (string key in new[] { "text.4d0d421c643c", "v170.co.title", "v170.edge.title" })
                    Check(SettingsSearchCatalog.Search(UiText.Get(key)).Any(i => i.Title == UiText.Source(key)), code + " search " + key);
                string summary = UiText.Translate(CommonSystemSettings.Summary(sample));
                Check(summary.Contains(UiText.Get("v170.co.label")) && summary.Contains(UiText.Get("text.e107f7886578")) && !summary.Contains("{0}"), code + " summary");
            }
        }
        finally { UiText.SetLanguage(language); }
        return count;
    }
}
