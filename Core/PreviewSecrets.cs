using System.Xml;

namespace UnattendLocal.Core;

// Operate on the separate preview document only. Imported settings can use direct
// text, structured values, or a vendor namespace. Do not rely on the parent path.
internal static class PreviewSecrets
{
    public static void Mask(XmlDocument preview, Func<string, string> label)
    {
        var pending = new Stack<XmlElement>();
        pending.Push(preview.DocumentElement!);
        while (pending.TryPop(out var field))
        {
            switch (field.LocalName)
            {
                case "WLANProfile":
                case "keyMaterial":
                    Replace(field, label("text.838cc513a5e2"));
                    break;
                case "MachinePassword":
                case "AccountData":
                    Replace(field, label("text.b8de0a664760"));
                    break;
                case "ProductKey":
                    MaskValue(field, "Key", "WillShowUI", label("text.abf82a99491a"));
                    break;
                case "Password":
                case "AdministratorPassword":
                    var component = field.SelectSingleNode("ancestor::*[local-name()='component'][1]/@name")?.Value;
                    string key = component switch
                    {
                        "Microsoft-Windows-PnpCustomizationsWinPE" or "Microsoft-Windows-PnpCustomizationsNonWinPE" => "text.ce9d3225eb28",
                        "Microsoft-Windows-UnattendedJoin" => "text.b8de0a664760",
                        _ => "text.a87e466de86e"
                    };
                    MaskValue(field, "Value", "PlainText", label(key));
                    break;
                default:
                    foreach (var child in field.ChildNodes.OfType<XmlElement>()) pending.Push(child);
                    break;
            }
        }
    }

    private static void Replace(XmlElement field, string mask)
    {
        field.RemoveAll();
        field.InnerText = mask;
    }

    private static void MaskValue(XmlElement field, string value, string flag, string mask)
    {
        // Retain standard boolean / UI flags. Mask the whole field for mixed or unknown content.
        if (!field.HasChildNodes || field.HasAttributes ||
            !field.ChildNodes.Cast<XmlNode>().All(n => n is XmlElement e && (e.LocalName == value ||
                e.LocalName == flag && !e.HasAttributes && !e.ChildNodes.OfType<XmlElement>().Any() &&
                e.InnerText is "true" or "false" or "1" or "0" or "Always" or "Never" or "OnError")))
        {
            Replace(field, mask);
            return;
        }
        foreach (var part in field.ChildNodes.OfType<XmlElement>().Where(e => e.LocalName == value))
            Replace(part, mask);
    }
}
