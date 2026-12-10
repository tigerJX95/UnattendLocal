using System.Xml;
using UnattendLocal.Localization;

namespace UnattendLocal.Core;

internal static class JapaneseKeyboard
{
    internal const string Default = "default";
    private const string InputProfile = "0411:00000411";
    private const string Path = "/u:unattend/u:settings[@pass='windowsPE']/u:component[@name='Microsoft-Windows-International-Core-WinPE']";

    private static XmlElement[] Nodes(XmlDocument doc, string suffix = "")
    {
        var ns = new XmlNamespaceManager(doc.NameTable);
        ns.AddNamespace("u", XmlMerge.Namespace);
        return doc.SelectNodes(Path + suffix, ns)!.OfType<XmlElement>().ToArray();
    }

    internal static string? Read(XmlDocument doc) => Nodes(doc, "/u:LayeredDriver") switch
    {
        [] => Default,
        [var node] when !node.HasAttributes && node.ChildNodes.Count == 1 &&
            node.FirstChild is XmlText && node.InnerText is "1" or "6" => node.InnerText,
        _ => null
    };

    // Older plans could specify this field in an additional XML fragment.
    internal static bool UsesFragment(InstallPlan plan) =>
        plan.XmlComponents.Any(row => row.Enabled && row.Pass == "windowsPE" &&
            row.Component == "Microsoft-Windows-International-Core-WinPE" &&
            AdditionalXmlSettings.Parse(row).DocumentElement!.ChildNodes.OfType<XmlElement>()
                .Any(node => node.LocalName == "LayeredDriver"));

    internal static void Apply(XmlDocument doc, InstallPlan plan)
    {
        string layout = plan.JapaneseKeyboardLayout;
        if (layout == Default || plan.UseGeneratedPe || plan.InteractiveLanguage) return;
        if (layout is not ("1" or "6") || plan.ImportedXml?.JapaneseKeyboardReadOnly == true)
            throw new ConfigurationValidationException(nameof(plan.JapaneseKeyboardLayout), UiText.Source("v160.keyboard.invalid"));
        if (Nodes(doc) is not [var component])
            throw new ConfigurationValidationException(nameof(plan.JapaneseKeyboardLayout), UiText.Source("v160.keyboard.invalid"));
        Write(component, layout);
    }

    private static void Write(XmlElement component, string layout)
    {
        foreach (var (name, value) in new[] { ("InputLocale", InputProfile), ("LayeredDriver", layout) })
        {
            var node = component.OwnerDocument!.CreateElement(name, XmlMerge.Namespace);
            node.InnerText = value;
            component.AppendChild(node);
        }
    }

    // An independently supplied WinPE input profile belongs to the original XML.
    // Exclude it from the generated delta, including when a user clears the driver.
    internal static void PreserveIndependentInput(XmlDocument source, XmlDocument baseline, XmlDocument updated)
    {
        var input = Nodes(source, "/u:InputLocale");
        bool hasDriver = Read(source) is "1" or "6";
        if (input.Length == 0 && !hasDriver) return;
        if (hasDriver && input is [var item] && !item.HasAttributes && item.ChildNodes.Count == 1 &&
            item.FirstChild is XmlText && item.InnerText == InputProfile) return;
        foreach (var doc in new[] {baseline, updated})
            foreach (var node in Nodes(doc, "/u:InputLocale"))
                node.ParentNode!.RemoveChild(node);
    }

    internal static void RestoreSavedPlan(InstallPlan plan, XmlDocument? source, bool hasLayout)
    {
        if (source == null || plan.ImportedXml is not {} imported) return;
        var layout = Read(source);
        imported.JapaneseKeyboardReadOnly = layout == null;
        if (hasLayout || UsesFragment(plan) || layout is not ("1" or "6") || imported.BaselineXml.Length == 0) return;
        var baseline = XmlMerge.Read(imported.BaselineXml);
        plan.JapaneseKeyboardLayout = layout;
        if (Nodes(baseline) is [var component] && Read(baseline) == Default)
        {
            Write(component, layout);
            imported.BaselineXml = baseline.OuterXml;
        }
    }
}
