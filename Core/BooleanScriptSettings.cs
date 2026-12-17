using System.Text.RegularExpressions;
using System.Xml;
using Schneegans.Unattend;

namespace UnattendLocal.Core;

// Match complete native blocks and their execution stage, never bare value
// names from comments, opposite registry values, or arbitrary custom scripts.
internal static class BooleanScriptSettings
{
    private const string ClassicMenu = nameof(InstallPlan.ClassicContextMenu);
    private const string LegacyMenuClsid = "{86ca1aa0-34aa-4e8b-a509-50c905bae2a2}";
    private const string NewMenuClsid = "{51668040-5e31-4023-bbe3-149163bd80f1}";
    private const string LegacyMenuCommand = """reg.exe add "HKCU\Software\Classes\CLSID\""" + LegacyMenuClsid + """\InprocServer32" /ve /f;""";
    private const string UserOnce = "UserOnce.ps1";
    private static readonly Dictionary<string, string> Markers = new()
    {
        [nameof(InstallPlan.DisableFastStartup)]="HiberbootEnabled", [nameof(InstallPlan.EnableLongPaths)]="LongPathsEnabled",
        [nameof(InstallPlan.DisableWindowsUpdate)]="PauseWindowsUpdate", [nameof(InstallPlan.DisableAppSuggestions)]="DisableWindowsConsumerFeatures",
        [nameof(InstallPlan.DisableDeliveryOptimizationPeers)]="DODownloadMode", [nameof(InstallPlan.DisableFirstLogonAnimation)]="EnableFirstLogonAnimation",
        [nameof(InstallPlan.DisablePointerPrecision)]="MouseThreshold1", [nameof(InstallPlan.HideEdgeFre)]="HideFirstRunExperience",
        [nameof(InstallPlan.DisableEdgeStartupBoost)]="StartupBoostEnabled", [ClassicMenu]=LegacyMenuClsid,
        [nameof(InstallPlan.ShowFileExtensions)]="HideFileExt", [nameof(InstallPlan.HideInfoTip)]="ShowInfoTip",
        [nameof(InstallPlan.LaunchToThisPC)]="LaunchTo", [nameof(InstallPlan.ShowEndTask)]="TaskbarEndTask",
        [nameof(InstallPlan.DisableWidgets)]="AllowNewsAndInterests", [nameof(InstallPlan.LeftTaskbar)]="TaskbarAl",
        [nameof(InstallPlan.HideTaskViewButton)]="ShowTaskViewButton", [nameof(InstallPlan.ShowAllTrayIcons)]="ShowAllTrayIcons.xml",
        [nameof(InstallPlan.DisableBingResults)]="DisableSearchBoxSuggestions", [nameof(InstallPlan.DeleteEdgeDesktopIcon)]="Microsoft Edge.lnk",
        [nameof(InstallPlan.TurnOffSystemSounds)]="AppEvents\\Schemes", [nameof(InstallPlan.PreventDeviceEncryption)]="PreventDeviceEncryption"
    };
    private static readonly string[] Stages = ["Specialize.ps1", "DefaultUser.ps1", "FirstLogon.ps1", UserOnce];
    internal static string Notice(string property) =>
        Localization.UiText.Concat([Recommendations.SettingLabel(property), Localization.UiText.Source("text.2fc0c1cc1a56")], [false, false]);

    internal static IEnumerable<string> ReviewOverlappingEdits(InstallPlan plan, IReadOnlySet<string> notes) =>
        Markers.Keys.Where(property => !ImportedRegistryEdits.Handles(property) && (bool)typeof(InstallPlan).GetProperty(property)!.GetValue(plan)!)
            .Select(Notice).Where(notes.Contains);

    private const string Root = @"C:\Windows\Setup\Scripts\";
    private static readonly Regex BlockPattern = new(@"(?m)^\t\{\r?\n(?<body>(?:\t\t[^\r\n]*\r?\n)*)\t\};\r?\n",
        RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1));
    private static string Normal(string text) => global::UnattendLocal.Localization.UiText.Join('\n', text.Replace("-WindowStyle \"Hidden\"", "-WindowStyle \"Normal\"", StringComparison.OrdinalIgnoreCase).Replace("-WindowStyle \\\"\"Hidden\\\"\"", "-WindowStyle \\\"\"Normal\\\"\"", StringComparison.OrdinalIgnoreCase).Replace("\r\n", "\n").Split('\n').Select(l => l.Trim()).Where(l => l.Length > 0), false);
    private static Dictionary<string,string> Files(XmlDocument doc) => doc.SelectNodes("//*[local-name()='File']")!.Cast<XmlElement>().ToDictionary(f => f.GetAttribute("path"), f => f.InnerText, StringComparer.OrdinalIgnoreCase);
    private record Template(Dictionary<string,string[]> Blocks, Dictionary<string,string> Helpers, string? RawClassicMenuBlock);
    private static readonly Lazy<Dictionary<string, Template>> Templates = new(() =>
    {
        var generator = new UnattendGenerator();
        var result = new Dictionary<string,Template>();
        foreach (string property in Markers.Keys)
        {
            var off = Configuration.Default with { SeparateStartupSound = true };
            typeof(Configuration).GetProperty(property)!.SetValue(off, false);
            var on = off with { };
            typeof(Configuration).GetProperty(property)!.SetValue(on, true);
            var before = Files(XmlImportPaths.Inspection(generator.GenerateXml(off))); var after = Files(XmlImportPaths.Inspection(generator.GenerateXml(on)));
            string[] Blocks(string text) => BlockPattern.Matches(text).Select(m => Normal(m.Groups["body"].Value)).ToArray();
            var blocks = Stages.ToDictionary(n => n, n => Blocks(after.GetValueOrDefault(Root+n, "")).Except(Blocks(before.GetValueOrDefault(Root+n,""))).ToArray());
            var helpers = after.Where(f => !Stages.Any(n => f.Key.Equals(Root+n, StringComparison.OrdinalIgnoreCase)) && (!before.TryGetValue(f.Key, out string? previous) || Normal(previous) != Normal(f.Value))).ToDictionary(f => f.Key, f => Normal(f.Value));
            string? menuBlock = property == ClassicMenu ? BlockPattern.Matches(after[Root + UserOnce])
                .Single(block => MentionsClassicMenu(block.Value)).Value.Replace("\r\n", "\n") : null;
            result[property] = new(blocks, helpers, menuBlock);
        }
        return result;
    });

    private static bool MentionsClassicMenu(string line) => line.Contains(LegacyMenuClsid, StringComparison.OrdinalIgnoreCase) ||
        line.Contains(NewMenuClsid, StringComparison.OrdinalIgnoreCase);

    private static IEnumerable<string> ScriptPayloads(XmlDocument doc) =>
        doc.SelectNodes("//*[local-name()='File' or local-name()='Path' or local-name()='CommandLine']")!
            .Cast<XmlElement>().Select(node => node.InnerText);

    private static bool IsLegacyClassicMenu(string[] blocks, string[] lines) =>
        lines is [LegacyMenuCommand] && blocks.Count(block => block == LegacyMenuCommand) == 1 &&
        Templates.Value[ClassicMenu].Blocks[UserOnce].Where(block => !MentionsClassicMenu(block))
            .All(block => blocks.Count(actual => actual == block) == 1);

    private static bool SameReferences(string[] expected, string[] actual) =>
        actual.Length == expected.Length && expected.All(line => actual.Count(a => a == line) == expected.Count(a => a == line));

    // Update only the known, active legacy block. Keep the saved source and
    // custom commands intact, and apply regular edit deltas to this merge copy.
    internal static void UpgradeLegacyClassicMenu(XmlDocument doc, bool requireUnambiguous = false)
    {
        var references = ScriptPayloads(doc).Where(MentionsClassicMenu).SelectMany(text => Normal(text).Split('\n'))
            .Where(MentionsClassicMenu).ToArray();
        if (references.Length == 0) return;

        var blocks = AdditionalSetupSettings.KnownBlocks(doc, UserOnce, allowTrailingContent: true);
        var template = Templates.Value[ClassicMenu];
        if (!IsLegacyClassicMenu(blocks, references))
        {
            if (requireUnambiguous)
            {
                var menuBlocks = template.Blocks[UserOnce].Where(MentionsClassicMenu).ToArray();
                if (!template.Blocks[UserOnce].All(block => blocks.Count(actual => actual == block) == 1) ||
                    !SameReferences(menuBlocks.SelectMany(block => block.Split('\n')).Where(MentionsClassicMenu).ToArray(), references))
                    throw new ConfigurationValidationException(ClassicMenu, Notice(ClassicMenu));
            }
            return;
        }

        var stage = doc.SelectNodes("//*[local-name()='File']")!.Cast<XmlElement>()
            .Single(file => XmlImportPaths.Path(file.GetAttribute("path")).Equals(Root + UserOnce, StringComparison.OrdinalIgnoreCase));
        string original = stage.InnerText;
        var legacy = BlockPattern.Matches(original).Single(block => Normal(block.Groups["body"].Value) == LegacyMenuCommand);
        string replacement = template.RawClassicMenuBlock!;
        if (legacy.Value.Contains("\r\n")) replacement = replacement.Replace("\n", "\r\n");
        stage.InnerText = original[..legacy.Index] + replacement + original[(legacy.Index + legacy.Length)..];
    }

    internal static void ReadIntoPlan(XmlDocument original, InstallPlan plan, List<string> notes)
    {
        var doc = XmlImportPaths.Inspection(original);
        var files = doc.SelectNodes("//*[local-name()='File']")!.Cast<XmlElement>().ToArray();
        var known = Stages.ToDictionary(n => n, n => AdditionalSetupSettings.KnownBlocks(doc, n, allowTrailingContent: true));
        var scriptLines = ScriptPayloads(doc).SelectMany(text => Normal(text).Split('\n')).ToArray();
        foreach (var (property, marker) in Markers)
        {
            var template = Templates.Value[property];
            bool enabled = template.Blocks.Any(b => b.Value.Length > 0) && template.Blocks.All(b => b.Value.All(block => known[b.Key].Count(actual => Normal(actual) == block) == 1))
                && template.Helpers.All(h => files.Count(f => f.GetAttribute("path").Equals(h.Key, StringComparison.OrdinalIgnoreCase) && Normal(f.InnerText) == h.Value) == 1);
            // Contradictory or duplicated marker-bearing commands are ambiguous.
            bool Related(string line) => property == ClassicMenu ? MentionsClassicMenu(line) : line.Contains(marker, StringComparison.OrdinalIgnoreCase);
            var expectedLines = template.Blocks.SelectMany(b => b.Value).Concat(template.Helpers.Values).SelectMany(b => b.Split('\n')).Where(Related).ToArray();
            var actualLines = scriptLines.Where(Related).ToArray();
            enabled &= SameReferences(expectedLines, actualLines);
            enabled |= property == ClassicMenu && IsLegacyClassicMenu(known[UserOnce], actualLines);
            typeof(InstallPlan).GetProperty(property)!.SetValue(plan, enabled);
            if (!enabled && actualLines.Length > 0) notes.Add(Notice(property));
        }
    }
}
