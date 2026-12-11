using System.Globalization;
using System.Xml;
using UnattendLocal.Localization;

namespace UnattendLocal.Core;

internal static class ImportedPeConversion
{
    private const string Setup = "Microsoft-Windows-Setup";
    private const string International = "Microsoft-Windows-International-Core-WinPE";

    public static bool CanAttempt(ImportedXml? data)
    {
        if (data is not { OriginalOmitted: false, SourceXml.Length: > 0, BaselineXml.Length: > 0 }) return false;
        return XmlMerge.Read(data.SourceXml).SelectSingleNode("//*[local-name()='PEScriptCopy']") == null;
    }

    internal static void RequireConfirmation(InstallPlan plan)
    {
        var data = plan.ImportedXml!;
        if (!data.CanConvertToGeneratedPe)
            throw new ConfigurationValidationException(nameof(InstallPlan.ImportedXml), UiText.Source("v160.pe.importLocked"));
        var source = XmlMerge.Read(data.SourceXml);
        var baseline = XmlMerge.Read(data.BaselineXml);
        var replacements = Replacements(source, baseline, plan.Architecture);
        if (!plan.ConfirmPeModeConversion)
            throw new ConfigurationValidationException(nameof(InstallPlan.ConfirmPeModeConversion), ConfirmationMessage(replacements));
    }

    internal static void Describe(InstallPlan plan, ImportedXml data)
    {
        data.CanConvertToGeneratedPe = CanAttempt(data);
        if (!data.CanConvertToGeneratedPe) return;
        try
        {
            var replacements = Replacements(XmlMerge.Read(data.SourceXml), XmlMerge.Read(data.BaselineXml), plan.Architecture);
            data.PeConversionMessage = ConfirmationMessage(replacements);
            data.CanConfirmPeConversion = true;
        }
        catch (ConfigurationValidationException error)
        {
            data.PeConversionMessage = error.Message;
            data.CanConfirmPeConversion = false;
        }
    }

    private static string ConfirmationMessage(string[] replacements) =>
        replacements.Length == 0 ? UiText.Source("v160.pe.convertEmpty") :
            UiText.Format("v160.pe.convertPending", [string.Join(", ", replacements)]);

    // Called with temporary DOMs. The original and its stored baseline remain available
    // when the user returns to Setup or exports a draft.
    internal static void Prepare(InstallPlan plan, XmlDocument source, XmlDocument baseline)
    {
        if (!plan.UseGeneratedPe || plan.ImportedXml!.GeneratedPeEditable) return;
        var names = Replacements(source, baseline, plan.Architecture);
        foreach (var doc in new[] { source, baseline })
        {
            foreach (var node in doc.SelectNodes($"/*[local-name()='unattend']/*[local-name()='settings'][@pass='windowsPE']/*[local-name()='component'][@name='{Setup}']/*")!.OfType<XmlElement>().ToArray())
                {
                    if (names.Contains(node.LocalName)) node.ParentNode!.RemoveChild(node);
                    else if (node.LocalName == "UserData" && names.Contains("UserData/ProductKey"))
                        foreach (var key in node.ChildNodes.OfType<XmlElement>().Where(child => child.LocalName == "ProductKey").ToArray())
                            node.RemoveChild(key);
                }
        }
    }

    // Setup and PE can use the same upstream Build container. Commit describes
    // the originating generator, whereas PEScriptCopy is part of deployment.
    internal static void PreserveBuildMetadata(XmlDocument source, XmlDocument before, XmlDocument after)
    {
        const string ns = "https://schneegans.de/windows/unattend-generator/";
        static XmlElement? Extensions(XmlDocument doc) => doc.DocumentElement?["Extensions", ns];
        static XmlElement? Build(XmlDocument doc) => Extensions(doc)?["Build", ns];
        if ((Build(before)?["PEScriptCopy", ns] == null) == (Build(after)?["PEScriptCopy", ns] == null)) return;
        var original = Build(source);
        foreach (var doc in new[] {before, after})
        {
            var build = Build(doc);
            if (build?["Commit", ns] is {} commit) build.RemoveChild(commit);
            if (original?["Commit", ns] is {} provenance)
            {
                var ext = Extensions(doc) ?? (XmlElement)doc.DocumentElement!.AppendChild(doc.CreateElement("Extensions", ns))!;
                build ??= (XmlElement)ext.AppendChild(doc.CreateElement("Build", ns))!;
                build.PrependChild(doc.ImportNode(provenance, true));
            }
            else if (build is { HasChildNodes: false, HasAttributes: false })
                build.ParentNode!.RemoveChild(build);
        }
    }

    internal static void VerifyMerged(InstallPlan plan, XmlDocument merged, XmlDocument generated)
    {
        if (!plan.UseGeneratedPe || plan.ImportedXml!.GeneratedPeEditable) return;
        static string[] Deployment(XmlDocument doc) =>
            doc.SelectNodes("/*[local-name()='unattend']/*[local-name()='settings'][@pass='windowsPE']/*[local-name()='component']/*[local-name()='RunSynchronous' or local-name()='RunAsynchronous' or local-name()='DiskConfiguration' or local-name()='ImageInstall' or local-name()='UseConfigurationSet'] | //*[local-name()='PEScriptCopy']")!
                .OfType<XmlElement>().Select(XmlMerge.Canonical).Order(StringComparer.Ordinal).ToArray();
        if (!Deployment(merged).SequenceEqual(Deployment(generated), StringComparer.Ordinal))
            throw new ConfigurationValidationException(nameof(InstallPlan.UseGeneratedPe), UiText.Source("v160.pe.convertMergedConflict"));
    }

    private static string[] Replacements(XmlDocument source, XmlDocument baseline, string architecture)
    {
        var original = PeComponents(source);
        var expected = PeComponents(baseline);
        if (original.Select(node => node.GetAttribute("name")).Distinct().Count() != original.Length)
            throw Conflict("windowsPE");
        var remove = new HashSet<string>(StringComparer.Ordinal);
        foreach (var component in original)
        {
            string name = component.GetAttribute("name");
            if (component.GetAttribute("processorArchitecture") != architecture ||
                name is not (Setup or International))
                throw Conflict(name);
            if (name == International)
            {
                if (JapaneseKeyboard.Read(source) is "1" or "6") remove.Add("LayeredDriver");
                continue;
            }
            var peer = expected.SingleOrDefault(item => item.GetAttribute("name") == name);
            var children = component.ChildNodes.OfType<XmlElement>().ToArray();
            if (children.Select(node => node.LocalName).Distinct().Count() != children.Length)
                throw Conflict(Setup);
            foreach (var child in children)
            {
                if (child.NamespaceURI != XmlMerge.Namespace) throw Conflict(child.LocalName);
                if (child.LocalName is "EnableFirewall" or "EnableNetwork") continue;
                if (child.LocalName == "UseConfigurationSet")
                {
                    if (child.HasAttributes || child.ChildNodes.OfType<XmlElement>().Any() ||
                        child.InnerText.Trim() is not ("false" or "true" or "0" or "1"))
                        throw Conflict(child.LocalName);
                    remove.Add(child.LocalName);
                    continue;
                }
                if (child.LocalName == "UserData")
                {
                    // The general Setup/EULA values can be merged. Installation keys
                    // are dropped only when the imported value was fully recognized.
                    var key = child.ChildNodes.OfType<XmlElement>().FirstOrDefault(x => x.LocalName == "ProductKey");
                    if (key == null) continue;
                    if (child.ChildNodes.OfType<XmlElement>().Count(x => x.LocalName == "ProductKey") != 1)
                        throw Conflict("UserData/ProductKey");
                    var knownKey = peer?.SelectSingleNode("*[local-name()='UserData']/*[local-name()='ProductKey']") as XmlElement;
                    if (!XmlMerge.Equal(key, knownKey) && !KnownProductKey(key)) throw Conflict("UserData/ProductKey");
                    remove.Add("UserData/ProductKey");
                    continue;
                }
                var known = peer?.ChildNodes.OfType<XmlElement>().SingleOrDefault(x => x.LocalName == child.LocalName);
                if (child.LocalName == "ImageInstall")
                {
                    if (!KnownImageInstall(child, known, source)) throw Conflict(child.LocalName);
                    remove.Add(child.LocalName);
                }
                else if (child.LocalName is "DiskConfiguration" or "RunSynchronous" or "DynamicUpdate" or "LogPath")
                {
                    if (!XmlMerge.Equal(child, known)) throw Conflict(child.LocalName);
                    remove.Add(child.LocalName);
                }
                else
                    throw Conflict(child.LocalName);
            }
        }
        return remove.Order(StringComparer.Ordinal).ToArray();
    }

    private static bool KnownProductKey(XmlElement node)
    {
        var fields = node.ChildNodes.OfType<XmlElement>().ToArray();
        if (node.NamespaceURI != XmlMerge.Namespace || node.HasAttributes ||
            fields.Select(field => field.LocalName).Distinct().Count() != fields.Length ||
            fields.Any(field => field.HasAttributes || field.NamespaceURI != XmlMerge.Namespace ||
                field.ChildNodes.OfType<XmlElement>().Any())) return false;
        return fields.Length > 0 && fields.All(field => field.LocalName switch
        {
            "WillShowUI" => field.InnerText.Trim() is "Always" or "OnError" or "Never",
            "Key" => GeneratorService.HasProductKeyFormat(field.InnerText.Trim()),
            _ => false
        });
    }

    private static bool KnownImageInstall(XmlElement node, XmlElement? baseline, XmlDocument document)
    {
        var ns = new XmlNamespaceManager(document.NameTable);
        ns.AddNamespace("u", XmlMerge.Namespace);
        var selection = ImageSelectionXml.Read(document, ns);
        if (selection.IsReadOnly) return false;
        // The entire ImageInstall subtree is removed on takeover. Every setting in it
        // must therefore belong to a supported shape, including attributes on leaves.
        foreach (XmlElement element in node.SelectNodes("descendant-or-self::*")!)
        {
            if (element.NamespaceURI != XmlMerge.Namespace) return false;
            foreach (XmlAttribute attribute in element.Attributes)
            {
                if (attribute.NamespaceURI == "http://www.w3.org/2000/xmlns/") continue;
                if (element.LocalName != "MetaData" || attribute.NamespaceURI != "http://schemas.microsoft.com/WMIConfig/2002/State" ||
                    attribute.LocalName != "action" || attribute.Value != "add") return false;
            }
            if (element.ChildNodes.OfType<XmlElement>().Any() && !NativeSetupXml.NoSignificantText(element)) return false;
        }
        if (node.ChildNodes.OfType<XmlElement>().ToArray() is not [var image] || image.LocalName != "OSImage") return false;
        var children = image.ChildNodes.OfType<XmlElement>().ToArray();
        if (!NativeSetupXml.NoSignificantText(image) || children.Select(child => child.LocalName).Distinct().Count() != children.Length) return false;
        foreach (var child in children)
        {
            var fields = child.ChildNodes.OfType<XmlElement>().ToArray();
            switch (child.LocalName)
            {
                case "InstallFrom":
                    if (fields.Length == 0 && NativeSetupXml.NoSignificantText(child)) break;
                    if (fields is not [{ LocalName: "MetaData" }] ||
                        selection.Method is not (ImageSelectionXml.Kind.Index or ImageSelectionXml.Kind.Name))
                        return false;
                    break;
                case "InstallTo":
                    if (!fields.Select(field => field.LocalName).Order().SequenceEqual(new[] { "DiskID", "PartitionID" }) ||
                        fields.Any(field => field.ChildNodes.OfType<XmlElement>().Any() ||
                            !int.TryParse(field.InnerText.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out int id) ||
                            id < (field.LocalName == "DiskID" ? 0 : 1))) return false;
                    break;
                case "Compact":
                    // CompactOS is carried by its own importer. Only replace its recognized baseline.
                    if (fields.Length != 0 || !XmlMerge.Equal(child, baseline?["OSImage", XmlMerge.Namespace]?["Compact", XmlMerge.Namespace])) return false;
                    break;
                case "InstallToAvailablePartition":
                    if (fields.Length != 0 || child.InnerText.Trim() is not ("true" or "false" or "0" or "1")) return false;
                    break;
                case "WillShowUI":
                    if (fields.Length != 0 || child.InnerText.Trim() is not ("Always" or "OnError" or "Never")) return false;
                    break;
                default:
                    return false;
            }
        }
        return true;
    }

    private static XmlElement[] PeComponents(XmlDocument doc)
    {
        var stages = doc.SelectNodes("/*[local-name()='unattend']/*[local-name()='settings'][@pass='windowsPE']")!.OfType<XmlElement>().ToArray();
        if (stages.Length > 1 || stages.Any(stage => stage.NamespaceURI != XmlMerge.Namespace))
            throw Conflict("windowsPE");
        var components = stages.SelectMany(stage => stage.ChildNodes.OfType<XmlElement>()).ToArray();
        if (components.Any(node => node.LocalName != "component" || node.NamespaceURI != XmlMerge.Namespace))
            throw Conflict("windowsPE");
        return components;
    }

    private static ConfigurationValidationException Conflict(string path) =>
        new(nameof(InstallPlan.UseGeneratedPe), UiText.Format("v160.pe.convertConflict", [path]));
}
