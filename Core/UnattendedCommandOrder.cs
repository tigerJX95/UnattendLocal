using System.Globalization;
using System.Xml;
using UnattendLocal.Localization;

namespace UnattendLocal.Core;

internal static class UnattendedCommandOrder
{
    internal const int Maximum = 500;
    private const string Setup = "Microsoft-Windows-Setup";
    private const string Deployment = "Microsoft-Windows-Deployment";

    internal static void Validate(XmlDocument doc, InstallPlan plan)
    {
        var ns = new XmlNamespaceManager(doc.NameTable);
        ns.AddNamespace("u", XmlMerge.Namespace);
        const string lists = $"/u:unattend/u:settings[@pass='windowsPE']/u:component[@name='{Setup}']/u:RunSynchronous"
            + $" | /u:unattend/u:settings[@pass='specialize' or @pass='auditUser']/u:component[@name='{Deployment}']/u:RunSynchronous";
        string field = plan.ImportedXml != null ? nameof(plan.ImportedXml) : nameof(plan.XmlComponents);
        foreach (XmlElement list in doc.SelectNodes(lists, ns)!)
        {
            var component = (XmlElement)list.ParentNode!;
            var settings = (XmlElement)component.ParentNode!;
            string location = $"{settings.GetAttribute("pass")}/{component.GetAttribute("name")}/RunSynchronous";
            var seen = new HashSet<int>();
            foreach (XmlElement command in list.SelectNodes("u:RunSynchronousCommand", ns)!)
            {
                if (!TryRead(command, ns, NumberStyles.Integer, out int order) || order is < 1 or > Maximum)
                    throw new ConfigurationValidationException(field, UiText.Format("v158.commandOrder.range", location));
                if (!seen.Add(order))
                    throw new ConfigurationValidationException(field, UiText.Format("v158.commandOrder.duplicate",
                        location, order.ToString(CultureInfo.InvariantCulture)));
            }
        }
    }

    internal static bool TryRead(XmlElement command, XmlNamespaceManager ns, NumberStyles styles, out int order)
    {
        order = 0;
        var elements = command.SelectNodes("u:Order", ns)!;
        return elements.Count == 1 && int.TryParse(elements[0]!.InnerText, styles, CultureInfo.InvariantCulture, out order);
    }
}
