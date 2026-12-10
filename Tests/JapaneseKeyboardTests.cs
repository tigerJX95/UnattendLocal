using System.Text;
using System.Text.Json.Nodes;
using System.Xml;
using DiscUtils.Iso9660;
using UnattendLocal.Core;
using UnattendLocal.Desktop;

static class JapaneseKeyboardTests
{
    public static int Run(GeneratorService service)
    {
        int count = 0;
        void Check(bool ok, string message)
        {
            if (!ok) throw new Exception(message);
            count++;
        }
        XmlDocument Generate(InstallPlan plan) => XmlMerge.Read(Encoding.UTF8.GetString(service.Generate(plan)));
        const string component = "//*[local-name()='component'][@name='Microsoft-Windows-International-Core-WinPE']";
        string? Value(XmlDocument doc, string field) => doc.SelectSingleNode(component + "/*[local-name()='" + field + "']")?.InnerText;

        var plan = InstallPlan.New();
        plan.Users[0].Password = "KeyboardFixture1";
        plan.UseSecondLanguage = true;
        plan.SecondLocale = "ja-JP";
        plan.SecondKeyboard = "0411:{03b5835f-f03c-411b-9ce2-aa23e1171e36}{a76c93d9-5523-4e90-aafa-4db112f9ac76}";
        Check(Value(Generate(plan), "LayeredDriver") == null, "Adding an IME keeps the Windows hardware default");
        foreach (var layout in new[] {"1", "6"})
        {
            plan.JapaneseKeyboardLayout = layout;
            var bytes = service.Generate(plan);
            var xml = XmlMerge.Read(Encoding.UTF8.GetString(bytes));
            Check(Value(xml, "LayeredDriver") == layout && Value(xml, "InputLocale") == "0411:00000411", "WinPE matches tested keyboard profile");
            Check(PlanStore.Deserialize(PlanStore.Serialize(plan,true)).JapaneseKeyboardLayout == layout, "JSON retains the layout");
            var iso = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".iso");
            try
            {
                AnswerFileExport.WriteIso(iso, bytes, false);
                using var stream = File.OpenRead(iso);
                using var disc = new CDReader(stream, true);
                using var entry = disc.OpenFile("autounattend.xml", FileMode.Open);
                using var extracted = new MemoryStream();
                entry.CopyTo(extracted);
                Check(extracted.ToArray().SequenceEqual(bytes), "ISO contains the generated keyboard XML");
            }
            finally { File.Delete(iso); }
            XmlPlanImport.RemoveSnapshot(xml);
            var restored = XmlPlanImport.Import(xml.OuterXml, service);
            Check(restored.JapaneseKeyboardLayout == layout && Value(Generate(restored),"LayeredDriver") == layout, "Native XML reopens without metadata");
            var other = layout == "1" ? "6" : "1";
            restored.JapaneseKeyboardLayout = other;
            Check(Value(Generate(restored),"LayeredDriver") == other, "Changed driver reaches merged XML");
            restored.JapaneseKeyboardLayout = "default";
            Check(Value(Generate(restored),"LayeredDriver") == null, "Returning to Windows default removes the managed driver");
        }

        var source = Generate(plan);
        source.SelectSingleNode(component + "/*[local-name()='InputLocale']")!.InnerText = "en-GB";
        var imported = XmlPlanImport.Import(source.OuterXml,service);
        imported.JapaneseKeyboardLayout = "default";
        Check(Value(Generate(imported),"InputLocale") == "en-GB", "A separately configured WinPE input profile survives");
        source.SelectSingleNode(component + "/*[local-name()='LayeredDriver']")!.InnerText = "3";
        imported = XmlPlanImport.Import(source.OuterXml,service);
        Check(!new MainViewModel { Plan = imported }.CanEditJapaneseKeyboard && Value(Generate(imported),"LayeredDriver") == "3",
            "An unmodeled keyboard driver stays in source XML");

        var nativeOnly = Generate(plan);
        var nativeInput = nativeOnly.SelectSingleNode(component + "/*[local-name()='InputLocale']")!;
        nativeInput.ParentNode!.RemoveChild(nativeInput);
        XmlPlanImport.RemoveSnapshot(nativeOnly);
        var nativePlan = XmlPlanImport.Import(nativeOnly.OuterXml,service);
        nativePlan.JapaneseKeyboardLayout = "1";
        Check(Value(Generate(nativePlan),"InputLocale") == null, "Editing a driver-only file preserves the absent WinPE input locale");
        nativePlan.InteractiveLanguage = true;
        Check(Value(Generate(nativePlan),"LayeredDriver") == null, "Recognized driver-only configuration can return to interactive Setup");
        var legacy = XmlPlanImport.Import(Generate(plan).OuterXml, service);
        var saved = JsonNode.Parse(PlanStore.Serialize(legacy, true))!.AsObject();
        saved.Remove(nameof(plan.JapaneseKeyboardLayout));
        var oldBaseline = XmlMerge.Read(legacy.ImportedXml!.BaselineXml);
        var baselineComponent = oldBaseline.SelectSingleNode(component)!;
        foreach (var node in baselineComponent.ChildNodes.OfType<XmlElement>().Where(n => n.LocalName is "InputLocale" or "LayeredDriver").ToArray())
            baselineComponent.RemoveChild(node);
        saved[nameof(plan.ImportedXml)]![nameof(ImportedXml.BaselineXml)] = oldBaseline.OuterXml;
        var migrated = PlanStore.Deserialize(saved.ToJsonString());
        Check(migrated.JapaneseKeyboardLayout == "6", "Historical JSON reads the native driver from its retained XML");
        migrated.JapaneseKeyboardLayout = "1";
        Check(Value(Generate(migrated),"LayeredDriver") == "1", "Historical JSON baseline permits an edit");
        var fragmentPlan = PlanStore.Deserialize(PlanStore.Serialize(plan, true));
        fragmentPlan.JapaneseKeyboardLayout = "default";
        fragmentPlan.XmlComponents.Add(new() { Enabled = true, Pass = "windowsPE", Component = "Microsoft-Windows-International-Core-WinPE",
            Content = "<LayeredDriver>6</LayeredDriver>" });
        fragmentPlan.ConfirmAdditionalXml = true;
        var fragmentImport = XmlPlanImport.Import(Generate(fragmentPlan).OuterXml, service);
        fragmentImport.ConfirmAdditionalXml = true;
        Check(Value(Generate(fragmentImport),"LayeredDriver") == "6", "Historical XML fragment remains the sole editor");
        plan.InteractiveLanguage = true;
        Check(Value(Generate(plan),"LayeredDriver") == null, "Interactive Setup leaves keyboard selection to Setup");
        return count;
    }
}
