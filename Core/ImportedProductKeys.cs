using System.Xml;
using UnattendLocal.Localization;

namespace UnattendLocal.Core;

// The Setup key chooses an edition. Shell-Setup is a separate, optional activation
// override. Neither is a WIM image selector or a value to recover from a comment.
internal static class ImportedProductKeys
{
    private const string SetupComponent = "/u:unattend/u:settings[@pass='windowsPE']/u:component[@name='Microsoft-Windows-Setup']";
    private const string Setup = SetupComponent + "/u:UserData/u:ProductKey";
    private const string Activation = "/u:unattend/u:settings[@pass='specialize']/u:component[@name='Microsoft-Windows-Shell-Setup']/u:ProductKey";
    private const string Placeholder = "00000-00000-00000-00000-00000";
    private static string Manual => UiText.Source("text.5056d73b13ec");
    private static string Firmware => UiText.Source("text.42a0cbd1b22f");
    private static string Generic => UiText.Source("text.cc706914a2ad");
    private static string Custom => UiText.Source("text.2a5194b6a242");

    private static string? Read(XmlDocument doc, XmlNamespaceManager ns, string path)
        => NativeSetupXml.ReadScalar(doc.SelectNodes(path, ns)!)?.Trim();

    // Existing read-only imports can contain exact copies of the entire Setup
    // component. XmlMerge preserves these unchanged and refuses ambiguous edits.
    // Duplicated fields within a component must still fail credential review.
    private static bool RepeatedSetup(XmlDocument doc, XmlNamespaceManager ns)
    {
        var components = doc.SelectNodes(SetupComponent, ns)!.OfType<XmlElement>().ToArray();
        if (components.Length < 2 || components[0].SelectNodes("u:UserData/u:ProductKey", ns)!.Count != 1)
            return false;
        string first = components[0].OuterXml;
        return components.Skip(1).All(c => c.OuterXml == first);
    }

    internal static bool AmbiguousSetup(XmlDocument doc, XmlNamespaceManager ns)
    {
        var fields = doc.SelectNodes(Setup, ns)!;
        if (fields.Count == 0) return false;
        if (fields.Count > 1 && !RepeatedSetup(doc, ns)) return true;
        var field = fields[0]!;
        var show = field.SelectNodes("u:WillShowUI", ns)!;
        return field.SelectNodes("u:Key", ns)!.Count > 1 ||
               show.Count > 0 && NativeSetupXml.ReadScalar(show) == null;
    }

    internal static bool AmbiguousActivation(XmlDocument doc, XmlNamespaceManager ns)
        => doc.SelectNodes(Activation, ns)!.Count > 1;

    internal static void ReadIntoPlan(XmlDocument doc, XmlNamespaceManager ns, InstallPlan p,
        GeneratorService service, bool snapshot, List<string> notes)
    {
        var setups = doc.SelectNodes(Setup, ns)!;
        var setup = setups.Count == 1 || setups.Count > 1 && RepeatedSetup(doc, ns) ? setups[0] : null;
        string? Field(string name) => setup == null ? null :
            NativeSetupXml.ReadScalar(setup.SelectNodes("u:" + name, ns)!)?.Trim();
        string? key = Field("Key");
        string? show = Field("WillShowUI");
        string? activation = Read(doc, ns, Activation);
        string? edition = key == null ? null : service.EditionIdForKey(key);
        // A custom key is also written to specialize by the generator. A matching
        // snapshot can disambiguate an explicitly typed public key from a SKU.
        bool explicitCustom = snapshot && p.EditionMode == Custom && activation != null;
        string mode = key == null ? (show == "Never" ? Firmware : Manual)
            : key == Placeholder && show == "Always" ? Manual
            : edition != null && !explicitCustom ? Generic : Custom;
        bool separate = activation != null && (mode != Custom || snapshot && p.UseActivationKey ||
            !string.Equals(key, activation, StringComparison.OrdinalIgnoreCase));
        if (snapshot && (p.EditionMode != mode || mode == Generic && p.EditionId != edition ||
                         p.UseActivationKey != separate))
            notes.Add(UiText.Source("xml.snapshot.nativeValues"));

        p.EditionMode = mode;
        if (mode == Generic) p.EditionId = edition!;
        p.CustomProductKey = mode == Custom ? key! : "";
        p.UseActivationKey = separate;
        p.ActivationProductKey = separate ? activation! : "";
        p.NeedsInstallationKey = p.NeedsActivationKey = false;
    }

    // Older imports treated the interactive marker and case variants of public
    // keys as custom. Repair only the exact, unedited signature, including the
    // synthetic activation in the OLD baseline. Never modify the source XML.
    internal static void NormalizeLoaded(InstallPlan p, XmlDocument? source)
    {
        if (source == null || p.ImportedXml is not { BaselineXml.Length: > 0, Blockers.Length: 0 } data ||
            p.UseGeneratedPe || p.EditionMode != Custom || p.UseActivationKey || p.NeedsInstallationKey ||
            p.NeedsActivationKey || p.ActivationProductKey.Length != 0) return;
        var ns = new XmlNamespaceManager(source.NameTable);
        ns.AddNamespace("u", XmlMerge.Namespace);
        string? raw = NativeSetupXml.ReadScalar(source.SelectNodes(Setup + "/u:Key", ns)!);
        if (raw == null || raw != p.CustomProductKey || AmbiguousSetup(source, ns) ||
            source.SelectSingleNode(Activation, ns) != null) return;
        string? show = Read(source, ns, Setup + "/u:WillShowUI");
        string key = raw.Trim();
        bool manual = key == Placeholder && show == "Always";
        string? edition = null;
        if (!manual)
        {
            if (show != "OnError" || raw == key.ToUpperInvariant() || !GeneratorService.HasProductKeyFormat(key)) return;
            edition = new GeneratorService().EditionIdForKey(key);
            if (edition == null) return;
        }
        var baseline = XmlMerge.Read(data.BaselineXml);
        if (AmbiguousSetup(baseline, ns) || Read(baseline, ns, Setup + "/u:WillShowUI") != "OnError" ||
            Read(baseline, ns, Setup + "/u:Key") != key.ToUpperInvariant() ||
            Read(baseline, ns, Activation) != key.ToUpperInvariant()) return;
        var automatic = baseline.SelectSingleNode(Activation, ns)!;
        automatic.ParentNode!.RemoveChild(automatic);
        if (manual) baseline.SelectSingleNode(Setup + "/u:WillShowUI", ns)!.InnerText = "Always";
        data.BaselineXml = baseline.OuterXml;
        p.EditionMode = manual ? Manual : Generic;
        if (edition != null) p.EditionId = edition;
        p.CustomProductKey = "";
    }

    // Compare key casing only in the two native locations. The original bytes,
    // snapshot digest, passwords, image names and third-party nodes stay untouched.
    internal static bool IsNativeKey(XmlElement e)
    {
        static XmlElement? Parent(XmlElement? child, string name) =>
            child?.ParentNode is XmlElement parent && parent.NamespaceURI == XmlMerge.Namespace &&
            parent.LocalName == name ? parent : null;
        if (e.NamespaceURI != XmlMerge.Namespace || e.LocalName is not ("Key" or "ProductKey")) return false;
        bool setup = e.LocalName == "Key";
        var component = Parent(setup ? Parent(Parent(e, "ProductKey"), "UserData") : e, "component");
        var settings = Parent(component, "settings");
        return component?.GetAttribute("name") == (setup ? "Microsoft-Windows-Setup" : "Microsoft-Windows-Shell-Setup") &&
               settings?.GetAttribute("pass") == (setup ? "windowsPE" : "specialize") &&
               settings?.ParentNode == e.OwnerDocument!.DocumentElement;
    }
}
