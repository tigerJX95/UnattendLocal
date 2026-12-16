using System.Text;
using System.Xml;
using UnattendLocal.Core;
using UnattendLocal.Desktop;

static class OfficialWindowsSettingsTests
{
    public static int Run(GeneratorService generator)
    {
        int count = 0;
        void Check(bool ok, string name)
        {
            if (!ok) throw new Exception(name);
            count++;
        }
        void Reject(Action action, string name)
        {
            try { action(); }
            catch (ArgumentException) { count++; return; }
            throw new Exception("Expected rejection: " + name);
        }

        var plan = QuickPresets.Create(QuickPresets.Minimal);
        var sound = AdditionalXmlSettings.CreateStartupSoundDraft();
        plan.XmlComponents.Add(sound);
        Check(!sound.Enabled && !Encoding.UTF8.GetString(generator.GenerateStandalone(plan)).Contains("DisableStartupSound"),
            "startup sound remains unchanged until explicitly enabled");
        sound.Enabled = true;
        Reject(() => generator.Generate(plan), "extra XML requires confirmation");
        foreach (var arch in new[] { "amd64", "arm64" })
        {
            plan.Architecture = arch;
            plan.ConfirmAdditionalXml = true;
            var xml = Encoding.UTF8.GetString(generator.Generate(plan));
            var doc = XmlMerge.Read(xml);
            var ns = new XmlNamespaceManager(doc.NameTable);
            ns.AddNamespace("u", XmlMerge.Namespace);
            var path = "/u:unattend/u:settings[@pass='specialize']/u:component[@name='Microsoft-Windows-Authentication-AuthUI']" +
                $"[@processorArchitecture='{arch}']/u:DisableStartupSound";
            Check(doc.SelectSingleNode(path, ns)?.InnerText == "true", arch + " native startup sound setting");
            Check(!xml.Contains("TurnOffSystemSounds.ps1"), arch + " other system sounds unaffected");
            var imported = XmlPlanImport.Import(xml, generator);
            Check(imported.ImportedXml!.Blockers.Length == 0 && imported.XmlComponents.Single().Enabled &&
                imported.XmlComponents.Single().Content.Contains("DisableStartupSound"), arch + " startup sound round-trip");
        }

        const string answer = @"E:\Config Files\Answer.xml";
        Check(SetupFailureLogs.BuildCommand(answer, @"D:\Setup Logs\") ==
            ".\\setup.exe /Unattend:\"E:\\Config Files\\Answer.xml\" /CopyLogs \"D:\\Setup Logs\"", "quoted Setup paths");
        Check(SetupFailureLogs.BuildCommand(@"\\files\share\a.xml", @"\\files\logs").EndsWith("\"\\\\files\\logs\""),
            "UNC share");
        foreach (var dest in new[] { @"X:\Logs", "Logs", @"\\host", @"D:\..\Logs", @"D:\NUL", @"D:\a%tmp%", @"D:\!tmp!", "D:\\a\"b" })
            Reject(() => SetupFailureLogs.BuildCommand(answer, dest), "invalid CopyLogs destination " + dest);
        foreach (var src in new[] { "a.xml", @"E:\a.txt", @"E:\CON.xml", @"\\files\a.xml", "E:\\bad\n.xml" })
            Reject(() => SetupFailureLogs.BuildCommand(src, @"D:\Logs"), "invalid answer path " + src);

        const string entry = """<Association Identifier=".txt" ProgId="txtfile" ApplicationName="Text &amp; Notes" />""";
        const string associations = "<DefaultAssociations>" + entry + "</DefaultAssociations>";
        var apps = QuickPresets.Create(QuickPresets.Minimal);
        var draft = ScriptFiles.Append(apps, DefaultAppAssociations.CreateDraft(associations));
        Check(!draft.Enabled && draft.Phase == "System" && draft.Type == "Ps1", "disabled system script");
        Check(draft.Content.Contains(entry) && draft.Content.Contains("Remove-Item -LiteralPath") &&
            draft.Content.Contains("/Import-DefaultAppAssociations:"), "escaped associations and temporary file cleanup");
        Check(!Encoding.UTF8.GetString(generator.GenerateStandalone(apps)).Contains("/Import-DefaultAppAssociations:"),
            "disabled script omitted");
        draft.Enabled = true;
        var output = Encoding.UTF8.GetString(generator.Generate(apps));
        Check(XmlMerge.Read(output).SelectNodes("//*[local-name()='File']")!.Cast<XmlElement>()
            .Any(e => e.InnerText.Contains(draft.Content)), "enabled import script embedded");
        var restored = XmlPlanImport.Import(output, generator);
        Check(restored.ImportedXml!.Blockers.Length == 0 && restored.Scripts.Any(s => s.Enabled && s.Content == draft.Content),
            "default associations script round-trip");
        foreach (var invalid in new[] {
            "<!DOCTYPE DefaultAssociations>" + associations,
            associations.Replace(entry, entry + entry.Replace(".txt", ".TXT")),
            associations.Replace("ApplicationName", "Other"),
            associations.Replace("txtfile", "bad&#10;id"),
            "<DefaultAssociations/>" })
            Reject(() => DefaultAppAssociations.CreateDraft(invalid), "invalid default associations");
        foreach (var (keyword, target) in new[] { ("DisableStartupSound", "AddStartupSoundDraftButton"),
            ("CopyLogs", "SetupLogsButton"), ("Import-DefaultAppAssociations", "ImportDefaultAppAssociationsButton") })
            Check(SettingsSearchCatalog.Search(keyword).Any(r => r.Target == target), keyword + " searchable");
        return count;
    }
}
