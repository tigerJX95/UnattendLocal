using System.Text.Json.Serialization;
using System.Globalization;
using System.Xml;
using System.Xml.Linq;
using Schneegans.Unattend;
using UnattendLocal.Localization;

namespace UnattendLocal.Core;

public class XmlComponentEntry : Observable
{
    private bool enabled;
    public bool Enabled { get => enabled; set { Set(ref enabled, value); Notify(nameof(Label)); } }
    private string component = "Microsoft-Windows-Shell-Setup";
    public string Component
    {
        get => component;
        set
        {
            if (component == value) return;
            Set(ref component, value);
            Notify(nameof(AvailablePasses));
            Notify(nameof(EditorPass));
            Notify(nameof(Label));
        }
    }
    private string pass = "specialize";
    public string Pass
    {
        get => pass;
        set
        {
            if (pass == value) return;
            Set(ref pass, value);
            Notify(nameof(EditorPass));
            Notify(nameof(Label));
        }
    }
    [JsonIgnore] public AdditionalXmlSettings.PhaseChoice[] AvailablePasses => AdditionalXmlSettings.PassesForComponent(Component);
    [JsonIgnore] public string? EditorPass
    {
        get => AdditionalXmlSettings.SupportsPass(Component, Pass) ? Pass : null;
        set
        {
            if (AdditionalXmlSettings.SupportsPass(Component, value)) Pass = value!;
        }
    }
    private string content = "";
    public string Content { get => content; set => Set(ref content, value); }
    [JsonIgnore] public string Label => global::UnattendLocal.Localization.UiText.Concat(new object?[] { global::UnattendLocal.Localization.UiText.Concat(new object?[] { (Enabled ? global::UnattendLocal.Localization.UiText.Source("text.ffb37c8f4af0") : global::UnattendLocal.Localization.UiText.Source("text.2737a5a13905")), Pass },new bool[] { false, false }), " · ", Component },new bool[]{false,false,false});
}

public static class AdditionalXmlSettings
{
    public const int MaxCount = 15, MaxLength = 131072;
    public static readonly string Example = global::UnattendLocal.Localization.UiText.Source("text.01c258b845e1");
    private static readonly Lazy<UnattendGenerator> Catalog = new(() => new());
    public static IReadOnlyList<string> Components => Catalog.Value.Components.Keys.Order(StringComparer.Ordinal).ToArray();
    public record PhaseChoice(string Id, string Label);
    public static PhaseChoice[] Passes => [new("windowsPE", global::UnattendLocal.Localization.UiText.Source("text.48694c417434")), new("offlineServicing", global::UnattendLocal.Localization.UiText.Source("text.1c69f09085d1")), new("generalize", global::UnattendLocal.Localization.UiText.Source("text.e0bfcb6182f5")), new("specialize", global::UnattendLocal.Localization.UiText.Source("text.74b1377ca623")), new("auditSystem", global::UnattendLocal.Localization.UiText.Source("text.b62eef04e8bd")), new("auditUser", global::UnattendLocal.Localization.UiText.Source("text.7df9ef1246ad")), new("oobeSystem", global::UnattendLocal.Localization.UiText.Source("text.6fe4b8c2d667"))];
    public static PhaseChoice[] PassesForComponent(string? name) =>
        name != null && Catalog.Value.Components.TryGetValue(name, out var component)
            ? Passes.Where(choice => component.Passes.Any(pass => pass.ToString() == choice.Id)).ToArray()
            : [];

    internal static bool SupportsPass(string? name, string? phase) =>
        name != null && Catalog.Value.Components.TryGetValue(name, out var component) &&
        Enum.TryParse<Pass>(phase, out var pass) && phase == pass.ToString() && component.Passes.Contains(pass);

    // These fields are parsed by existing UI controls, including after a snapshot import.
    // Letting fragments own them would create two editors for one setting on re-import.
    private static readonly Dictionary<string,string[]> Managed = new(StringComparer.Ordinal)
    {
        ["Microsoft-Windows-Setup"]=["DiskConfiguration","ImageInstall","UserData","DynamicUpdate","UseConfigurationSet","LogPath","RunSynchronous"],
        ["Microsoft-Windows-Shell-Setup"]=["ComputerName","TimeZone","ProductKey","RegisteredOwner","RegisteredOrganization","AutoLogon","UserAccounts","OOBE","FirstLogonCommands"],
        ["Microsoft-Windows-Deployment"]=["RunSynchronous"],
        ["Microsoft-Windows-International-Core"]=["InputLocale","SystemLocale","UILanguage","UILanguageFallback","UserLocale","GeoID"],
        ["Microsoft-Windows-International-Core-WinPE"]=["InputLocale","SystemLocale","UILanguage","UILanguageFallback","UserLocale","SetupUILanguage"],
        ["Microsoft-Windows-PnpCustomizationsWinPE"]=["DriverPaths"],
        ["Microsoft-Windows-TCPIP"]=["Interfaces"],
        ["Microsoft-Windows-DNS-Client"]=["Interfaces"],
        ["Microsoft-Windows-UnattendedJoin"]=["Identification"]
    };

    public static XmlComponentEntry ReadDraft(string path, XmlComponentEntry? target = null)
    {
        var row = new XmlComponentEntry
        {
            Content = TextFileImport.Read(path, MaxLength * 4L + 4, global::UnattendLocal.Localization.UiText.Source("xml.draftTooLarge"))
        };
        if (target != null)
        {
            row.Component = target.Component;
            row.Pass = target.Pass;
        }
        _ = Parse(row);
        return row;
    }

    public static void WriteDraft(string path, XmlComponentEntry row, bool overwrite = true)
    {
        _ = Parse(row);
        AtomicFile.WriteAllText(path, row.Content, new System.Text.UTF8Encoding(false), overwrite);
    }

    public static XmlComponentEntry Duplicate(InstallPlan plan, XmlComponentEntry source)
    {
        int index = plan.XmlComponents.IndexOf(source);
        if (index < 0)
            throw new ArgumentException(UiText.Source("text.d9c31bccd272"));
        if (plan.XmlComponents.Count >= MaxCount)
            throw new ArgumentException(UiText.Source("text.e0be0678cd02"));

        var draft = new XmlComponentEntry
        {
            Component = source.Component,
            Pass = source.Pass,
            Content = source.Content
        };
        plan.XmlComponents.Insert(index + 1, draft);
        return draft;
    }

    public static XmlComponentEntry CreateOemSupportDraft(string provider, string website)
    {
        if (provider.Length > 256 || provider.Any(char.IsControl))
            throw new ArgumentException(UiText.Source("xml.oem.providerError"));
        try
        {
            XmlConvert.VerifyXmlChars(provider);
        }
        catch (XmlException error)
        {
            throw new ArgumentException(UiText.Source("xml.oem.providerError"), error);
        }

        if (website.Length > 2083 || website.Any(c => char.IsWhiteSpace(c) || char.IsControl(c)) ||
            !Uri.TryCreate(website, UriKind.Absolute, out var url) ||
            url.Scheme is not ("http" or "https") || string.IsNullOrEmpty(url.Host) ||
            !string.IsNullOrEmpty(url.UserInfo) || !url.IsWellFormedOriginalString())
            throw new ArgumentException(UiText.Source("xml.oem.websiteError"));

        var element = new XElement("OEMInformation");
        if (!string.IsNullOrWhiteSpace(provider))
            element.Add(new XElement("SupportProvider", provider.Trim()));
        element.Add(new XElement("SupportURL", website));
        return new XmlComponentEntry { Content = element.ToString() };
    }

    public static XmlComponentEntry CreateOfflineDriverDraft(string paths)
    {
        XNamespace wcm = "http://schemas.microsoft.com/WMIConfig/2002/State";
        var directories = SetupDriverSettings.ReadPaths(paths);
        var elements = new XElement("DriverPaths",
            new XAttribute(XNamespace.Xmlns + "wcm", wcm.NamespaceName),
            directories.Select((path, index) => new XElement("PathAndCredentials",
                new XAttribute(wcm + "action", "add"),
                new XAttribute(wcm + "keyValue", (index + 1).ToString(CultureInfo.InvariantCulture)),
                new XElement("Path", path))));
        return new XmlComponentEntry
        {
            Component = "Microsoft-Windows-PnpCustomizationsNonWinPE",
            Pass = "offlineServicing",
            Content = elements.ToString()
        };
    }

    public static XmlComponentEntry CreateStartupSoundDraft() => new()
    {
        Component = "Microsoft-Windows-Authentication-AuthUI",
        Pass = "specialize",
        Content = "<DisableStartupSound>true</DisableStartupSound>"
    };

    public static XmlDocument Parse(XmlComponentEntry row)
    {
        if (!SupportsPass(row.Component, row.Pass))
            throw new ConfigurationValidationException(nameof(InstallPlan.XmlComponents), global::UnattendLocal.Localization.UiText.Source("text.88472f8d1d84"));
        if (string.IsNullOrWhiteSpace(row.Content) || row.Content.Length > MaxLength)
            throw new ConfigurationValidationException(nameof(InstallPlan.XmlComponents), global::UnattendLocal.Localization.UiText.Source("text.e2e5b70a48cc"));
        try
        {
            using var reader = XmlReader.Create(new StringReader("<root xmlns='" + XmlMerge.Namespace + "' xmlns:wcm='http://schemas.microsoft.com/WMIConfig/2002/State' xmlns:xsi='http://www.w3.org/2001/XMLSchema-instance'>" + row.Content + "</root>"),
                new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null, MaxCharactersInDocument = MaxLength + 1024 });
            var doc = new XmlDocument { XmlResolver = null }; doc.Load(reader);
            if(doc.SelectNodes("//processing-instruction()")!.Count>0)throw new ArgumentException(global::UnattendLocal.Localization.UiText.Source("text.bd1c5b82683e"));
            var pending=new Stack<(XmlElement Node,int Depth)>();pending.Push((doc.DocumentElement!,0));int count=0;
            while(pending.Count>0){var item=pending.Pop();if(item.Depth>64||++count>2048)throw new ArgumentException(global::UnattendLocal.Localization.UiText.Source("text.ca275b850bc5"));foreach(var child in item.Node.ChildNodes.OfType<XmlElement>())pending.Push((child,item.Depth+1));}
            var elements = doc.DocumentElement!.ChildNodes.OfType<XmlElement>().ToArray();
            if (elements.Length == 0 || doc.DocumentElement.ChildNodes.Cast<XmlNode>().Any(n => n is not (XmlElement or XmlComment or XmlWhitespace or XmlSignificantWhitespace) && !string.IsNullOrWhiteSpace(n.Value)))
                throw new ArgumentException(global::UnattendLocal.Localization.UiText.Source("text.59606a826069"));
            if (doc.SelectNodes("//*")!.Cast<XmlElement>().Any(e => e != doc.DocumentElement && (e.NamespaceURI != XmlMerge.Namespace || e.LocalName is "unattend" or "settings" or "component" or "Extensions")))
                throw new ArgumentException(global::UnattendLocal.Localization.UiText.Source("text.c1bf6135a33a"));
            if (elements.GroupBy(e => e.LocalName).Any(g => g.Count() > 1))
                throw new ArgumentException(global::UnattendLocal.Localization.UiText.Source("text.7fd7dde81ef1"));
            if(Managed.TryGetValue(row.Component ?? "",out var managed)&&elements.Any(element=>managed.Contains(element.LocalName)))
                throw new ArgumentException(global::UnattendLocal.Localization.UiText.Source("text.e5e224fffa61"));
            return doc;
        }
        catch (Exception e) when (e is XmlException or ArgumentException)
        {
            throw new ConfigurationValidationException(nameof(InstallPlan.XmlComponents), global::UnattendLocal.Localization.UiText.Concat(new object?[] { global::UnattendLocal.Localization.UiText.Source("text.3bfa38fae34b"), global::UnattendLocal.Localization.UiText.DescribeError(e) },new bool[]{false,false}), e);
        }
    }

    public static void Validate(InstallPlan plan, bool requireConsent)
    {
        if (plan.XmlComponents == null || plan.XmlComponents.Count > MaxCount || plan.XmlComponents.Any(row => row == null))
            throw new ConfigurationValidationException(nameof(InstallPlan.XmlComponents), global::UnattendLocal.Localization.UiText.Source("text.c21c4601cc0d"));
        foreach (var row in plan.XmlComponents.Where(row => row.Enabled)) _ = Parse(row);
        if (requireConsent && plan.XmlComponents.Any(row => row.Enabled) && !plan.ConfirmAdditionalXml)
            throw new ConfigurationValidationException(nameof(InstallPlan.XmlComponents), global::UnattendLocal.Localization.UiText.Source("text.a71066b92d40"));
    }

    // Add independent child settings; never replace content managed by existing controls.
    public static void Apply(XmlDocument doc, InstallPlan plan)
    {
        foreach (var row in plan.XmlComponents.Where(row => row.Enabled))
        {
            var fragment = Parse(row);
            var groups = doc.DocumentElement!.ChildNodes.OfType<XmlElement>().Where(e => e.LocalName == "settings" && e.NamespaceURI == XmlMerge.Namespace && e.GetAttribute("pass") == row.Pass).ToArray();
            if (groups.Length > 1) throw new ArgumentException(global::UnattendLocal.Localization.UiText.Source("text.6f30b6c91229"));
            if (groups.Length == 0)
            {
                var group = doc.CreateElement("settings", XmlMerge.Namespace); group.SetAttribute("pass", row.Pass); var extensions=doc.DocumentElement.ChildNodes.OfType<XmlElement>().FirstOrDefault(e=>e.NamespaceURI!=XmlMerge.Namespace); doc.DocumentElement.InsertBefore(group,extensions);
            }
            var target = NativeSetupXml.GetComponent(doc, row.Component, row.Pass, plan.Architecture);
            foreach (var child in fragment.DocumentElement!.ChildNodes.OfType<XmlElement>())
            {
                if (target.ChildNodes.OfType<XmlElement>().Any(e => e.LocalName == child.LocalName && e.NamespaceURI == child.NamespaceURI))
                    throw new ConfigurationValidationException(nameof(InstallPlan.XmlComponents), global::UnattendLocal.Localization.UiText.Concat(new object?[] { global::UnattendLocal.Localization.UiText.Source("text.985780fa809e"), row.Pass, " / ", row.Component, " / ", child.LocalName, global::UnattendLocal.Localization.UiText.Source("text.07a755a5147c") },new bool[]{false,false,false,false,false,true,false}));
                target.AppendChild(doc.ImportNode(child, true));
            }
        }
    }

    public static void RedactPreview(XmlDocument preview, InstallPlan plan, bool english = false) =>
        RedactPreview(preview, plan, key => english
            ? global::UnattendLocal.Localization.UiText.EnglishText(global::UnattendLocal.Localization.UiText.Source(key))
            : global::UnattendLocal.Localization.UiText.Source(key));

    internal static void RedactPreview(XmlDocument preview, InstallPlan plan, Func<string, string> label)
    {
        var ns = new XmlNamespaceManager(preview.NameTable); ns.AddNamespace("u", XmlMerge.Namespace);
        foreach (var row in plan.XmlComponents.Where(row => row.Enabled))
        {
            var fragment = Parse(row);
            foreach (var child in fragment.DocumentElement!.ChildNodes.OfType<XmlElement>())
                foreach (XmlElement value in preview.SelectNodes("/u:unattend/u:settings[@pass='" + row.Pass + "']/u:component[@name='" + row.Component + "']/u:" + child.LocalName, ns)!)
                {
                    value.RemoveAll(); value.InnerText = label("text.9b148fe92613");
                }
        }
    }
}
