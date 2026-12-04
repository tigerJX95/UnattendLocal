using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Xml;
using Schneegans.Unattend;
using UnattendLocal.Localization;

namespace UnattendLocal.Core;

// Edits are confined to complete, unconditional registry writes in the verified specialize runner.
internal static class ImportedRegistryEdits
{
    private const string StageName = "Specialize.ps1";
    private const string StagePath = @"C:\Windows\Setup\Scripts\" + StageName;
    private const string ExtensionNamespace = "https://schneegans.de/windows/unattend-generator/";
    private const string PayloadQuery = "//*[local-name()='File' or local-name()='Path' or local-name()='CommandLine']";
    private static readonly Regex BlockPattern = new(@"(?m)^\t\{\r?\n(?<body>(?:[ \t]+[^\r\n]*\r?\n)*?)^\t\};\r?\n",
        RegexOptions.CultureInvariant | RegexOptions.NonBacktracking, TimeSpan.FromSeconds(1));
    private static readonly Regex LegacyIndent = new(@"(?m)^ {4}(?=reg\.exe )", RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1));
    private static readonly Regex WritePattern = new(
        """\Areg\.exe add "(?<key>HKLM\\[a-z0-9_. \\-]+)" /v (?:"(?<name>[a-z0-9_]+)"|(?<name>[a-z0-9_]+)) /t REG_DWORD /d (?<value>[01]) /f;?\z""",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1));

    private sealed record Write(string Key, string Name, string Value);
    private sealed record Rule(PropertyInfo Property, string Label, string[] Commands, Write[] Writes)
    {
        public string Name => Property.Name;
        public bool Selected(InstallPlan plan) => (bool)Property.GetValue(plan)!;
        public bool Mentions(string text) => Writes.Any(write => text.Contains(write.Name, StringComparison.OrdinalIgnoreCase));
    }
    private static Rule Create(string property, string label, params string[] commands) =>
        new(typeof(InstallPlan).GetProperty(property)!, label, commands, commands.Select(command => Parse(command)!).ToArray());

    private static readonly Rule[] Rules =
    [
        Create(nameof(InstallPlan.PreventDeviceEncryption), Recommendations.SettingLabel(nameof(InstallPlan.PreventDeviceEncryption)),
            """reg.exe add "HKLM\SYSTEM\CurrentControlSet\Control\BitLocker" /v "PreventDeviceEncryption" /t REG_DWORD /d 1 /f;"""),
        Create(nameof(InstallPlan.HideEdgeFre), Recommendations.SettingLabel(nameof(InstallPlan.HideEdgeFre)),
            """reg.exe add "HKLM\Software\Policies\Microsoft\Edge" /v HideFirstRunExperience /t REG_DWORD /d 1 /f;"""),
        Create(nameof(InstallPlan.DisableEdgeStartupBoost), Recommendations.SettingLabel(nameof(InstallPlan.DisableEdgeStartupBoost)),
            """reg.exe add "HKLM\Software\Policies\Microsoft\Edge\Recommended" /v BackgroundModeEnabled /t REG_DWORD /d 0 /f;""",
            """reg.exe add "HKLM\Software\Policies\Microsoft\Edge\Recommended" /v StartupBoostEnabled /t REG_DWORD /d 0 /f;"""),
        Create(nameof(InstallPlan.DisableDeliveryOptimizationPeers), Recommendations.SettingLabel(nameof(InstallPlan.DisableDeliveryOptimizationPeers)),
            """reg.exe add "HKLM\SOFTWARE\Policies\Microsoft\Windows\DeliveryOptimization" /v DODownloadMode /t REG_DWORD /d 0 /f;"""),
        Create(nameof(InstallPlan.DisableFirstLogonAnimation), Recommendations.SettingLabel(nameof(InstallPlan.DisableFirstLogonAnimation)),
            """reg.exe add "HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\System" /v EnableFirstLogonAnimation /t REG_DWORD /d 0 /f;"""),
        ..ProtectionSettings.Items.Select(item => Create(item.Property, item.Label, item.Command))
    ];

    private sealed record Line(int Offset, string Text, Write? Write);
    private sealed record Location(string Script, int Line);
    private sealed record MatchSet(Location Location, Dictionary<int, string>? Replacements, bool Enabled, bool Native = false);
    private sealed record ReviewContext(Dictionary<string, MatchSet> Matches, HashSet<string> Baseline);
    private static readonly ConditionalWeakTable<ImportedXml, CachedReview> ReviewCache = new();
    private sealed record CachedReview(string Source, string Baseline, ReviewContext Context);
    internal static IReadOnlyDictionary<string, string> EmptyMessages { get; } = Rules.ToDictionary(rule => rule.Name, _ => "");

    internal static bool Handles(string property) => Rules.Any(rule => rule.Name == property);
    private static Write? Parse(string line)
    {
        var match = WritePattern.Match(line.Trim());
        return match.Success ? new(match.Groups["key"].Value, match.Groups["name"].Value, match.Groups["value"].Value) : null;
    }
    private static bool SameTarget(Write first, Write second) =>
        first.Key.Equals(second.Key, StringComparison.OrdinalIgnoreCase) && first.Name.Equals(second.Name, StringComparison.OrdinalIgnoreCase);

    private static XmlElement[] Stages(XmlDocument doc) => doc.SelectNodes("//*[local-name()='File']")!.OfType<XmlElement>()
        .Where(file => XmlImportPaths.Path(file.GetAttribute("path")).Equals(StagePath, StringComparison.OrdinalIgnoreCase)).ToArray();

    private static Line[] Lines(Match block)
    {
        var lines = new List<Line>();
        var body = block.Groups["body"];
        int offset = body.Index;
        foreach (string text in body.Value.Split('\n', StringSplitOptions.RemoveEmptyEntries))
        {
            lines.Add(new(offset, text, Parse(text)));
            offset += text.Length + 1;
        }
        return lines.ToArray();
    }

    private static bool HasStableBlockBoundary(Line[] block)
    {
        int depth = 0;
        foreach (var line in block)
        {
            char quote = '\0';
            for (int i = 0; i < line.Text.Length; i++)
            {
                char character = line.Text[i];
                if (character == '`') return false;
                if (quote != '\0')
                {
                    if (character == quote) quote = '\0';
                    else if (quote == '"' && line.Text.AsSpan(i).StartsWith("$(")) return false;
                    continue;
                }
                if (character is '\'' or '"') quote = character;
                else if (line.Text.AsSpan(i).StartsWith("<#")) return false;
                else if (character == '#') break;
                else if (character == '{') depth++;
                else if (character == '}' && --depth < 0) return false;
            }
            if (quote != '\0') return false;
        }
        return depth == 0;
    }

    private static Dictionary<string, MatchSet> Inspect(XmlDocument source)
    {
        var nodes = source.SelectNodes(PayloadQuery)!.OfType<XmlElement>().ToArray();
        var stage = Stages(source);
        var mentioned = Rules.Select(rule => (Rule: rule, Nodes: nodes.Where(node => rule.Mentions(node.InnerText)).ToArray()))
            .Where(item => item.Nodes.Length > 0).ToArray();
        if (mentioned.Length == 0) return [];

        // Compare against the existing native runner and extractor, allowing the
        // observed legacy indentation only in the comparison document.
        var blocks = Array.Empty<Line[]>();
        string[] native = [];
        if (stage is [var file] && file.NamespaceURI == ExtensionNamespace &&
            file.ParentNode is XmlElement { LocalName: "Extensions", NamespaceURI: ExtensionNamespace } extension &&
            ReferenceEquals(extension.ParentNode, source.DocumentElement) &&
            extension.ChildNodes.OfType<XmlElement>().Count(node => node.LocalName == "ExtractScript" && node.NamespaceURI == ExtensionNamespace) == 1)
        {
            var comparison = (XmlDocument)source.CloneNode(true);
            var comparisonStage = Stages(comparison).Single();
            comparisonStage.InnerText = LegacyIndent.Replace(comparisonStage.InnerText, "\t\t");
            var known = AdditionalSetupSettings.KnownBlocks(comparison, StageName);
            // Fully recognized native blocks also retain the existing merge path.
            native = comparisonStage.InnerText == file.InnerText ? known : AdditionalSetupSettings.KnownBlocks(source, StageName);
            if (known.Length > 0)
            {
                var rawBlocks = BlockPattern.Matches(file.InnerText).ToArray();
                if (rawBlocks.Length == known.Length)
                {
                    var parsed = rawBlocks.Select(Lines).ToArray();
                    if (parsed.All(HasStableBlockBoundary)) blocks = parsed;
                }
            }
        }

        var matches = new Dictionary<string, MatchSet>(StringComparer.Ordinal);
        foreach (var (rule, relatedNodes) in mentioned)
        {
            var first = relatedNodes[0];
            var path = first.GetAttribute("path");
            string name = first.LocalName == "File" ? path.Split('\\', '/')[^1] : first.LocalName;
            var lines = first.InnerText.Split('\n');
            var location = new Location(name, Array.FindIndex(lines, rule.Mentions) + 1);
            matches.Add(rule.Name, new(location, null, false));
            if (stage is not [var original] || relatedNodes.Length != 1 || !ReferenceEquals(first, original)) continue;
            if (lines.Count(rule.Mentions) == rule.Writes.Length &&
                native.Count(block => block == string.Join('\n', rule.Commands)) == 1)
                matches[rule.Name] = new(location, null, true, Native: true);
            var relevantBlocks = blocks.Where(block => block.Any(line => rule.Mentions(line.Text))).ToArray();
            // A compound, conditional, or multiline block cannot be edited
            // as independent commands. Multiple or out-of-stage mentions are ambiguous.
            if (relevantBlocks.Any(block => block.Any(line => line.Write == null))) continue;
            var relevant = relevantBlocks.SelectMany(block => block).Where(line => rule.Mentions(line.Text)).ToArray();
            if (relevant.Length != rule.Writes.Length || lines.Count(rule.Mentions) != relevant.Length) continue;

            var replacements = new Dictionary<int, string>();
            bool enabled = true;
            foreach (var line in relevant)
            {
                var write = line.Write!;
                int index = Array.FindIndex(rule.Writes, expected => SameTarget(write, expected));
                if (index < 0 || relevant.Count(candidate => SameTarget(candidate.Write!, write)) != 1) break;
                replacements.Add(line.Offset, rule.Commands[index]);
                enabled &= write.Value == rule.Writes[index].Value;
            }
            if (replacements.Count == rule.Writes.Length)
                matches[rule.Name] = new(location, replacements, enabled, matches[rule.Name].Native);
        }
        return matches;
    }

    private static bool IsOwnedBlock(Match block, Rule rule) => block.Groups["body"].Value
        .Split('\n', StringSplitOptions.RemoveEmptyEntries).Select(line => line.Trim()).SequenceEqual(rule.Commands, StringComparer.Ordinal);
    private static HashSet<string> ReadBaseline(XmlDocument baseline) =>
        Stages(baseline) is [var file]
            ? Rules.Where(rule => BlockPattern.Matches(file.InnerText).Any(block => IsOwnedBlock(block, rule))).Select(rule => rule.Name).ToHashSet()
            : [];

    private static ReviewContext Context(ImportedXml data)
    {
        string source = data.SourceXml;
        string baseline = data.BaselineXml;
        if (ReviewCache.TryGetValue(data, out var cached) && ReferenceEquals(cached.Source, source)
            && ReferenceEquals(cached.Baseline, baseline)) return cached.Context;
        var matches = Inspect(XmlMerge.Read(source));
        var context = new ReviewContext(matches, matches.Count == 0 ? [] : ReadBaseline(XmlMerge.Read(baseline)));
        ReviewCache.AddOrUpdate(data, new(source, baseline, context));
        return context;
    }

    internal static void ReadIntoPlan(XmlDocument source, InstallPlan plan, List<string> notes)
    {
        if (!Rules.Any(rule => notes.Contains(OldNotice(rule.Name)))) return;
        var matches = Inspect(source);
        foreach (var rule in Rules)
        {
            if (matches.GetValueOrDefault(rule.Name) is not { } match || (!match.Native && match.Replacements == null)) continue;
            rule.Property.SetValue(plan, match.Enabled);
            notes.Remove(OldNotice(rule.Name));
        }
    }

    internal static void NormalizeLoaded(InstallPlan plan, JsonElement json, XmlDocument? source)
    {
        if (source == null || plan.ImportedXml is not { BaselineXml.Length: > 0 } data) return;
        var missing = Rules.Where(rule =>
            rule.Name is nameof(InstallPlan.DisableDeliveryOptimizationPeers) or nameof(InstallPlan.DisableFirstLogonAnimation))
            .Where(rule => !json.TryGetProperty(rule.Name, out _) && rule.Mentions(data.SourceXml)).ToArray();
        if (missing.Length == 0) return;
        var matches = Inspect(source);
        var restored = missing.Where(rule => matches.GetValueOrDefault(rule.Name) is { Enabled: true } match &&
            (match.Native || match.Replacements != null)).ToArray();
        if (restored.Length == 0) return;

        // Update the editable baseline first, so clearing a recovered setting is an actual edit.
        var seed = JsonSerializer.Deserialize<InstallPlan>(JsonSerializer.Serialize(plan))!;
        seed.ImportedXml = null;
        seed.ConfirmWipeDisk = seed.ConfirmFormatPartition = seed.ConfirmDiskScript = true;
        foreach (var user in seed.Users.Where(user => user.NeedsPassword)) user.AllowEmptyPassword = true;
        if (seed.NeedsBuiltinAdministratorPassword) seed.AllowEmptyBuiltinAdministratorPassword = true;
        try
        {
            var generator = new GeneratorService();
            string before = Encoding.UTF8.GetString(generator.GenerateImportBaseline(seed));
            foreach (var rule in restored) rule.Property.SetValue(seed, true);
            var after = XmlMerge.Read(Encoding.UTF8.GetString(generator.GenerateImportBaseline(seed)));
            data.BaselineXml = XmlMerge.Apply(data.BaselineXml, before, after).OuterXml;
            foreach (var rule in restored) rule.Property.SetValue(plan, true);
        }
        catch (Exception error) when (error is ArgumentException or ConfigurationException or XmlException)
        {
            // The original remains preserved when a saved baseline cannot be migrated.
        }
    }

    private static string OldNotice(string property) =>
        ProtectionSettings.Items.FirstOrDefault(item => item.Property == property) is { } item
            ? ProtectionSettings.Notice(item) : BooleanScriptSettings.Notice(property);

    internal static IEnumerable<string> RefreshNotices(InstallPlan plan, IEnumerable<string> notes)
    {
        if (plan.ImportedXml is not { OriginalOmitted: false, SourceXml.Length: > 0, BaselineXml.Length: > 0 } data) return notes;
        var context = Context(data);
        var resolved = Rules.Where(rule => context.Matches.GetValueOrDefault(rule.Name) is { } match &&
            (match.Native || match.Replacements != null)).Select(rule => OldNotice(rule.Name)).ToHashSet();
        return notes.Where(note => !resolved.Contains(note));
    }

    private static string Describe(MatchSet match) => UiText.Format(
        match.Replacements == null ? "message.import.registry.conflict" : "message.import.registry.replace",
        [UiText.Arg(match.Location.Script, 0, null), UiText.Arg(match.Location.Line, 1, null)]);

    private static IEnumerable<(Rule Rule, MatchSet Match)> Pending(InstallPlan plan)
    {
        if (plan.ImportedXml is not { OriginalOmitted: false, SourceXml.Length: > 0, BaselineXml.Length: > 0 } data) yield break;
        var context = Context(data);
        foreach (var rule in Rules)
        {
            bool baselineEnabled = context.Baseline.Contains(rule.Name);
            if (rule.Selected(plan) != baselineEnabled && context.Matches.TryGetValue(rule.Name, out var match) &&
                (match.Replacements != null || !match.Native || !baselineEnabled))
                yield return (rule, match);
        }
    }

    internal static IReadOnlyDictionary<string, string> Review(InstallPlan plan)
    {
        var messages = new Dictionary<string, string>(EmptyMessages);
        foreach (var (rule, match) in Pending(plan)) messages[rule.Name] = Describe(match);
        return messages;
    }

    internal static bool TryUndo(InstallPlan plan, string property)
    {
        foreach (var (rule, _) in Pending(plan))
        {
            if (rule.Name != property) continue;
            rule.Property.SetValue(plan, Context(plan.ImportedXml!).Baseline.Contains(property));
            return true;
        }
        return false;
    }

    internal static IEnumerable<string> CurrentConflicts(InstallPlan plan) => Pending(plan)
        .Where(edit => edit.Match.Replacements == null)
        .Select(edit => UiText.Concat([edit.Rule.Label, " · ", Describe(edit.Match)], [false, false, false]));

    internal static string[] GetConflictingFields(InstallPlan plan) => Pending(plan)
        .Where(edit => edit.Match.Replacements == null).Select(edit => edit.Rule.Name).ToArray();

    internal static string Label(string property) => Rules.Single(rule => rule.Name == property).Label;

    internal static void Validate(InstallPlan plan)
    {
        foreach (var (rule, match) in Pending(plan))
            if (match.Replacements == null)
                throw new ConfigurationValidationException(rule.Name, Describe(match));
    }

    internal static void Apply(InstallPlan plan, XmlDocument source, XmlDocument baseline, XmlDocument updated)
    {
        var edits = Pending(plan).ToArray();
        if (edits.Length == 0) return;

        // Recheck the merge document and remove exactly the corresponding generator
        // deltas. Other changes still go through the ordinary three-way merge.
        var matches = Inspect(source);
        var updates = new Dictionary<int, string?>();
        foreach (var (rule, original) in edits)
        {
            bool selected = rule.Selected(plan);
            if (matches.GetValueOrDefault(rule.Name) is not { Replacements: not null } match)
                throw new ConfigurationValidationException(rule.Name, Describe(original with { Replacements = null }));

            var generated = selected ? updated : baseline;
            int expectedMentions = selected ? rule.Writes.Length : 0;
            if (updated.SelectNodes(PayloadQuery)!.OfType<XmlElement>()
                .Sum(node => node.InnerText.Split('\n').Count(rule.Mentions)) != expectedMentions)
                throw new ConfigurationValidationException(rule.Name, Describe(match with { Replacements = null }));
            if (Stages(generated) is not [var stage])
                throw new ConfigurationValidationException(rule.Name, Describe(match with { Replacements = null }));
            var owned = BlockPattern.Matches(stage.InnerText).Where(block => IsOwnedBlock(block, rule)).ToArray();
            if (owned is not [var generatedBlock])
                throw new ConfigurationValidationException(rule.Name, Describe(match with { Replacements = null }));
            stage.InnerText = stage.InnerText.Remove(generatedBlock.Index, generatedBlock.Length);
            foreach (var (offset, replacement) in match.Replacements) updates.Add(offset, selected ? replacement : null);
        }

        var sourceStage = Stages(source).Single();
        var body = sourceStage.InnerText;
        foreach (var block in BlockPattern.Matches(body).Reverse())
        {
            var blockLines = Lines(block);
            if (!blockLines.Any(line => updates.ContainsKey(line.Offset))) continue;
            if (blockLines.All(line => updates.TryGetValue(line.Offset, out var replacement) && replacement == null))
            {
                body = body.Remove(block.Index, block.Length);
                continue;
            }
            foreach (var line in blockLines.Reverse())
            {
                if (!updates.TryGetValue(line.Offset, out var replacement)) continue;
                if (replacement == null) body = body.Remove(line.Offset, line.Text.Length + 1);
                else
                {
                    var trimmed = line.Text.Trim();
                    int start = line.Offset + line.Text.IndexOf(trimmed, StringComparison.Ordinal);
                    body = body.Remove(start, trimmed.Length).Insert(start, replacement);
                }
            }
        }
        sourceStage.InnerText = body;
    }
}
