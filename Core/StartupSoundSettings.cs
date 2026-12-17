using System.Text.Json;
using System.Xml;
using UnattendLocal.Localization;

namespace UnattendLocal.Core;

public partial class InstallPlan
{
    private bool disableStartupSound;
    public bool DisableStartupSound { get => disableStartupSound; set => Set(ref disableStartupSound, value); }

    // Only the import baseline may reproduce the combined command block from V1.62.
    internal bool LegacySoundBaseline { get; set; }
}

internal static class StartupSoundSettings
{
    internal const string Component = "Microsoft-Windows-Authentication-AuthUI";
    private const string Element = "DisableStartupSound";
    private const string LegacyCommands = """
        reg.exe add "HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\Authentication\LogonUI\BootAnimation" /v DisableStartupSound /t REG_DWORD /d 1 /f;
        reg.exe add "HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\EditionOverrides" /v UserSetting_DisableStartupSound /t REG_DWORD /d 1 /f;
        """;

    private static bool ExtraOwns(InstallPlan p) =>
        p.XmlComponents.Any(row => row.Enabled && row.Component == Component && row.Pass == "specialize" &&
            AdditionalXmlSettings.Parse(row).DocumentElement!.ChildNodes.OfType<XmlElement>().Any(n => n.LocalName == Element));

    internal static string Summary(InstallPlan p)
    {
        string scheme = p.TurnOffSystemSounds ? UiText.Source("text.31433808e3e8") : UiText.Source("text.4e9901953ce4");
        return p.DisableStartupSound ? UiText.Join("；", new[] { scheme, UiText.Source("v163.startupSound") }) : scheme;
    }

    // A checkbox can represent true or absent. Explicit false, duplicates and custom
    // elements remain owned by the original XML, never silently rewritten as true.
    private static bool? NativeValue(XmlDocument doc)
    {
        var components = NativeSetupXml.Components(doc, Component);
        var nodes = doc.SelectNodes("//*[local-name()='DisableStartupSound']")!.OfType<XmlElement>().ToArray();
        if (components.Length == 0 && nodes.Length == 0) return false;
        if (components is not [var component] || !NativeSetupXml.ValidComponent(doc, component, Component, "specialize") ||
            !NativeSetupXml.NoSignificantText(component)) return null;
        if (nodes.Length == 0) return false;
        if (nodes is [var node] && node.ParentNode == component && node.NamespaceURI == XmlMerge.Namespace &&
            NativeSetupXml.NoAttributes(node) && node.ChildNodes.Count == 1 && node.FirstChild is XmlText && node.InnerText == "true") return true;
        return null;
    }

    private static bool? LegacyValue(XmlDocument doc)
    {
        var references = doc.SelectNodes("//*[local-name()='File' or local-name()='Path' or local-name()='CommandLine']")!
            .OfType<XmlElement>().Where(n => n.InnerText.Contains(Element, StringComparison.OrdinalIgnoreCase))
            .SelectMany(n => n.InnerText.Split('\n')).Where(l => l.Contains(Element, StringComparison.OrdinalIgnoreCase)).Take(3).Count();
        if (references == 0) return false;
        if (references == 2 && AdditionalSetupSettings.KnownBlocks(doc, "Specialize.ps1", allowTrailingContent: true)
            .Count(block => block == LegacyCommands.Replace("\r\n", "\n")) == 1) return true;
        return null;
    }

    internal static (bool Legacy, bool Native) ReadIntoPlan(XmlDocument doc, InstallPlan p, List<string> notes)
    {
        var native = NativeValue(doc);
        var legacy = LegacyValue(doc);
        bool recognized = native != null && legacy != null && (legacy != true || p.TurnOffSystemSounds);
        if (!recognized) notes.Add(UiText.Source("v163.startupSound.preserved"));
        p.DisableStartupSound = recognized && (native == true || legacy == true) && !ExtraOwns(p);
        return (recognized && legacy == true, p.DisableStartupSound && native == true);
    }

    internal static void NormalizeLoaded(InstallPlan p, JsonElement json, XmlDocument? source)
    {
        if (json.TryGetProperty(nameof(p.DisableStartupSound), out _)) return;
        // Previous JSON had a combined option. A manually configured fragment keeps
        // its original content, enabled state and confirmation requirement.
        if (ExtraOwns(p)) return;
        p.DisableStartupSound = p.TurnOffSystemSounds;
        if (source == null) return;
        var native = NativeValue(source);
        var legacy = LegacyValue(source);
        p.DisableStartupSound = native != null && legacy != null && (native == true || p.TurnOffSystemSounds);
        if (native == true && p.ImportedXml is { BaselineXml.Length: > 0 } data)
        {
            var baseline = XmlMerge.Read(data.BaselineXml);
            if (NativeValue(baseline) != false) return;
            NativeSetupXml.Add(NativePreferences.Component(baseline, Component, p.Architecture), Element, "true");
            data.BaselineXml = baseline.OuterXml;
        }
    }

    internal static void Apply(XmlDocument doc, InstallPlan p)
    {
        if (!p.DisableStartupSound) return;
        if (ExtraOwns(p))
            throw new ConfigurationValidationException(nameof(p.DisableStartupSound), UiText.Source("v163.startupSound.conflict"));
        NativeSetupXml.Add(NativePreferences.Component(doc, Component, p.Architecture), Element, "true");
    }

    internal static void PrepareMerge(XmlDocument source, XmlDocument baseline, XmlDocument updated, InstallPlan plan)
    {
        var native = NativeValue(source);
        if (plan.DisableStartupSound)
        {
            var legacy = LegacyValue(source);
            if (native == null || legacy == null || legacy == true && LegacyValue(baseline) != true)
                throw new ConfigurationValidationException(nameof(plan.DisableStartupSound), UiText.Source("v163.startupSound.preserved"));
        }
        // Preserve unrelated AuthUI children when the user changes just this setting.
        if (native == null || NativeSetupXml.Components(source, Component) is not [var component] ||
            !component.ChildNodes.OfType<XmlElement>().Any(n => n.LocalName != Element)) return;
        foreach (var doc in new[] {baseline, updated})
            _ = NativePreferences.Component(doc, Component, plan.Architecture);
    }
}
