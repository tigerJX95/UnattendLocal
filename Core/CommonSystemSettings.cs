using UnattendLocal.Localization;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Xml;

namespace UnattendLocal.Core;

public static class CommonSystemSettings
{
    public record Item(string Property, string Label, string File, string[] Commands);
    public static IReadOnlyList<Item> Items { get; } = new Item[]
    {
        new(nameof(InstallPlan.DisableAutomaticRestartSignOn), UiText.Source("text.9328734717b0"), "Specialize.ps1", [
            "reg.exe add \"HKLM\\Software\\Microsoft\\Windows\\CurrentVersion\\Policies\\System\" /v \"DisableAutomaticRestartSignOn\" /t REG_DWORD /d 1 /f;"
        ]),
        new(nameof(InstallPlan.PreventDeviceMetadataFromNetwork), UiText.Source("text.e107f7886578"), "Specialize.ps1", [
            "reg.exe add \"HKLM\\Software\\Microsoft\\Windows\\CurrentVersion\\Device Metadata\" /v \"PreventDeviceMetadataFromNetwork\" /t REG_DWORD /d 1 /f;"
        ]),
        new(nameof(InstallPlan.DisableCoInstallers), UiText.Source("v170.co.label"), "Specialize.ps1", [
            "reg.exe add \"HKLM\\Software\\Microsoft\\Windows\\CurrentVersion\\Device Installer\" /v \"DisableCoInstallers\" /t REG_DWORD /d 1 /f;"
        ]),
        new(nameof(InstallPlan.DeleteWindowsOld), UiText.Source("text.1fa60cde8f71"), "FirstLogon.ps1", [
            "cmd.exe /c \"rmdir C:\\Windows.old\";"
        ])
    };
    private static bool Device(Item item) => item.Property is
        nameof(InstallPlan.PreventDeviceMetadataFromNetwork) or nameof(InstallPlan.DisableCoInstallers);

    // A marker in an unrelated payload must never become a writable native switch.
    // Both the legacy two-line block and the individual native blocks are valid.
    private static void ReadDevices(XmlDocument doc, List<string> notes, Dictionary<string, (bool, bool)> result)
    {
        var items = Items.Where(Device).ToArray();
        string combined = string.Join('\n', items.Select(i => i.Commands.Single()));
        var payloads = doc.SelectNodes("//*[local-name()='File' or local-name()='Path' or local-name()='CommandLine' or local-name()='ExtractScript']")!
            .OfType<XmlElement>().Select(f => f.InnerText).ToArray();
        string[]? blocks = null;
        foreach (var item in items)
        {
            int count = 0;
            foreach (var text in payloads)
            {
                int at = text.IndexOf(item.Property, StringComparison.OrdinalIgnoreCase);
                if (at < 0) continue;
                if (++count > 1 || text.IndexOf(item.Property, at + item.Property.Length, StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    count = 2;
                    break;
                }
            }
            bool enabled = count == 1 && NativeScriptPipeline.HasNativeStage(doc, item.File) &&
                (blocks ??= AdditionalSetupSettings.KnownBlocks(doc, item.File))
                .Any(b => b == item.Commands.Single() || b == combined);
            bool ambiguous = count != 0 && !enabled;
            result[item.Property] = (enabled, ambiguous);
            if (ambiguous) notes.Add(UiText.Concat([item.Label, UiText.Source("text.eac899d61077")], [false, false]));
        }
    }

    private static string Normalize(string line) => Regex.Replace(line.Trim(), @"\s+", " ");
    private static Dictionary<string, (bool Enabled, bool Ambiguous)> Read(XmlDocument doc, List<string> notes)
    {
        var files = doc.SelectNodes("//*[local-name()='File']")!.Cast<XmlElement>().ToArray();
        var result = new Dictionary<string, (bool Enabled, bool Ambiguous)>();
        ReadDevices(doc, notes, result);
        foreach (var item in Items.Where(i => !Device(i)))
        {
            var matches = files.Where(f => f.GetAttribute("path").Equals("C:\\Windows\\Setup\\Scripts\\" + item.File, StringComparison.OrdinalIgnoreCase)).ToArray();
            var lines = matches.SelectMany(f => f.InnerText.Replace("\r\n", "\n").Split('\n')).Select(Normalize).ToArray();
            var markers = item.Property switch
            {
                nameof(InstallPlan.DisableAutomaticRestartSignOn) => new[] { "DisableAutomaticRestartSignOn" },
                _ => new[] { "Windows.old" }
            };
            var relevant = lines.Where(l =>
                (l.StartsWith("reg.exe ", StringComparison.OrdinalIgnoreCase) || l.StartsWith("cmd.exe /c ", StringComparison.OrdinalIgnoreCase)) &&
                markers.Any(m => l.Contains(m, StringComparison.OrdinalIgnoreCase))).ToArray();
            // Require the known complete command group. Partial or altered payloads remain untouched.
            bool enabled = matches.Length == 1 && relevant.Length == item.Commands.Length &&
                item.Commands.All(c => relevant.Count(l => l.Equals(Normalize(c), StringComparison.OrdinalIgnoreCase)) == 1);
            bool ambiguous = relevant.Length > 0 && !enabled;
            result[item.Property] = (enabled, ambiguous);
            if (ambiguous)
                notes.Add(UiText.Concat(new object?[] { item.Label, UiText.Source("text.eac899d61077") },new bool[]{false,false}));
        }
        return result;
    }
    public static Dictionary<string, bool> Inspect(XmlDocument doc, List<string> notes) =>
        Read(doc, notes).ToDictionary(pair => pair.Key, pair => pair.Value.Enabled);
    public static void ValidateImported(InstallPlan plan, XmlDocument source)
    {
        var states = Read(source, new());
        foreach (var item in Items)
            if (states[item.Property].Ambiguous && (bool)typeof(InstallPlan).GetProperty(item.Property)!.GetValue(plan)!)
                throw new ArgumentException(UiText.Concat(new object?[] { item.Label, UiText.Source("text.53e322edd701") },new bool[]{false,false}));
    }
    public static void ReadIntoPlan(XmlDocument doc, InstallPlan plan, List<string> notes)
    {
        foreach (var pair in Inspect(doc, notes))
            typeof(InstallPlan).GetProperty(pair.Key)!.SetValue(plan, pair.Value);
    }
    public static string Summary(InstallPlan p) =>
        UiText.Join("", new[]
        {
            UiText.Format("message.28dada809aea", UiText.Source(p.DisableAutomaticRestartSignOn ? "text.c957b98168df" : "text.4e9901953ce4")),
            UiText.Format("message.c4a29ec48706", UiText.Source(p.PreventDeviceMetadataFromNetwork ? "text.f7bba1f477ca" : "text.4e9901953ce4")),
            UiText.Format("v170.co.summary", UiText.Source(p.DisableCoInstallers ? "v170.co.on" : "text.4e9901953ce4")),
            UiText.Format("message.b0b34ceecbaa", UiText.Source(p.DeleteWindowsOld ? "text.e3c3a8f4b07c" : "text.44d62c15f116"))
        });

    public static void NormalizeLoaded(InstallPlan plan, JsonElement json)
    {
        if (plan.ImportedXml is not { OriginalOmitted: false } data || data.SourceXml.Length == 0 || data.BaselineXml.Length == 0)
            return;
        // A saved preference (including an explicit false) takes priority over the original XML.
        // A single native command could not be selected by the old combined switch.
        bool legacy = json.TryGetProperty(nameof(InstallPlan.PreventDeviceApps), out var combined);
        var missing = Items.Where(i => !json.TryGetProperty(i.Property, out _) && (!Device(i) || !legacy)).ToList();
        if (legacy && combined.ValueKind == JsonValueKind.False && Items.Where(Device).All(i => !json.TryGetProperty(i.Property, out _)))
        {
            var review = new List<string>();
            var source = Inspect(XmlMerge.Read(data.SourceXml), review);
            data.Notices = data.Notices.Concat(review).Distinct().ToArray();
            var single = Items.Where(i => Device(i) && source[i.Property]).ToArray();
            if (single.Length == 1 && !Inspect(XmlMerge.Read(data.BaselineXml), new())[single[0].Property])
                missing.Add(single[0]);
        }
        if (missing.Count == 0) return;
        var notes = new List<string>();
        var actual = Inspect(XmlMerge.Read(data.SourceXml), notes);
        var before = JsonSerializer.Deserialize<InstallPlan>(JsonSerializer.Serialize(plan))!;
        before.ImportedXml = null;
        before.ConfirmWipeDisk = before.ConfirmFormatPartition = before.ConfirmDiskScript = true;
        foreach (var item in missing)
            typeof(InstallPlan).GetProperty(item.Property)!.SetValue(plan, actual[item.Property]);
        data.Notices = data.Notices.Concat(notes).Distinct().ToArray();
        if (!missing.Any(i => actual[i.Property])) return;
        var after = JsonSerializer.Deserialize<InstallPlan>(JsonSerializer.Serialize(before))!;
        foreach (var item in missing)
            typeof(InstallPlan).GetProperty(item.Property)!.SetValue(after, actual[item.Property]);
        try
        {
            var service = new GeneratorService();
            var oldXml = Encoding.UTF8.GetString(service.GenerateImportBaseline(before));
            var newXml = XmlMerge.Read(Encoding.UTF8.GetString(service.GenerateImportBaseline(after)));
            data.BaselineXml = XmlMerge.Apply(data.BaselineXml, oldXml, newXml).OuterXml;
        }
        catch (Exception e) when (e is ArgumentException or Schneegans.Unattend.ConfigurationException or XmlException)
        {
            data.Blockers = data.Blockers.Append(UiText.Source("text.ff178253c885")).Distinct().ToArray();
        }
    }
}
