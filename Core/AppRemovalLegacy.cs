using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Xml;
using Schneegans.Unattend;
namespace UnattendLocal.Core;

// A narrowly recognized historical helper format. Never infer execution from URL comments.
public static partial class AppRemovalSettings
{
    public static readonly string LegacyDescription = global::UnattendLocal.Localization.UiText.Source("text.59108a40a20a");
    private static readonly (string Current, string Legacy)[] LegacyNames =
    [
        ("RemovePackage.ps1", "RemovePackages.ps1"),
        ("RemoveCapability.ps1", "RemoveCapabilities.ps1"),
        ("RemoveFeature.ps1", "RemoveFeatures.ps1")
    ];
    private const string BlockPattern = @"(?m)^\t\{\n(?<body>(?:\t\t[^\n]*\n)*)\t\};\n";
    private const string SelectorPattern = @"\A\s*\$selectors = @\(\n(?<values>(?:\t'[^'\n]+';\n)+)\);\n(?<tail>[\s\S]+)\z";
    private static Match[] RawBlocks(string body) => Regex.Matches(body.Replace("\r\n", "\n"), BlockPattern, RegexOptions.None, TimeSpan.FromSeconds(1)).Cast<Match>().ToArray();
    private const string OldOneDrive = "Remove-Item -LiteralPath 'C:\\Users\\Default\\AppData\\Roaming\\Microsoft\\Windows\\Start Menu\\Programs\\OneDrive.lnk', 'C:\\Windows\\System32\\OneDriveSetup.exe', 'C:\\Windows\\SysWOW64\\OneDriveSetup.exe' -ErrorAction 'Continue';";
    private static bool HasLegacyRemoval(XmlDocument doc) => Files(doc,"Specialize.ps1").Any(f=>RawBlocks(f.InnerText).Any(m=>Normal(m.Groups["body"].Value)==OldOneDrive)) || LegacyNames.Any(n => Files(doc,n.Legacy).Length > 0 || doc.SelectNodes("//*[local-name()='File']")!.Cast<XmlElement>().Any(f => f.InnerText.Contains(Root+n.Legacy,StringComparison.OrdinalIgnoreCase)));

    // Construct the historical logging wrapper around the fixed generator's commands.
    private static string LegacyTail(string name)
    {
        string tail = helperTails[name];
        int start = tail.IndexOf("$installed = & $getCommand;", StringComparison.Ordinal);
        string loop = tail[start..].Replace("if( $found = $installed | Where-Object -FilterScript $filterCommand ) {", "$found = $installed | Where-Object -FilterScript $filterCommand;\n\tif( $found ) {", StringComparison.Ordinal).Replace("${type}","$type",StringComparison.Ordinal);
        string legacy = LegacyNames.Single(n=>n.Current==name).Legacy;
        return tail[..start]+"$logfile = '"+Root+legacy[..^4]+".log';\n& {\n"+loop+"\n} *>&1 | Out-String -Width 1KB -Stream >> $logfile;";
    }
    private static XmlDocument? NormalizeLegacy(XmlDocument source, bool preserveOriginal = false)
    {
        var original = source;
        source=XmlImportPaths.Inspection(source);
        _ = Templates.Value;
        if (!HasLegacyRemoval(source)) return null;
        var doc = (XmlDocument)source.CloneNode(true);
        var specialize = Files(doc,"Specialize.ps1");
        if (specialize.Length != 1) return null;
        foreach (var pair in LegacyNames)
        {
            var files = Files(doc,pair.Legacy);
            bool mentioned = source.SelectNodes("//*[local-name()='File']")!.Cast<XmlElement>().Any(f=>f.InnerText.Contains(Root+pair.Legacy,StringComparison.OrdinalIgnoreCase));
            if (files.Length == 0 && !mentioned) continue;
            if (files.Length != 1 || Files(doc,pair.Current).Length != 0) return null;
            var match = Regex.Match(files[0].InnerText.Replace("\r\n","\n"),SelectorPattern,RegexOptions.None,TimeSpan.FromSeconds(1));
            if (!match.Success || Normal(match.Groups["tail"].Value) != Normal(LegacyTail(pair.Current))) return null;
            string call = "& '"+Root+pair.Legacy+"';";
            if (Blocks(specialize[0].InnerText).Count(b=>b==call) != 1) return null;
            // Additional references could execute the removal twice or from an unsupported phase.
            var references = doc.SelectNodes("//*[local-name()='File' or local-name()='Path' or local-name()='CommandLine']")!.Cast<XmlElement>().SelectMany(f=>f.InnerText.Replace("\r\n","\n").Split('\n')).Where(l=>l.Contains(Root+pair.Legacy,StringComparison.OrdinalIgnoreCase)).ToArray();
            if (references.Length != 1 || references[0].Trim() != call) return null;
            files[0].SetAttribute("path",Root+pair.Current);
            files[0].InnerText = "$selectors = @(\n"+match.Groups["values"].Value+");\n"+helperTails[pair.Current];
            specialize[0].InnerText = specialize[0].InnerText.Replace(Root+pair.Legacy,Root+pair.Current,StringComparison.Ordinal);
        }
        specialize[0].InnerText = Regex.Replace(specialize[0].InnerText.Replace("\r\n","\n"),BlockPattern,m=>Normal(m.Groups["body"].Value)==OldOneDrive?oneDriveBlock:m.Value,RegexOptions.None,TimeSpan.FromSeconds(1));
        var state = InspectCurrent(doc);
        if (state.Ambiguous) return null;
        // Require extraction, unique stage invocation and the default-user registration chain.
        foreach (string stage in Stages)
        {
            var required = state.Selected.SelectMany(id=>Templates.Value[id].Custom[stage]).ToArray();
            if (stage=="Specialize.ps1") required=required.Concat(LegacyNames.Where(n=>Files(doc,n.Current).Length==1).Select(n=>"& '"+Root+n.Current+"';")).ToArray();
            var active = AdditionalSetupSettings.KnownBlocks(doc,stage);
            if (required.Any(b=>active.Count(v=>v==b)!=1)) return null;
        }
        // Original selector ordering can differ from current generation. Once verified,
        // use the fixed generator's order for an actual edit, avoiding line-context conflicts.
        foreach(var pair in LegacyNames)
        {
            var files=Files(doc,pair.Current);if(files.Length==0)continue;
            var values=state.Selected.Order().SelectMany(id=>Templates.Value[id].Selectors.GetValueOrDefault(pair.Current,[]));
            files[0].InnerText="$selectors = @(\n"+string.Concat(values.Select(v=>"\t'"+v+"';\n"))+");\n"+helperTails[pair.Current];
        }
        if (!preserveOriginal) return doc;
        // Apply only recognized removal edits to original payloads. The inspection
        // view can normalize arbitrary quoted strings and must never be exported.
        var retained = (XmlDocument)original.CloneNode(true);
        var rawFiles = retained.SelectNodes("//*[local-name()='File']")!.Cast<XmlElement>().ToArray();
        foreach (var pair in LegacyNames)
        {
            var converted = Files(doc, pair.Current);
            var old = rawFiles.Where(f => XmlImportPaths.Path(f.GetAttribute("path")).Equals(Root + pair.Legacy, StringComparison.OrdinalIgnoreCase)).ToArray();
            if (old.Length != 1 || converted.Length != 1) continue;
            old[0].SetAttribute("path", Root + pair.Current);
            old[0].InnerText = converted[0].InnerText;
        }
        var rawStage = rawFiles.Single(f => XmlImportPaths.Path(f.GetAttribute("path")).Equals(Root + "Specialize.ps1", StringComparison.OrdinalIgnoreCase));
        // Replace by original match offsets; untouched text, including CRLF and
        // unrelated doubled backslashes, remains byte-for-byte identical.
        string raw = rawStage.InnerText;
        string lf = raw.Replace("\r\n", "\n");
        var replacements = RawBlocks(lf).Select(m => (Match: m, Key: Normal(XmlImportPaths.Command(m.Groups["body"].Value)))).Where(x => x.Key == OldOneDrive || LegacyNames.Any(n => x.Key == "& '" + Root + n.Legacy + "';")).ToArray();
        foreach (var entry in replacements.Reverse())
        {
            string replacement = entry.Key == OldOneDrive ? oneDriveBlock : entry.Match.Value;
            if (entry.Key != OldOneDrive)
            {
                var pair = LegacyNames.Single(n => entry.Key == "& '" + Root + n.Legacy + "';");
                replacement = "\t{\n\t\t& '" + Root + pair.Current + "';\n\t};\n";
            }
            // Mixed newlines require mapping against the original prefix.
            int Map(int offset) { int i = 0, j = 0; while (j < offset) { if (raw[i] == '\r' && i + 1 < raw.Length && raw[i+1] == '\n') i++; i++; j++; } return i; }
            int start = Map(entry.Match.Index), end = Map(entry.Match.Index + entry.Match.Length);
            if (raw[start..end].Contains("\r\n")) replacement = replacement.Replace("\n", "\r\n");
            raw = raw[..start] + replacement + raw[end..];
        }
        rawStage.InnerText = raw;
        return retained;
    }
    internal static XmlDocument ComparisonDocument(XmlDocument source) => NormalizeLegacy(source) ?? XmlImportPaths.Inspection(source);
    internal static string[] KnownLegacyHelpers(XmlDocument source) => NormalizeLegacy(source)==null ? [] : LegacyNames.Where(n=>Files(source,n.Legacy).Length==1).Select(n=>n.Legacy).ToArray();
    internal static bool IsEditableLegacy(XmlDocument source) => NormalizeLegacy(source)!=null;
    internal static XmlDocument MergeImported(InstallPlan p,XmlDocument updated)
    {
        var imported=p.ImportedXml!;
        var baseline=XmlMerge.Read(imported.BaselineXml);
        var source=StaticIPv4Settings.PrepareMergeSource(XmlMerge.Read(imported.SourceXml),baseline,updated);
        JapaneseKeyboard.PreserveIndependentInput(source, baseline, updated);
        StartupSoundSettings.PrepareMerge(source, baseline, updated, p);
        ImportedPeConversion.Prepare(p, source, baseline);
        ImportedPeConversion.PreserveBuildMetadata(source, baseline, updated);
        ComputerNamingSettings.UpgradeLegacyPrompt(source);
        ComputerNamingSettings.UpgradeLegacyPrompt(baseline);
        BooleanScriptSettings.UpgradeLegacyClassicMenu(source, requireUnambiguous: p.ClassicContextMenu);
        BooleanScriptSettings.UpgradeLegacyClassicMenu(baseline);
        ShellSettings.UpgradeLegacyStartPins(source);
        ShellSettings.UpgradeLegacyStartPins(baseline);
        ImportedRegistryEdits.Apply(p,source,baseline,updated);
        bool retainedShell = RegisteredInformationSettings.RetainSpecializeContainer(baseline, updated, p.Architecture);
        var normalized=NormalizeLegacy(source, preserveOriginal: true);
        var merged = normalized==null || InspectCurrent(XmlImportPaths.Inspection(normalized)).Selected.Order().SequenceEqual(p.RemovedApps.Order())
            ? XmlMerge.Apply(source,baseline,updated)
            : XmlMerge.Apply(normalized,baseline,updated,MergeRemovalBlocks);
        if(retainedShell) RegisteredInformationSettings.RemoveEmptySpecializeContainer(merged, p.Architecture);
        ImportedPeConversion.VerifyMerged(p, merged, updated);
        return merged;
    }
    private static string? MergeRemovalBlocks(string path,string source,string before,string after)
    {
        var stage=Stages.FirstOrDefault(s=>path.Equals(Root+s,StringComparison.OrdinalIgnoreCase));
        if(stage==null || Skeleton(source)!=wrappers[stage] || Skeleton(before)!=wrappers[stage] || Skeleton(after)!=wrappers[stage])return null;
        var owned=Templates.Value.Values.SelectMany(t=>t.Custom[stage]).ToHashSet();
        if(stage=="Specialize.ps1")foreach(var name in RemovalHelpers)owned.Add("& '"+Root+name+"';");
        var oldBlocks=RawBlocks(before);var nextBlocks=RawBlocks(after);
        string Key(Match m)=>Normal(m.Groups["body"].Value);
        var oldApps=oldBlocks.Where(m=>owned.Contains(Key(m))).ToArray();
        var nextApps=nextBlocks.Where(m=>owned.Contains(Key(m))).ToArray();
        if(oldApps.Select(Key).SequenceEqual(nextApps.Select(Key)))return null;
        // A complete known block is the edit boundary. Extra source commands stay in place.
        string Patch(string input)
        {
            input=input.Replace("\r\n","\n");
            foreach(var old in oldApps)
            {
                var matches=RawBlocks(input).Where(m=>Key(m)==Key(old)).ToArray();
                if(matches.Length!=1)throw new ArgumentException(global::UnattendLocal.Localization.UiText.Source("text.e67ec3d95540"));
                if(nextApps.Any(m=>Key(m)==Key(old)))continue;
                input=input.Remove(matches[0].Index,matches[0].Length);
            }
            foreach(var added in nextApps.Where(m=>!oldApps.Any(o=>Key(o)==Key(m))))
            {
                if(RawBlocks(input).Any(m=>Key(m)==Key(added)))throw new ArgumentException(global::UnattendLocal.Localization.UiText.Source("text.5e5f013eaf77"));
                var blocks=RawBlocks(input);int at=-1;
                foreach(var preceding in nextBlocks.TakeWhile(m=>m.Index<added.Index).Reverse())
                {
                    var anchors=blocks.Where(m=>Key(m)==Key(preceding)).ToArray();
                    if(anchors.Length==1){at=anchors[0].Index+anchors[0].Length;break;}
                }
                if(at<0)foreach(var following in nextBlocks.Where(m=>m.Index>added.Index))
                {
                    var anchors=blocks.Where(m=>Key(m)==Key(following)).ToArray();
                    if(anchors.Length==1){at=anchors[0].Index;break;}
                }
                if(at<0)at=input.IndexOf("$scripts = @(\n",StringComparison.Ordinal)+"$scripts = @(\n".Length;
                input=input.Insert(at,added.Value);
            }
            return input;
        }
        string patchedSource=Patch(source),patchedBefore=Patch(before);
        return XmlMerge.MergeScript(patchedSource,patchedBefore,after,path);
    }
    private static void UpgradeLegacyPlan(InstallPlan p)
    {
        if (p.ImportedXml is not { OriginalOmitted:false, AppRemovalImportVersion:<2 } data || data.SourceXml.Length==0 || data.BaselineXml.Length==0) return;
        var source = XmlMerge.Read(data.SourceXml);
        var normalized = NormalizeLegacy(source);
        if (normalized == null) return;
        var state = InspectCurrent(normalized);
        {
            var previous = InspectCurrent(source);
            if (!previous.Selected.Order().SequenceEqual(p.RemovedApps.Order()))
            {
                data.Blockers=data.Blockers.Append(global::UnattendLocal.Localization.UiText.Source("text.6a2f0fb2d98f")).Distinct().ToArray();
                return;
            }
            var before = JsonSerializer.Deserialize<InstallPlan>(JsonSerializer.Serialize(p))!;
            before.ImportedXml=null;before.ConfirmWipeDisk=before.ConfirmFormatPartition=before.ConfirmDiskScript=true;
            var after = JsonSerializer.Deserialize<InstallPlan>(JsonSerializer.Serialize(before))!;
            after.RemovedApps=new(state.Selected);
            try
            {
                var service=new GeneratorService();
                string baseline=XmlMerge.Apply(data.BaselineXml,Encoding.UTF8.GetString(service.GenerateImportBaseline(before)),XmlMerge.Read(Encoding.UTF8.GetString(service.GenerateImportBaseline(after)))).OuterXml;
                data.BaselineXml=baseline;p.RemovedApps=new(state.Selected);
            }
            catch(Exception e) when(e is ArgumentException or ConfigurationException or XmlException)
            {
                data.Blockers=data.Blockers.Append(global::UnattendLocal.Localization.UiText.Source("text.18f8b5e3bac7")).Distinct().ToArray();return;
            }
        }
        data.AppRemovalImportVersion=2;data.AppRemovalReadOnly=false;
    }
}
