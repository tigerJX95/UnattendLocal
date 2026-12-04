using System.Text;
using System.Text.Json.Nodes;
using System.Xml;
using UnattendLocal.Core;
using UnattendLocal.Desktop;

static class NativeDeploymentTests
{
    public static int Run(GeneratorService g)
    {
        int count = 0;
        void Check(bool ok, string message) { if (!ok) throw new Exception(message); count++; Console.WriteLine("PASS V1.7 " + message); }
        void Reject(Action action, string message) { try { action(); } catch (ArgumentException) { Check(true, message); return; } throw new Exception("Expected rejection: " + message); }
        InstallPlan Plan() { var p = InstallPlan.New(); p.Users[0].Password = "SyntheticDeployment17!"; p.ComputerName = "DEMO-PC17"; return p; }
        string Xml(InstallPlan p) => Encoding.UTF8.GetString(g.Generate(p));
        string Strip(string text) { var d = XmlMerge.Read(text); foreach (var c in d.SelectNodes("//comment()")!.Cast<XmlComment>().ToArray()) c.ParentNode!.RemoveChild(c); return d.OuterXml; }
        XmlElement[] Nodes(XmlDocument d, string name) => d.SelectNodes("//*[local-name()='" + name + "']")!.Cast<XmlElement>().ToArray();
        bool Same(string a, string b) => XmlMerge.Equal(XmlMerge.Read(a).DocumentElement, XmlMerge.Read(b).DocumentElement);
        XmlElement Add(XmlNode parent, string name, string? value = null) { var n = parent.OwnerDocument!.CreateElement(name, XmlMerge.Namespace); if (value != null) n.InnerText = value; parent.AppendChild(n); return n; }
        var defaults = Plan(); Check(!defaults.UseWorkgroup && !defaults.UsePeLogPath && !Xml(defaults).Contains("<JoinWorkgroup>") && !Xml(defaults).Contains("<LogPath>"), "safe defaults omit both new native settings");
        var legacy = PlanStore.Deserialize("{\"SchemaVersion\":1,\"Users\":[]}"); Check(!legacy.UseWorkgroup && !legacy.UsePeLogPath, "old non-imported plans keep both settings disabled");
        foreach (string name in new[] { "A", "a1", "LAB-17", "WORKGROUP", "A23456789012345" })
        { WorkgroupSettings.ValidateName(name); Check(true, "workgroup supported name " + name); }
        foreach (string? name in new string?[] { null, "", " ", "123", "中文", "A234567890123456", "-LAB", "LAB-", "MY GROUP", "LAB_17", "LAB.DOMAIN", "A/B", "A\\B", "A\nB", "A\0B", "ＡＢＣ" })
            Reject(() => WorkgroupSettings.ValidateName(name), "unsupported workgroup rejected");
        foreach (string path in new[] { @"C:\", @"D:\SetupLogs", @"D:\Setup Logs\", @"E:\日志\安装 & 日志", "D:\\" + new string('a', 128) + "\\" + new string('b', 127) })
        { PeLogSettings.ValidatePath(path); Check(true, "valid PE directory accepted"); }
        foreach (string? path in new string?[] { null, "", "D:", "D:relative", @"\Logs", @"\\server\share", @"\\?\D:\Logs", @"X:\Logs", @"%TEMP%\Logs", @"D:/Logs", @"D:\..\Logs", @"D:\.\Logs", @"D:\\Logs", @"D:\Logs.\Part", "D:\\Logs ", @"D:\CON\Logs", @"D:\nul.txt\logs", @"D:\COM1\Logs", @"D:\LPT9\Logs", @"D:\a?b", @"D:\a*b", @"D:\a:b", @"D:\a|b", "D:\\a\nb", "D:\\a\u0000b", "D:\\a\uD800b", @"D:\setup.log", @"D:\setup.TXT", @"D:\trace.etl", "D:\\" + new string('a', 256), "D:\\" + new string('a', 128) + "\\" + new string('b', 128) })
            Reject(() => PeLogSettings.ValidatePath(path), "invalid PE directory rejected");
        var conflict = Plan(); conflict.UseWorkgroup = true; conflict.WorkgroupName = conflict.ComputerName.ToLowerInvariant(); Reject(() => g.Generate(conflict), "known computer/workgroup collision rejected");
        conflict.UseWorkgroup = false; conflict.WorkgroupName = null!; conflict.PeLogPath = null!; Check(g.Generate(conflict).Length > 0, "disabled retained inputs do not block generation");
        foreach (var arch in new[] { "amd64", "arm64", "x86" })
        foreach (bool group in new[] { false, true })
        foreach (bool logs in new[] { false, true })
        {
            var p = Plan(); p.Architecture = arch; p.UseWorkgroup = group; p.WorkgroupName = "LAB-17"; p.UsePeLogPath = logs; p.PeLogPath = @"D:\Setup Logs\日志";
            string output = Xml(p); var doc = XmlMerge.Read(output); var wg = Nodes(doc, "JoinWorkgroup"); var lp = Nodes(doc, "LogPath");
            Check(wg.Length == (group ? 1 : 0) && lp.Length == (logs ? 1 : 0), "independent native field combinations " + arch + group + logs);
            if (group) Check(wg[0].InnerText == p.WorkgroupName && wg[0].ParentNode!.ParentNode!.Attributes!["processorArchitecture"]!.Value == arch && wg[0].ParentNode!.ParentNode!.ParentNode!.Attributes!["pass"]!.Value == "specialize", "workgroup native value/architecture/pass");
            if (logs) Check(lp[0].InnerText == p.PeLogPath && lp[0].ParentNode!.Attributes!["processorArchitecture"]!.Value == arch && lp[0].ParentNode!.ParentNode!.Attributes!["pass"]!.Value == "windowsPE", "PE log native value/architecture/pass");
            foreach (bool snapshot in new[] { false, true })
            {
                string source = snapshot ? output : Strip(output); var restored = XmlPlanImport.Import(source, g);
                Check(restored.UseWorkgroup == group && restored.UsePeLogPath == logs && (!group || restored.WorkgroupName == p.WorkgroupName) && (!logs || restored.PeLogPath == p.PeLogPath), "actual XML restores both fields snapshot=" + snapshot);
                Check(Same(source, Xml(restored)), "unchanged native XML roundtrip snapshot=" + snapshot);
            }
        }
        var both = Plan(); both.UseWorkgroup = true; both.WorkgroupName = "LAB-17"; both.UsePeLogPath = true; both.PeLogPath = @"D:\Logs";
        string original = Xml(both);
        foreach (bool secrets in new[] { false, true })
        {
            var copy = PlanStore.Deserialize(PlanStore.Serialize(both, secrets)); Check(copy.UseWorkgroup && copy.WorkgroupName == "LAB-17" && copy.UsePeLogPath && copy.PeLogPath == @"D:\Logs", "plan keeps names and paths secrets=" + secrets);
        }
        var editing = XmlPlanImport.Import(original, g); editing.WorkgroupName = "NEW-TEAM"; editing.PeLogPath = @"E:\SetupLogs";
        var changed = XmlMerge.Read(Xml(editing)); Check(Nodes(changed, "JoinWorkgroup").Single().InnerText == "NEW-TEAM" && Nodes(changed, "LogPath").Single().InnerText == @"E:\SetupLogs", "recognized imports support editing both fields");
        editing.UseWorkgroup = false; changed = XmlMerge.Read(Xml(editing)); Check(Nodes(changed, "JoinWorkgroup").Length == 0 && Nodes(changed, "LogPath").Length == 1, "cancel workgroup preserves PE log setting");
        editing.UsePeLogPath = false; changed = XmlMerge.Read(Xml(editing)); Check(Nodes(changed, "JoinWorkgroup").Length == 0 && Nodes(changed, "LogPath").Length == 0, "cancel both recognized fields");
        var reopen = XmlPlanImport.Import(Xml(editing), g); Check(!reopen.UseWorkgroup && !reopen.ImportedXml!.WorkgroupReadOnly && !Xml(editing).Contains("Microsoft-Windows-UnattendedJoin"), "cancelled workgroup leaves no empty component on reimport"); reopen.UseWorkgroup=true;reopen.WorkgroupName="REOPEN-17";Check(Xml(reopen).Contains("REOPEN-17"),"cancelled then reimported workgroup can be enabled again");
        var optional = XmlMerge.Read(Strip(original)); Nodes(optional, "JoinWorkgroup").Single().ParentNode!.ParentNode!.Attributes!.RemoveNamedItem("versionScope"); var optionalPlan = XmlPlanImport.Import(optional.OuterXml, g); optionalPlan.UseWorkgroup = false; Check(!Xml(optionalPlan).Contains("<JoinWorkgroup>"), "optional component metadata does not prevent cancellation");
        var sibling = XmlMerge.Read(Strip(original)); var setup = Nodes(sibling, "LogPath").Single().ParentNode!; Add(setup, "UnknownSibling17", "retain"); var siblingPlan = XmlPlanImport.Import(sibling.OuterXml, g); siblingPlan.UsePeLogPath = false; var siblingOut = Xml(siblingPlan); Check(siblingOut.Contains("UnknownSibling17") && !siblingOut.Contains("<LogPath>"), "cancel log directory preserves unrelated Setup sibling");
        foreach (string kind in new[] { "duplicate", "domain", "credentials", "extra", "attribute", "nested", "wrongPass", "foreign", "badValue", "badComponent", "componentSibling", "duplicateComponent" })
        {
            var d = XmlMerge.Read(Strip(original)); var n = Nodes(d, "JoinWorkgroup").Single(); var id = (XmlElement)n.ParentNode!; var c = (XmlElement)id.ParentNode!;
            switch (kind)
            {
                case "duplicate": id.AppendChild(n.CloneNode(true)); break;
                case "domain": Add(id, "JoinDomain", "example.invalid"); break;
                case "credentials": Add(Add(id, "Credentials"), "Password", "SyntheticOnly17"); break;
                case "extra": Add(id, "TimeoutPeriodInMinutes", "15"); break;
                case "attribute": n.SetAttribute("extra", "true"); break;
                case "nested": n.InnerXml = "<Unknown xmlns='" + XmlMerge.Namespace + "'>text</Unknown>"; break;
                case "wrongPass": c.ParentNode!.RemoveChild(c); var stage = d.DocumentElement!.ChildNodes.OfType<XmlElement>().Single(n=>n.GetAttribute("pass")=="auditUser"); stage.AppendChild(c); break;
                case "foreign": id.RemoveChild(n); var other = d.CreateElement("JoinWorkgroup", "urn:unknown"); other.InnerText = "TEAM"; id.AppendChild(other); break;
                case "badValue": n.InnerText = "中文工作组"; break;
                case "badComponent": c.SetAttribute("language", "wrong"); break;
                case "componentSibling": Add(c, "UnknownSibling", "retain"); break;
                case "duplicateComponent": c.ParentNode!.AppendChild(c.CloneNode(true)); break;
            }
            var p = XmlPlanImport.Import(d.OuterXml, g); Check(p.ImportedXml!.WorkgroupReadOnly && !p.UseWorkgroup && p.ImportedXml.Notices.Contains(WorkgroupSettings.ReadOnlyNotice), "workgroup ambiguity explicit read-only: " + kind);
            Check(Same(d.OuterXml, Xml(p)), "unknown workgroup content survives: " + kind); p.ComputerName = "OTHER17"; if(kind=="duplicateComponent")Reject(()=>g.Generate(p), "duplicate components prevent ambiguous unrelated merge"); else Check(Xml(p).Contains("OTHER17"), "unrelated edit preserves unknown join config: " + kind); p.UseWorkgroup = true; p.WorkgroupName = "TEAM"; Reject(() => g.Generate(p), "unknown join cannot be overwritten: " + kind);
        }
        foreach (string kind in new[] { "duplicate", "attribute", "nested", "wrongParent", "foreign", "badValue", "componentMeta", "customPe", "duplicateSetup" })
        {
            var d = XmlMerge.Read(Strip(original)); var n = Nodes(d, "LogPath").Single(); var c = (XmlElement)n.ParentNode!;
            switch (kind)
            {
                case "duplicate": c.AppendChild(n.CloneNode(true)); break;
                case "attribute": n.SetAttribute("extra", "yes"); break;
                case "nested": n.InnerXml = "<Unknown xmlns='" + XmlMerge.Namespace + "'/>"; break;
                case "wrongParent": c.RemoveChild(n); Add(c, "Unknown").AppendChild(n); break;
                case "foreign": c.RemoveChild(n); var other = d.CreateElement("LogPath", "urn:unknown"); other.InnerText = @"D:\Logs"; c.AppendChild(other); break;
                case "badValue": n.InnerText = @"\\server\share"; break;
                case "componentMeta": c.SetAttribute("language", "wrong"); break;
                case "customPe": var run = Add(c, "RunSynchronous"); var cmd = Add(run, "RunSynchronousCommand"); Add(cmd, "Order", "499"); Add(cmd, "Path", @"cmd.exe /c X:\custom-install.cmd"); break;
                case "duplicateSetup": c.ParentNode!.AppendChild(c.CloneNode(true)); break;
            }
            var p = XmlPlanImport.Import(d.OuterXml, g); Check(p.ImportedXml!.PeLogReadOnly && !p.UsePeLogPath && p.ImportedXml.Notices.Contains(PeLogSettings.ReadOnlyNotice), "PE log ambiguity explicit read-only: " + kind);
            if(p.ImportedXml!.RequiresDiskReview){Check(!p.ConfirmImportedXmlRisk,"custom PE still requires explicit risk review");p.ConfirmImportedXmlRisk=true;} Check(Same(d.OuterXml, Xml(p)), "unknown PE log content survives: " + kind); p.UsePeLogPath = true; p.PeLogPath = @"D:\NewLogs"; Reject(() => g.Generate(p), "unknown PE log cannot be overwritten: " + kind);
        }
        var migrated = XmlPlanImport.Import(original, g); migrated.ComputerName = "PENDING17"; migrated.Architecture = "arm64";
        var oldBase = Plan(); string oldBaseXml = Encoding.UTF8.GetString(g.GenerateStandalone(oldBase));
        var json = JsonNode.Parse(PlanStore.Serialize(migrated, true))!; foreach (var f in new[] { "UseWorkgroup", "WorkgroupName", "UsePeLogPath", "PeLogPath" }) json.AsObject().Remove(f);
        json["ImportedXml"]!["WorkgroupImportVersion"] = 0; json["ImportedXml"]!["PeLogImportVersion"] = 0; json["ImportedXml"]!["BaselineXml"] = oldBaseXml;
        var migratedPlan = PlanStore.Deserialize(json.ToJsonString()); Check(migratedPlan.UseWorkgroup && migratedPlan.WorkgroupName == "LAB-17" && migratedPlan.UsePeLogPath && migratedPlan.PeLogPath == @"D:\Logs" && migratedPlan.ComputerName == "PENDING17" && migratedPlan.Architecture == "arm64", "missing old fields migrate without dropping pending name/architecture");
        Check(Xml(migratedPlan).Contains("PENDING17"), "migrated editing baseline can export pending changes");
        var ambiguousJson = JsonNode.Parse(PlanStore.Serialize(XmlPlanImport.Import(original, g), true))!; ambiguousJson["ImportedXml"]!["WorkgroupImportVersion"] = 0; ambiguousJson["UseWorkgroup"] = false;
        var ambiguous = PlanStore.Deserialize(ambiguousJson.ToJsonString()); Check(!ambiguous.UseWorkgroup && ambiguous.ImportedXml!.Blockers.Any(n => n.Contains("工作组编辑基准")), "ambiguous old baseline requests reimport without overwriting explicit choice"); Reject(() => g.Generate(ambiguous), "unmigrated baseline blocks unsafe export");
        var risk = Plan(); risk.ConfirmWipeDisk = true; risk.UsePeLogPath = true; Check(!risk.ConfirmWipeDisk, "enabling PE logs clears disk consent"); risk.ConfirmWipeDisk = true; risk.PeLogPath = @"D:\Logs"; Check(!risk.ConfirmWipeDisk, "changing PE path clears disk consent"); risk.ConfirmWipeDisk = true; risk.PeLogPath = @"D:\Logs"; Check(risk.ConfirmWipeDisk, "unchanged path does not invalidate consent");
        var rec = Plan(); rec.UseWorkgroup = rec.UsePeLogPath = true; rec.WorkgroupName = "TEAM"; rec.PeLogPath = @"D:\Logs"; Recommendations.Apply(rec, "wired"); Check(rec.UseWorkgroup && rec.WorkgroupName == "TEAM" && rec.UsePeLogPath && rec.PeLogPath == @"D:\Logs", "recommendations preserve both installation choices");
        var vm = new MainViewModel { Plan = both }; vm.Plan.UseWorkgroup = false; Check(!vm.IsWorkgroup && vm.WorkgroupSummary.Contains("不写入"), "workgroup editor and summary follow enabled state"); vm.Plan.UseWorkgroup = true; vm.Plan.UsePeLogPath = false; Check(vm.IsWorkgroup && !vm.IsPeLog && vm.PeLogSummary.Contains("默认"), "two editor states remain independent");
        vm.Plan.UsePeLogPath = true; Check(vm.HelpTips["workgroup"].Body.Contains("LAB-17") && vm.HelpTips["pelog"].Body.Contains(@"D:\Logs"), "dynamic help reflects current name and path");
        var sections = SummaryPresentation.FromText(Recommendations.Summary(both)); Check(sections.Sections.Single(s => s.Kind == "network").Rows.Any(n => n.SourceLabel == "工作组") && sections.Sections.Single(s => s.Kind == "protection").Rows.Any(n => n.SourceLabel == "PE 日志目录"), "both summaries appear in appropriate groups");
        Check(SettingsSearchCatalog.Search("JoinWorkgroup", 5).Any(n => n.Target == "WorkgroupCheck") && SettingsSearchCatalog.Search("LogPath", 3).Any(n => n.Target == "PeLogEditor"), "both features have scoped search targets");
        var noFields = Plan(); noFields.WorkgroupName = "RetainedDisabled17"; noFields.PeLogPath = @"D:\RetainedDisabled17"; var snapshotComment=XmlMerge.Read(Xml(noFields)).SelectNodes("//comment()")!.Cast<XmlComment>().Single(c=>c.Value!.StartsWith("UnattendLocal:v1 ")).Value!;var snapshotJson=JsonNode.Parse(Encoding.UTF8.GetString(Convert.FromBase64String(snapshotComment.Split(' ',3)[2])))!;Check(snapshotJson["WorkgroupName"]!.GetValue<string>()=="" && snapshotJson["PeLogPath"]!.GetValue<string>()=="" && PlanStore.Serialize(noFields, false).Contains("RetainedDisabled17"), "disabled values stay in saved plans but not XML restoration notes");
        var domainBase = Plan(); domainBase.AccountMode = "安装时创建本地账户"; var domainDoc = XmlMerge.Read(Strip(Xml(domainBase))); var s = domainDoc.DocumentElement!.ChildNodes.OfType<XmlElement>().Single(n => n.GetAttribute("pass") == "specialize"); var comp = Add(s, "component");
        foreach (var a in new Dictionary<string, string> { ["name"] = "Microsoft-Windows-UnattendedJoin", ["processorArchitecture"] = "amd64", ["publicKeyToken"] = "31bf3856ad364e35", ["language"] = "neutral", ["versionScope"] = "nonSxS" }) comp.SetAttribute(a.Key, a.Value);
        var identification = Add(comp, "Identification"); Add(identification, "JoinDomain", "example.invalid"); Add(Add(identification, "Credentials"), "Password", "SyntheticDomainCredential17"); Add(identification, "MachinePassword", "SyntheticMachineCredential17"); Add(Add(identification, "Provisioning"), "AccountData", "SyntheticProvisioning17");
        var domainPlan = XmlPlanImport.Import(domainDoc.OuterXml, g); Check(domainPlan.ImportedXml!.WorkgroupReadOnly && Same(domainDoc.OuterXml, Xml(domainPlan)), "domain join is preserved without presenting an editable workgroup");
        string preview = GeneratorService.Preview(g.Generate(domainPlan)); Check(!preview.Contains("SyntheticDomainCredential17") && !preview.Contains("SyntheticMachineCredential17") && !preview.Contains("SyntheticProvisioning17") && preview.Contains("example.invalid"), "domain password, machine password and provisioning payload are redacted only in preview");
        var redactedDomain = XmlPlanImport.Import(preview.Split('\n', 2)[1], g);
        Check(redactedDomain.ImportedXml!.SourceXml.Contains("[域加入凭据已遮蔽]") && redactedDomain.ImportedXml.Blockers.Length > 0, "redacted domain credentials are retained for review");
        Reject(() => g.Generate(redactedDomain), "redacted domain credentials cannot be exported");
        Check(!PlanStore.Serialize(domainPlan, false).Contains("SyntheticDomainCredential17") && Xml(domainPlan).Contains("SyntheticDomainCredential17"), "omit-secrets plan excludes original credentials while full export preserves them");

        string Specialize(string xml) => Nodes(XmlMerge.Read(xml), "File")
            .Single(file => file.GetAttribute("path").EndsWith(@"\Specialize.ps1", StringComparison.OrdinalIgnoreCase)).InnerText;
        foreach (string architecture in new[] { "amd64", "arm64", "x86" })
        foreach (bool peersOff in new[] { false, true })
        foreach (bool animationOff in new[] { false, true })
        {
            var policy = Plan();
            policy.Architecture = architecture;
            policy.DisableDeliveryOptimizationPeers = peersOff;
            policy.DisableFirstLogonAnimation = animationOff;
            string output = Xml(policy);
            string script = Specialize(output);
            Check(script.Contains("/v DODownloadMode /t REG_DWORD /d 0 /f;") == peersOff &&
                script.Contains("/v EnableFirstLogonAnimation /t REG_DWORD /d 0 /f;") == animationOff,
                "the optional specialize policies are generated independently");
            var importedPolicy = XmlPlanImport.Import(Strip(output), g);
            Check(importedPolicy.DisableDeliveryOptimizationPeers == peersOff && importedPolicy.DisableFirstLogonAnimation == animationOff &&
                Same(output, Xml(importedPolicy)), "native policy commands import without a snapshot");
            var savedPolicy = PlanStore.Deserialize(PlanStore.Serialize(policy, false));
            Check(savedPolicy.DisableDeliveryOptimizationPeers == peersOff && savedPolicy.DisableFirstLogonAnimation == animationOff,
                "policy choices survive saving without credentials");
        }

        var originalPolicy = Plan();
        originalPolicy.DisableDeliveryOptimizationPeers = originalPolicy.DisableFirstLogonAnimation = true;
        var importedPolicies = XmlPlanImport.Import(Strip(Xml(originalPolicy)), g);
        importedPolicies.ComputerName = "POLICY-EDIT";
        var oldPolicyJson = JsonNode.Parse(PlanStore.Serialize(importedPolicies, true))!.AsObject();
        oldPolicyJson.Remove(nameof(InstallPlan.DisableDeliveryOptimizationPeers));
        oldPolicyJson.Remove(nameof(InstallPlan.DisableFirstLogonAnimation));
        oldPolicyJson["ImportedXml"]!["BaselineXml"] = Encoding.UTF8.GetString(g.GenerateImportBaseline(Plan()));
        var restoredPolicy = PlanStore.Deserialize(oldPolicyJson.ToJsonString());
        Check(restoredPolicy.DisableDeliveryOptimizationPeers && restoredPolicy.DisableFirstLogonAnimation &&
            restoredPolicy.ComputerName == "POLICY-EDIT", "old imported JSON recovers both recognized options and retains pending edits");
        restoredPolicy.DisableDeliveryOptimizationPeers = false;
        string editedPolicy = Xml(restoredPolicy);
        Check(!Specialize(editedPolicy).Contains("DODownloadMode") && Specialize(editedPolicy).Contains("EnableFirstLogonAnimation") &&
            Nodes(XmlMerge.Read(editedPolicy), "ComputerName").Any(n => n.InnerText == "POLICY-EDIT"),
            "editing a recovered option removes only its policy");

        var custom = XmlMerge.Read(Strip(Xml(originalPolicy)));
        var customStage = Nodes(custom, "File").Single(file => file.GetAttribute("path").EndsWith(@"\Specialize.ps1"));
        string line = customStage.InnerText.Split('\n').Single(text => text.Contains("DODownloadMode"));
        customStage.InnerText = customStage.InnerText.Replace(line, "\t\tif ($false) { " + line.Trim() + " }");
        var importedCustom = XmlPlanImport.Import(custom.OuterXml, g);
        Check(!importedCustom.DisableDeliveryOptimizationPeers && importedCustom.DisableFirstLogonAnimation &&
            Specialize(Xml(importedCustom)) == customStage.InnerText, "ambiguous delivery command remains in the original script");
        importedCustom.DisableDeliveryOptimizationPeers = true;
        Reject(() => g.Generate(importedCustom), "a UI policy cannot overwrite an ambiguous imported command");
        Check(g.ReviewImportedXml(importedCustom).RegistryEdits[nameof(InstallPlan.DisableDeliveryOptimizationPeers)].Contains("Specialize.ps1"),
            "the blocking policy conflict identifies the original script");

        const string oldMenu = "86ca1aa0-34aa-4e8b-a509-50c905bae2a2";
        const string newMenu = "51668040-5e31-4023-bbe3-149163bd80f1";
        XmlElement UserOnce(XmlDocument doc) => Nodes(doc, "File")
            .Single(file => file.GetAttribute("path").EndsWith(@"\UserOnce.ps1", StringComparison.OrdinalIgnoreCase));
        string LegacyMenuXml(string xml)
        {
            var doc = XmlMerge.Read(xml);
            var stage = UserOnce(doc);
            var lines = stage.InnerText.Replace("\r\n", "\n").Split('\n').ToList();
            int start = lines.FindIndex(line => line.Contains("CurrentBuildNumber"));
            string command = "\t\t" + lines.Single(line => line.Contains(oldMenu)).Trim();
            lines.RemoveRange(start - 1, 5);
            lines.Insert(start - 1, command);
            stage.InnerText = string.Join('\n', lines);
            return doc.OuterXml;
        }
        var menu = Plan();
        Check(!menu.ClassicContextMenu && !Xml(menu).Contains(oldMenu) && !Xml(menu).Contains(newMenu),
            "classic menu stays off by default");
        menu.ClassicContextMenu = true;
        menu.LaunchToThisPC = true;
        string currentMenuXml = Xml(menu);
        string currentMenuScript = UserOnce(XmlMerge.Read(currentMenuXml)).InnerText;
        Check(currentMenuScript.Contains("InstallationType -eq 'Client'") &&
            currentMenuScript.Contains("CurrentBuildNumber -ge 22000") &&
            currentMenuScript.Split('\n').Count(line => line.Contains(oldMenu)) == 1 &&
            currentMenuScript.Split('\n').Count(line => line.Contains(newMenu)) == 1,
            "current classic menu writes both per-user overrides inside the Windows 11 client guard");
        var currentMenu = XmlPlanImport.Import(Strip(currentMenuXml), g);
        Check(currentMenu.ClassicContextMenu && Same(currentMenuXml, Xml(currentMenu)), "current classic menu imports without its snapshot");
        foreach (bool snapshot in new[] { false, true })
        {
            var legacyMenu = XmlMerge.Read(LegacyMenuXml(Strip(currentMenuXml)));
            if (snapshot) XmlPlanImport.AddSnapshot(legacyMenu, menu);
            var importedMenu = XmlPlanImport.Import(legacyMenu.OuterXml, g);
            Check(importedMenu.ClassicContextMenu && importedMenu.LaunchToThisPC &&
                !importedMenu.ImportedXml!.SourceXml.Contains(newMenu), "legacy native classic menu imports as selected");
            string upgraded = UserOnce(XmlMerge.Read(Xml(importedMenu))).InnerText;
            Check(upgraded == currentMenuScript, "export upgrades only the recognized legacy menu block");

            var importedState = importedMenu.ImportedXml!;
            importedState.BaselineXml = LegacyMenuXml(importedState.BaselineXml);
            var savedMenu = PlanStore.Deserialize(PlanStore.Serialize(importedMenu, true));
            Check(savedMenu.ClassicContextMenu && UserOnce(XmlMerge.Read(Xml(savedMenu))).InnerText == currentMenuScript,
                "older JSON baselines gain the updated classic menu script on export");
            savedMenu.ClassicContextMenu = false;
            string disabled = UserOnce(XmlMerge.Read(Xml(savedMenu))).InnerText;
            Check(!disabled.Contains(oldMenu) && !disabled.Contains(newMenu) && disabled.Contains("-Name 'LaunchTo'"),
                "unchecking an imported classic menu removes both writes and preserves other per-user settings");
        }
        var menuOnly = Plan();
        menuOnly.ClassicContextMenu = true;
        var oldMenuOnly = XmlPlanImport.Import(LegacyMenuXml(Strip(Xml(menuOnly))), g);
        oldMenuOnly.ClassicContextMenu = false;
        Check(!Xml(oldMenuOnly).Contains("UserOnce.ps1"), "cancelling the only classic menu action removes the generated runner");

        var unknownMenu = XmlMerge.Read(LegacyMenuXml(Strip(currentMenuXml)));
        var unknownStage = UserOnce(unknownMenu);
        unknownStage.InnerText = unknownStage.InnerText.Replace(oldMenu, newMenu, StringComparison.Ordinal);
        var ambiguousMenu = XmlPlanImport.Import(unknownMenu.OuterXml, g);
        Check(!ambiguousMenu.ClassicContextMenu && UserOnce(XmlMerge.Read(Xml(ambiguousMenu))).InnerText == unknownStage.InnerText,
            "a non-native single-key override survives import without being marked as enabled");
        ambiguousMenu.ClassicContextMenu = true;
        try { _ = g.Generate(ambiguousMenu); throw new InvalidOperationException("Overlapping classic menu scripts passed export."); }
        catch (ConfigurationValidationException error)
        {
            Check(error.Field == nameof(InstallPlan.ClassicContextMenu) &&
                ConfigurationErrorLocation.FromException(error)?.Setting.Target == "SettingAnchor146",
                "overlapping classic menu scripts point back to the setting");
        }

        const string pinProvider = "Set-ItemProperty -LiteralPath $key -Name 'ConfigureStartPins_ProviderSet' -Value 1 -Type 'DWord';";
        const string writePins = "Set-ItemProperty -LiteralPath $key -Name 'ConfigureStartPins' -Value $json -Type 'String';";
        const string pinPath = @"C:\Windows\Setup\Scripts\SetStartPins.ps1";
        const string customPins = """{"pinnedList":[{"packagedAppId":"windows.immersivecontrolpanel_cw5n1h2txyewy!microsoft.windows.immersivecontrolpanel"},{"desktopAppId":"Microsoft.Windows.Explorer"}]}""";
        XmlElement PinFile(XmlDocument doc) => Nodes(doc, "File").Single(file => file.GetAttribute("path") == pinPath);
        string OldPins(string xml)
        {
            var doc = XmlMerge.Read(xml);
            var helper = PinFile(doc);
            helper.InnerText = helper.InnerText.ReplaceLineEndings("\n").Replace("\n" + pinProvider, "", StringComparison.Ordinal);
            return doc.OuterXml;
        }
        var pinPlan = Plan();
        Check(!Xml(pinPlan).Contains("SetStartPins.ps1") && !Xml(pinPlan).Contains("ConfigureStartPins_ProviderSet"),
            "Windows defaults omit the Start pins helper and provider override");
        foreach (string mode in new[] { "移除全部固定应用", ShellSettings.CustomJson })
        {
            pinPlan.StartPinsMode = mode;
            pinPlan.StartPinsJson = customPins;
            string expectedJson = mode == ShellSettings.CustomJson ? customPins : """{"pinnedList":[]}""";
            var current = XmlMerge.Read(Strip(Xml(pinPlan)));
            string script = PinFile(current).InnerText.ReplaceLineEndings("\n").Trim();
            Check(script.StartsWith("$json = '" + expectedJson + "';\n", StringComparison.Ordinal) &&
                script.Contains("Version.Build -lt 20000") && script.EndsWith(writePins + "\n" + pinProvider, StringComparison.Ordinal) &&
                script.IndexOf(pinProvider, StringComparison.Ordinal) == script.LastIndexOf(pinProvider, StringComparison.Ordinal) &&
                Nodes(current, "File").Single(f => f.GetAttribute("path").EndsWith(@"\Specialize.ps1")).InnerText.Contains("& '" + pinPath + "';"),
                "specialize deploys the selected pin layout followed by a single DWORD provider flag: " + mode);
            var legacyPins = XmlPlanImport.Import(OldPins(current.OuterXml), g);
            Check(legacyPins.StartPinsMode == mode && Same(Xml(legacyPins), current.OuterXml),
                "an unmodified historical pin helper upgrades on re-export: " + mode);
            legacyPins.ImportedXml!.BaselineXml = OldPins(legacyPins.ImportedXml.BaselineXml);
            var saved = PlanStore.Deserialize(PlanStore.Serialize(legacyPins, true));
            saved.StartPinsMode = ShellSettings.CustomJson;
            saved.StartPinsJson = """{"pinnedList":[{"desktopAppLink":"C:\\O'Brien\\Example.lnk"}],"applyOnce":false}""";
            string edited = PinFile(XmlMerge.Read(Xml(saved))).InnerText;
            Check(edited.Contains("O''Brien") && edited.Contains(pinProvider), "editing a historical JSON plan updates both the pin list and provider flag");
            saved.StartPinsMode = "使用默认固定应用";
            Check(!Xml(saved).Contains("SetStartPins.ps1"), "switching an imported layout to Windows defaults removes the helper and its invocation");
        }
        var modifiedPins = XmlMerge.Read(OldPins(Strip(Xml(pinPlan))));
        var modifiedHelper = PinFile(modifiedPins);
        modifiedHelper.InnerText = modifiedHelper.InnerText.Replace(writePins, writePins + "\nWrite-Output 'custom action';", StringComparison.Ordinal);
        var importedModified = XmlPlanImport.Import(modifiedPins.OuterXml, g);
        Check(PinFile(XmlMerge.Read(Xml(importedModified))).InnerText == modifiedHelper.InnerText,
            "an imported manually edited pin helper remains intact on re-export");

        foreach (string invalid in new[] { """{"pinnedList":[],"pinnedList":[]}""",
            """{"pinnedList":[{"packagedAppId":"Example.App","PackagedAppId":"Example.Other"}]}""",
            """{"pinnedList":[],"applyOnce":"true"}""" })
        {
            var layout = Plan();
            layout.StartPinsMode = ShellSettings.CustomJson;
            layout.StartPinsJson = invalid;
            try { _ = g.Generate(layout); throw new InvalidOperationException("Ambiguous Start layout passed export."); }
            catch (ConfigurationValidationException error)
            {
                Check(error.Field == nameof(InstallPlan.StartPinsJson), "invalid JSON points to the Start layout editor");
            }
        }
        ShellSettings.ValidateDocument("pins", """{"applyOnce":true,"pinnedList":[]}""");
        ShellSettings.ValidateDocument("pins", """{"applyOnce":false,"pinnedList":[{"packagedAppId":"Example.App"}]}""");
        Check(true, "documented boolean ApplyOnce layouts pass validation");
        return count;
    }
}
