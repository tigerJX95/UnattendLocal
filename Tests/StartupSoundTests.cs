using System.Text;
using System.Xml;
using UnattendLocal.Core;
using Schneegans.Unattend;

static class StartupSoundTests
{
    public static int Run(GeneratorService g)
    {
        int count = 0;
        void Check(bool ok, string name)
        {
            if (!ok) throw new Exception("Startup sound: " + name);
            count++;
        }
        void Conflict(InstallPlan plan, string name)
        {
            try { g.Generate(plan); }
            catch (ConfigurationValidationException e) when (e.Field == nameof(plan.DisableStartupSound))
            { count++; return; }
            throw new Exception("Expected startup sound conflict: " + name);
        }
        string Output(InstallPlan plan) => Encoding.UTF8.GetString(g.Generate(plan));
        InstallPlan Import(string xml)
        {
            var imported = XmlPlanImport.Import(xml, g);
            Check(imported.ImportedXml!.Blockers.Length == 0, "import without blockers");
            imported.ConfirmImportedXmlRisk = true;
            return imported;
        }
        InstallPlan Seed() => QuickPresets.Create(QuickPresets.Minimal);
        const string startup = "<DisableStartupSound>true</DisableStartupSound>";
        foreach (var arch in new[] { "amd64", "arm64", "x86" })
        foreach (bool boot in new[] { false, true })
        foreach (bool scheme in new[] { false, true })
        {
            var plan = Seed();
            plan.Architecture = arch;
            plan.DisableStartupSound = boot;
            plan.TurnOffSystemSounds = scheme;
            string xml = Output(plan);
            var doc = XmlMerge.Read(xml);
            var ns = new XmlNamespaceManager(doc.NameTable);
            ns.AddNamespace("u", XmlMerge.Namespace);
            var path = "/u:unattend/u:settings[@pass='specialize']/u:component[@name='Microsoft-Windows-Authentication-AuthUI']" +
                $"[@processorArchitecture='{arch}']/u:DisableStartupSound[.='true']";
            Check(doc.SelectNodes(path, ns)!.Count == (boot ? 1 : 0), arch + " startup sound in native settings");
            Check(xml.Contains("TurnOffSystemSounds.ps1") == scheme && xml.Contains("AppEvents") == scheme &&
                !xml.Contains("/v DisableStartupSound") && !xml.Contains("UserSetting_DisableStartupSound"), "independent sound scheme");
            var read = Import(xml);
            Check(read.DisableStartupSound == boot && read.TurnOffSystemSounds == scheme && read.XmlComponents.Count == 0,
                "independent XML round trip");
            var saved = PlanStore.Deserialize(PlanStore.Serialize(plan, false));
            Check(saved.DisableStartupSound == boot && saved.TurnOffSystemSounds == scheme, "independent JSON round trip");
        }

        var legacy = PlanStore.Deserialize("""{"SchemaVersion":1,"TurnOffSystemSounds":true,"Users":[]}""");
        Check(legacy.DisableStartupSound && legacy.TurnOffSystemSounds, "migrate V1.62 JSON");
        legacy.DisableStartupSound = false;
        Check(!PlanStore.Deserialize(PlanStore.Serialize(legacy, true)).DisableStartupSound, "clearing survives save");
        var native = Seed();
        native.DisableStartupSound = true;
        var plain = Encoding.UTF8.GetString(g.GenerateStandalone(native));
        var readNative = Import(plain.Replace(startup, startup + "<OtherAuthUISetting>keep</OtherAuthUISetting>"));
        Check(readNative.DisableStartupSound, "recognize manual XML");
        readNative.DisableStartupSound = false;
        var edited = Output(readNative);
        Check(!edited.Contains("DisableStartupSound") && edited.Contains("OtherAuthUISetting"), "preserve sibling on removal");
        var opposite = Import(plain.Replace(startup, "<DisableStartupSound>false</DisableStartupSound>"));
        Check(!opposite.DisableStartupSound && Output(opposite).Contains("<DisableStartupSound>false"), "preserve explicit false");
        opposite.DisableStartupSound = true;
        Conflict(opposite, "manual false");
        var extra = AdditionalXmlSettings.CreateStartupSoundDraft();
        native.XmlComponents.Add(extra);
        Check(Output(native).Contains(startup), "disabled draft does not conflict");
        extra.Enabled = native.ConfirmAdditionalXml = true;
        Conflict(native, "enabled draft");
        Recommendations.Apply(native, "wired");
        native.DisableStartupSound = native.TurnOffSystemSounds = true;
        Recommendations.Restore(native, nameof(native.DisableStartupSound));
        Check(native.TurnOffSystemSounds && !native.DisableStartupSound, "independent recommendation restore");
        // The unchanged upstream default still emits the V1.62 combined block.
        var upstream = new UnattendGenerator().GenerateXml(Configuration.Default with { TurnOffSystemSounds = true });
        var old = Import(upstream.OuterXml);
        Check(old.DisableStartupSound && old.TurnOffSystemSounds, "recognize the legacy combined command");
        string converted = Output(old);
        Check(converted.Contains(startup) && !converted.Contains("UserSetting_DisableStartupSound") &&
            converted.Contains("TurnOffSystemSounds.ps1"), "replace only legacy startup commands");
        old.DisableStartupSound = false;
        string cleared = Output(old);
        Check(!cleared.Contains("DisableStartupSound") && cleared.Contains("TurnOffSystemSounds.ps1"),
            "independent editing of an imported combined setting");
        var bothSources = XmlMerge.Read(plain);
        var auth = bothSources.SelectSingleNode("//*[local-name()='component' and @name='Microsoft-Windows-Authentication-AuthUI']")!;
        var specialize = upstream.SelectSingleNode("//*[local-name()='settings' and @pass='specialize']")!;
        specialize.AppendChild(upstream.ImportNode(auth, true));
        var combined = Import(upstream.OuterXml);
        combined.DisableStartupSound = false;
        Check(!Output(combined).Contains("DisableStartupSound"), "remove both known representations on explicit edit");
        return count;
    }
}
