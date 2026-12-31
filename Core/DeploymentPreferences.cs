using System.Xml;
using Schneegans.Unattend;
using UnattendLocal.Localization;

namespace UnattendLocal.Core;

// Use the generator's extraction and logon pipeline. Stable names keep built-in
// settings separate from numbered user scripts across edits and XML round trips.
internal sealed class DeploymentPreferences
{
    private const string Root = @"C:\Windows\Setup\Scripts\";
    private const string Extensions = "https://schneegans.de/windows/unattend-generator/";
    private sealed record Feature(string Name, ScriptPhase Phase, Func<InstallPlan, string?> Build,
        Func<InstallPlan, string, bool> Read, Action<InstallPlan> Clear)
    {
        public string Path => Root + "UL-" + Name + ".ps1";
        public string Stage => Phase switch
        {
            ScriptPhase.System => "Specialize.ps1",
            ScriptPhase.DefaultUser => "DefaultUser.ps1",
            ScriptPhase.FirstLogon => "FirstLogon.ps1",
            ScriptPhase.UserOnce => "UserOnce.ps1",
            _ => throw new InvalidOperationException()
        };
        public string Call => $"& '{Path}';";
    }
    private static readonly Feature[] Features =
    [
        new("Clipboard", ScriptPhase.System, ClipboardPolicies.BuildScript, ClipboardPolicies.TryImport,
            p => p.ClipboardHistoryPolicy = p.ClipboardSyncPolicy = ClipboardPolicies.Default),
        new("EdgeShortcut", ScriptPhase.System, EdgeShortcut.Build, EdgeShortcut.Read, p => p.PreventEdgeDesktopShortcut = false),
        new("Hibernation", ScriptPhase.System, Hibernation.Build, Hibernation.Read, p => p.DisableHibernation = false),
        new("TaskbarPreferences", ScriptPhase.DefaultUser, TaskbarPreferences.Build, TaskbarPreferences.Read, TaskbarPreferences.Clear),
        new("ExplorerHome", ScriptPhase.UserOnce, ExplorerHome.Build, ExplorerHome.Read, ExplorerHome.Clear),
        new("LidActions", ScriptPhase.FirstLogon, LidActions.BuildScript, LidActions.TryImport,
            p => p.LidAc = p.LidDc = LidActions.Keep),
        new("PowerTimeouts", ScriptPhase.FirstLogon, PowerTimeouts.BuildScript, PowerTimeouts.TryImport, p =>
        {
            p.PowerDisplayAcMinutes = p.PowerDisplayDcMinutes = p.PowerSleepAcMinutes = p.PowerSleepDcMinutes = "";
            p.PowerHibernateAcMinutes = p.PowerHibernateDcMinutes = p.PowerDiskAcMinutes = p.PowerDiskDcMinutes = "";
        }),
        new("InitialAudio", ScriptPhase.FirstLogon, InitialAudio.BuildScript, InitialAudio.TryImport,
            p => p.SetInitialVolume = p.MuteAtFirstLogon = false),
        new("StorageSense", ScriptPhase.System, StorageSense.BuildScript, StorageSense.TryImport, StorageSense.Clear),
        new("RegionalFormats", ScriptPhase.FirstLogon, RegionalFormats.BuildScript, RegionalFormats.TryImport,
            p => p.ShortDateFormat = p.ClockFormat = RegionalFormats.Default)
    ];

    private readonly List<(Feature Feature, string NumberedPath, string Body)> scripts = [];
    internal ScriptSettings Append(InstallPlan plan, ScriptSettings existing)
    {
        var result = existing.Scripts.ToList();
        foreach (var feature in Features)
        {
            if (feature.Build(plan) is not { } body) continue;
            var script = new Script(body, feature.Phase, ScriptType.Ps1);
            scripts.Add((feature, ScriptInfo.Create(script, result.Count).FilePath, body));
            result.Add(script);
        }
        return existing with { Scripts = result };
    }

    private static XmlElement[] Files(XmlDocument doc) =>
        doc.GetElementsByTagName("File", Extensions).OfType<XmlElement>()
            .Where(f => f.ParentNode is XmlElement { LocalName: "Extensions", NamespaceURI: Extensions } e
                && e.ParentNode == doc.DocumentElement).ToArray();

    internal void Bind(XmlDocument doc)
    {
        if (scripts.Count == 0) return;
        var files = Files(doc);
        foreach (var (feature, path, _) in scripts)
        {
            var payload = files.Single(f => f.GetAttribute("path") == path);
            var stage = files.Single(f => f.GetAttribute("path") == Root + feature.Stage);
            payload.SetAttribute("path", feature.Path);
            string call = $"& '{path}';";
            if (!stage.InnerText.Contains(call, StringComparison.Ordinal))
                throw new InvalidOperationException(UiText.Source("deploy.preferences.conflict"));
            stage.InnerText = stage.InnerText.Replace(call, feature.Call, StringComparison.Ordinal);
        }
    }

    private static string? ActiveBody(XmlDocument doc, XmlElement[] files, Feature feature)
    {
        var matches = files.Where(f => f.GetAttribute("path").Equals(feature.Path, StringComparison.OrdinalIgnoreCase)).ToArray();
        if (matches.Length != 1 || matches[0].ChildNodes.OfType<XmlElement>().Any()) return null;
        if (feature.Name == "EdgeShortcut" && !NativeScriptPipeline.HasNativeStage(doc, feature.Stage)) return null;
        if (AdditionalSetupSettings.KnownBlocks(doc, feature.Stage).Count(b => b == feature.Call) != 1) return null;
        int references = 0;
        foreach (var file in files)
        {
            string text = file.InnerText;
            int index = text.IndexOf(feature.Path, StringComparison.OrdinalIgnoreCase);
            if (index < 0) continue;
            if (++references > 1 || text.IndexOf(feature.Path, index + feature.Path.Length, StringComparison.OrdinalIgnoreCase) >= 0)
                return null;
        }
        return references == 1 ? matches[0].InnerText.Trim().Replace("\r\n", "\n") : null;
    }

    internal static void ReadIntoPlan(XmlDocument doc, InstallPlan plan, List<string> notes)
    {
        var files = Files(doc);
        foreach (var feature in Features)
        {
            feature.Clear(plan);
            if (ActiveBody(doc, files, feature) is { } body && feature.Read(plan, body)) continue;
            if (files.Any(f => f.GetAttribute("path").Equals(feature.Path, StringComparison.OrdinalIgnoreCase)
                || f.InnerText.Contains(feature.Path, StringComparison.OrdinalIgnoreCase)))
                notes.Add(UiText.Format("deploy.preferences.preserved", feature.Path));
        }
    }

    internal static string Summary(InstallPlan p)
    {
        var lines = new List<string> { CommonSystemSettings.Summary(p) };
        if (p.PreventEdgeDesktopShortcut) lines.Add(UiText.Source("v170.edge.summary"));
        if (p.SetInitialVolume) lines.Add(UiText.Format("audio.volumeSummary", UiText.Arg(p.InitialVolume)));
        if (p.MuteAtFirstLogon) lines.Add(UiText.Source("audio.mute"));
        lines.AddRange(Hibernation.Describe(p));
        lines.AddRange(ExplorerHome.Describe(p));
        lines.AddRange(PowerTimeouts.Describe(p));
        lines.AddRange(LidActions.Describe(p));
        if (ShellSettings.PinsOnce(p) == true) lines.Add(UiText.Source("v167.pinsOnce"));
        lines.AddRange(StorageSense.Describe(p));
        lines.AddRange(RegionalFormats.Describe(p));
        lines.AddRange(TaskbarPreferences.Describe(p));
        void AddPolicy(string key, string policy)
        {
            if (policy == ClipboardPolicies.Default) return;
            string label = policy switch
            {
                ClipboardPolicies.Allow => "v163.clipboard.allow",
                ClipboardPolicies.Block => "v163.clipboard.block",
                _ => "v163.search.unrecognized"
            };
            lines.Add(UiText.Format("v163.clipboard.summary", UiText.Source(key), UiText.Source(label)));
        }
        AddPolicy("v163.clipboard.history", p.ClipboardHistoryPolicy);
        AddPolicy("v163.clipboard.sync", p.ClipboardSyncPolicy);
        return UiText.Join('\n', lines);
    }

    internal void ValidateMerged(XmlDocument doc)
    {
        if (scripts.Count == 0) return;
        var files = Files(doc);
        foreach (var (feature, _, body) in scripts)
            if (ActiveBody(doc, files, feature) != body.Trim().Replace("\r\n", "\n"))
                throw new ConfigurationValidationException(nameof(InstallPlan.ImportedXml), UiText.Source("deploy.preferences.conflict"));
    }
}
