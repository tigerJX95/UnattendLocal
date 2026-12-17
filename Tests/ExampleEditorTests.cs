using System.Text;
using System.Xml.Linq;
using UnattendLocal.Core;
using UnattendLocal.Desktop;

// Keep the inventory tied to all production views, including dialogs outside MainWindow.
internal static class ExampleEditorTests
{
    public static int Run(GeneratorService generator)
    {
        int checks = 0;
        void Check(bool ok, string message)
        {
            if (!ok) throw new Exception("Example editor: " + message);
            checks++;
        }
        string desktop = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../Desktop"));
        XNamespace x = "http://schemas.microsoft.com/winfx/2006/xaml";
        XNamespace local = "clr-namespace:UnattendLocal.Desktop";
        XNamespace ui = "http://schemas.microsoft.com/winfx/2006/xaml/presentation";
        var all = Directory.EnumerateFiles(desktop, "*.xaml", SearchOption.AllDirectories)
            .Where(path => !Path.GetRelativePath(desktop, path).Split(Path.DirectorySeparatorChar).Any(d => d is "bin" or "obj"))
            .SelectMany(path => XDocument.Load(path).Descendants(ui + "TextBox"))
            .Where(e => (string?)e.Attribute("Style") == "{StaticResource ExampleEditor}" || e.Attribute(local + "ExampleText.Value") != null)
            .ToDictionary(e => (string)e.Attribute(x + "Name")!);
        Check(all.Count == 19, "review the full inventory when adding or removing an editor");
        Check((string?)all["QueryBox"].Attribute(local + "ExampleText.AllowCopyExample") == "False", "search guidance is not an example");
        Check(all["StaticIPv6PrefixEditor"].Attribute(local + "ExampleText.Value") == null, "numeric prefix has no sample");
        foreach (var (name, e) in all.Where(pair => pair.Key is not ("QueryBox" or "StaticIPv6PrefixEditor")))
        {
            Check((string?)e.Attribute("Style") == "{StaticResource ExampleEditor}" && e.Attribute(local + "ExampleText.Value") != null, name + " template and sample");
            string text = (string?)e.Attribute("Text") ?? "";
            Check(text.Contains("UpdateSourceTrigger=PropertyChanged") && !text.Contains("Mode=OneWay"), name + " editable binding");
            foreach (var ancestor in e.AncestorsAndSelf())
            {
                string? enabled = (string?)ancestor.Attribute("IsEnabled");
                if (enabled != null)
                    Check(enabled is "{Binding CanEditStaticIPv4}" or "{Binding CanEditPeLog}" or "{Binding IsScriptDisk}", name + " edit permissions");
            }
            Check(!e.AncestorsAndSelf().Any(v => (string?)v.Attribute("IsHitTestVisible") == "False" || (string?)v.Attribute("IsReadOnly") == "True"), name + " input and pointer");
        }
        var style = XDocument.Load(Path.Combine(desktop, "Themes", "Controls.xaml"))
            .Descendants(ui + "Style").Single(s => (string?)s.Attribute(x + "Key") == "ExampleEditor");
        Check(style.Descendants(ui + "ScrollViewer").Any(e => (string?)e.Attribute(x + "Name") == "PART_ContentHost"), "editable template");
        Check(style.Descendants(ui + "DockPanel").Any(e => (string?)e.Attribute(x + "Name") == "Example" && (string?)e.Attribute("IsHitTestVisible") == "False"), "watermark passes pointer events through");
        Check(style.Descendants(ui + "MenuItem").Any(e => (string?)e.Attribute("Command") == "{x:Static local:ExampleText.CopyCommand}"
            && ((string?)e.Attribute("CommandParameter"))?.Contains("PlacementTarget") == true), "copy uses the requesting editor");
        string Sample(string name)
        {
            var e = all[name];
            string value = (string)(e.Attribute(local + "ExampleText.CopyValue") ?? e.Attribute(local + "ExampleText.Value"))!;
            Check(value.Length > 0 && value.Length <= (int)e.Attribute("MaxLength")! && !value.StartsWith('{'), name + " paste-ready value");
            return value;
        }
        var p = InstallPlan.New();
        p.Users[0].Password = "EditorTest1!";
        var vm = new MainViewModel { Plan = p };
        p.StaticIPv4Mac = Sample("StaticIPv4MacEditor");
        p.StaticIPv4Address = Sample("StaticIPv4AddressEditor");
        p.StaticIPv4Dns = Sample("StaticIPv4DnsEditor");
        p.StaticIPv4Gateway = Sample("StaticIPv4GatewayEditor");
        vm.StaticIPv4SubnetInput = Sample("StaticIPv4SubnetEditor");
        p.StaticIPv6Address = Sample("StaticIPv6AddressEditor");
        p.StaticIPv6Dns = Sample("StaticIPv6DnsEditor");
        p.StaticIPv6Gateway = Sample("StaticIPv6GatewayEditor");
        p.PeLogPath = Sample("PeLogEditor");
        PeLogSettings.ValidatePath(p.PeLogPath);
        p.TaskbarIconsXml = ShellSettings.TaskbarExample;
        p.StartTilesXml = ShellSettings.TilesExample;
        p.StartPinsJson = ShellSettings.PinsExample;
        ShellSettings.ValidateEditor("taskbar", p.TaskbarIconsXml);
        ShellSettings.ValidateEditor("tiles", p.StartTilesXml);
        ShellSettings.ValidateEditor("pins", p.StartPinsJson);
        Check(!vm.IsStaticIP && !vm.IsPeLog && !vm.IsCustomTaskbar && !vm.IsCustomTiles && !vm.IsCustomPins, "editing does not enable deployment");
        var saved = PlanStore.Deserialize(PlanStore.Serialize(p, true));
        Check(saved.StaticIPv4Mac == p.StaticIPv4Mac && saved.StaticIPv6Address == p.StaticIPv6Address
            && saved.PeLogPath == p.PeLogPath && saved.StartPinsJson == p.StartPinsJson, "JSON keeps drafts");
        foreach (var (v4, v6) in new[] { (false, false), (true, false), (false, true), (true, true) })
        {
            p.UseStaticIPv4 = v4;
            p.UseStaticIPv6 = v6;
            string xml = Encoding.UTF8.GetString(generator.Generate(p));
            Check(xml.Contains(p.StaticIPv4Mac) == (v4 || v6) && xml.Contains(p.StaticIPv4Address + "/24") == v4
                && xml.Contains(p.StaticIPv6Address + "/64") == v6 && !xml.Contains(p.PeLogPath), "deployment uses selected protocols only");
            var snapshot = XDocument.Parse(xml).DescendantNodes().OfType<XComment>().Single(c => c.Value.StartsWith("UnattendLocal:v1 "));
            string json = Encoding.UTF8.GetString(Convert.FromBase64String(snapshot.Value.Split(' ')[^1]));
            var copy = PlanStore.Deserialize(json);
            Check(copy.StaticIPv4Mac == (v4 || v6 ? p.StaticIPv4Mac : ""), "MAC included in recovery data only for active networks");
            Check(copy.StaticIPv4Address == (v4 ? p.StaticIPv4Address : "") && copy.StaticIPv4Dns == (v4 ? p.StaticIPv4Dns : "")
                && copy.StaticIPv4Gateway == (v4 ? p.StaticIPv4Gateway : "") && copy.UseStaticIPv4SubnetMask == v4, "IPv4 snapshot");
            Check(copy.StaticIPv6Address == (v6 ? p.StaticIPv6Address : "") && copy.StaticIPv6Dns == (v6 ? p.StaticIPv6Dns : "")
                && copy.StaticIPv6Gateway == (v6 ? p.StaticIPv6Gateway : ""), "IPv6 snapshot");
            Check(copy.PeLogPath == "" && copy.StartPinsJson == "" && copy.StartTilesXml == "" && copy.TaskbarIconsXml == "", "no inactive paths or layouts in recovery data");
        }
        p.UseStaticIPv4 = p.UseStaticIPv6 = false;
        p.StaticIPv4Mac = "incomplete";
        p.PeLogPath = "invalid";
        p.StartPinsJson = "{";
        Check(!Encoding.UTF8.GetString(generator.Generate(p)).Contains("incomplete"), "unfinished drafts do not block export");
        p.ImportedXml = new ImportedXml { StaticIPv4ReadOnly = true, PeLogReadOnly = true };
        Check(!vm.CanEditStaticIPv4 && !vm.CanEditPeLog, "imported read-only settings stay protected");
        Check(DiskScriptSettings.Lines(DiskScriptSettings.Example).Length > 0, "DiskPart example");
        _ = ComputerNamingSettings.Build(new InstallPlan { ComputerNameMode = ComputerNamingSettings.Script, ComputerNameScript = ComputerNamingSettings.Example });
        _ = ImageBackgroundSettings.ValidateScript(ImageBackgroundSettings.DesktopExample, "desktop");
        _ = ImageBackgroundSettings.ValidateScript(ImageBackgroundSettings.LockExample, "lock");
        var scripts = InstallPlan.New();
        foreach (var row in new[] { new ScriptEntry { Type = "Cmd" }, new ScriptEntry { Phase = "FirstLogon", Type = "Ps1" } })
        {
            Check(row.HasCopyableExample, "real script example");
            row.Content = row.Example;
            scripts.Scripts.Add(row);
        }
        _ = CustomScripts.Build(scripts);
        Check(!new ScriptEntry().HasCopyableExample, "guide-only text is not executable");
        return checks;
    }
}
