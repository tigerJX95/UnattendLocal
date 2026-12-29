using System.Text;
using System.Xml;
using UnattendLocal.Core;
using UnattendLocal.Desktop;

static class ScriptTemplateTests
{
    public static int Run(GeneratorService generator)
    {
        int count = 0;
        void Check(bool ok, string message) { if (!ok) throw new Exception(message); count++; }
        void Reject(Action action) { try { action(); } catch (ArgumentException) { count++; return; } throw new Exception("Expected template rejection"); }
        foreach (var template in ScriptTemplates.All)
            Check(template.ToString() == template.Name, "display fallback returns only template name: " + template.Id);
        var displayOnly = new ScriptTemplate("display-only", "Template name", "System", "Purpose", "Requirements", "missing.ps1");
        Check(displayOnly.ToString() == "Template name", "display never reads a script resource even if unavailable");
        foreach (var template in ScriptTemplates.All)
        foreach (var architecture in new[] { "amd64", "arm64", "x86" })
        {
            var plan = QuickPresets.Create(QuickPresets.LocalAccount); plan.Architecture = architecture;
            plan.Users[0].Password = "FixturePassword!";
            plan.Users[0].AllowEmptyPassword = false;
            var row = ScriptTemplates.Add(plan, template.Id);
            Check(!row.Enabled && row.Type == "Ps1" && row.Phase == template.Phase, "template added as disabled script at correct stage");
            Check(!Encoding.UTF8.GetString(generator.Generate(plan)).Contains(template.Content.Split('\n')[0]), "disabled template not embedded as executable file");
            var restored = PlanStore.Deserialize(PlanStore.Serialize(plan, true));
            Check(restored.Scripts.Single().Content == row.Content && !restored.Scripts.Single().Enabled, "disabled template JSON roundtrip");
            row.Enabled = true;
            var xml = Encoding.UTF8.GetString(generator.Generate(plan));
            var doc = new XmlDocument(); doc.LoadXml(xml);
            Check(doc.SelectNodes("//*[local-name()='File']")!.Cast<XmlElement>().Any(n => n.InnerText.Replace("\r\n", "\n").Trim() == row.Content.Replace("\r\n", "\n").Trim()), "enabled payload embedded without prose changes");
            var imported = XmlPlanImport.Import(xml, generator);
            Check(imported.Scripts.Any(s => s.Enabled && s.Phase == row.Phase && s.Content.Replace("\r\n", "\n").Trim() == row.Content.Replace("\r\n", "\n").Trim()), "XML reimport preserves template and stage");
            Check(generator.Generate(imported).Length > 0, "reimported XML remains exportable");
            Reject(() => ScriptTemplates.Add(plan, template.Id));
            Check(plan.Scripts.Count == 1, "duplicate rejection keeps collection unchanged");
            row.Content += "\n# custom edit";
            var copy = PlanStore.Deserialize(PlanStore.Serialize(plan, true));
            Check(copy.Scripts.Single().Content == row.Content, "edited template remains ordinary script");
            Check(template.Requirements.Contains("\n\n"), "Chinese requirements contain explicit paragraph breaks");
        }
        var vm = new MainViewModel(); vm.Preview = "stale";
        var draft = new ScriptEntry { Name = "Draft", Content = "Write-Output 'keep edits'" };
        vm.Plan.Scripts.Add(draft);
        vm.SelectedScript = draft;
        string savedPlan = PlanStore.Serialize(vm.Plan, true);
        foreach (var choice in vm.ScriptTemplateChoices)
        {
            vm.SelectedScriptTemplate = choice;
            Check(!string.IsNullOrWhiteSpace(vm.SelectedScriptTemplate.Content) && vm.SelectedScript == draft &&
                  PlanStore.Serialize(vm.Plan, true) == savedPlan, "preview preserves the edited list item: " + choice.Id);
        }
        vm.Preview = "stale";
        vm.SelectedScriptTemplate = ScriptTemplates.All[2]; vm.AddSelectedScriptTemplate();
        Check(vm.SelectedScript == vm.Plan.Scripts.Last() && !vm.SelectedScript.Enabled && vm.Preview != "stale", "UI selects added entry and invalidates preview");
        Reject(() => ScriptTemplates.Add(vm.Plan, "unknown"));
        var full = new InstallPlan(); for (int i = 0; i < 60; i++) full.Scripts.Add(new ScriptEntry { Enabled = false });
        Reject(() => ScriptTemplates.Add(full, "netfx3"));
        Check(full.Scripts.Count == 60, "capacity rejection is atomic");
        var entryVm = new MainViewModel { Plan = full };
        Reject(entryVm.AddBlankScript);
        Check(full.Scripts.Count == 60, "blank script respects the same capacity");
        entryVm.Plan = QuickPresets.Create(QuickPresets.LocalAccount);
        entryVm.Plan.Users[0].Password = "FixturePassword!";
        entryVm.Plan.Users[0].AllowEmptyPassword = false;
        foreach (string id in new[] { "autorun", "remote-assistance" })
        {
            var selected = entryVm.SelectedScript;
            int before = entryVm.Plan.Scripts.Count;
            var choice = entryVm.ScriptTemplateChoices.Single(t => t.Id == id);
            entryVm.SelectedScriptTemplate = choice;
            Check(entryVm.Plan.Scripts.Count == before && entryVm.SelectedScript == selected, "preview leaves list and editor intact");
            entryVm.AddSelectedScriptTemplate();
            var added = entryVm.Plan.Scripts.Last();
            Check(entryVm.Plan.Scripts.Count == before + 1 && entryVm.SelectedScript == added &&
                  !added.Enabled && added.Content == choice.Content && !string.IsNullOrWhiteSpace(added.Content),
                  "add from template pre-fills exactly one disabled script: " + id);
            added.Enabled = true;
        }
        entryVm.AddBlankScript();
        var blank = entryVm.Plan.Scripts.Last();
        Check(entryVm.Plan.Scripts.Count == 3 && entryVm.SelectedScript == blank && blank is { Enabled: true, Name: "", Content: "" },
              "blank action never copies the previewed template");
        try
        {
            generator.Generate(entryVm.Plan);
            throw new Exception("Enabled blank script should block export");
        }
        catch (ConfigurationValidationException error)
        {
            Check(error.Field == nameof(InstallPlan.Scripts) && error.ScriptIndex == 2, "only the third, blank row blocks export");
        }
        blank.Enabled = false;
        string output = Encoding.UTF8.GetString(generator.Generate(entryVm.Plan));
        Check(output.Contains("NoDriveTypeAutoRun") && output.Contains("fAllowToGetHelp"), "both templates export without retyping");
        Check(SettingsSearchCatalog.All.Any(s => s.Target == "ScriptTemplateSelector" && s.Aliases.Contains("NetFx3")), "templates discoverable through settings search");
        foreach (string query in new[] { "7-Zip", "SHA256", "丢弃", "firewall", "offline installer", "msiexec", "MSI", "Windows Sandbox", "沙盒" })
            Check(SettingsSearchCatalog.Search(query).Any(s => s.Target == "ScriptTemplateSelector"), "V1.23 template discoverability: " + query);
        Check(ScriptTemplates.All.Count(t => t.Id is "winget-install" or "local-exe-install" or "local-msi-install") == 3 &&
              !ScriptTemplates.All.Any(t => t.Id is "chrome-winget" or "7zip-offline"), "one entry per generic installation method");
        foreach (string oldId in new[] { "chrome-winget", "7zip-offline" }) {
            var plan = InstallPlan.New();
            var added = ScriptTemplates.Add(plan, oldId);
            Check(!added.Enabled, "legacy template ID resolves safely: " + oldId);
        }
        var previous = QuickPresets.Create(QuickPresets.LocalAccount);
        previous.Users[0].Password = "FixturePassword!";
        previous.Users[0].AllowEmptyPassword = false;
        previous.Scripts.Add(new ScriptEntry { Name = "通过 WinGet 安装 Google Chrome", Enabled = true, Phase = "FirstLogon", Type = "Ps1", Content = "Write-Host 'saved legacy Chrome script';\n# user edits stay intact" });
        var oldContent = previous.Scripts[0].Content;
        var loaded = PlanStore.Deserialize(PlanStore.Serialize(previous, true));
        Check(loaded.Scripts[0].Content == oldContent, "existing named application script is not migrated on JSON load");
        var loadedXml = XmlPlanImport.Import(Encoding.UTF8.GetString(generator.Generate(previous)), generator);
        Check(loadedXml.Scripts[0].Content.Replace("\r\n", "\n").Trim() == oldContent.Trim(), "existing application script survives XML roundtrip unchanged");
        Console.WriteLine($"Script templates: {count} checks passed.");
        return count;
    }
}
