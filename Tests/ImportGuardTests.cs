using System.Text;
using System.Xml;
using UnattendLocal.Core;

internal static class ImportGuardTests
{
    public static int Run()
    {
        int checks = 0;
        var failures = new List<string>();
        void Check(bool ok, string name) { if (!ok) failures.Add(name); checks++; }
        void Reject(Action action, string name)
        {
            try { action(); Check(false, name); }
            catch (Exception error) when (error is ArgumentException or XmlException) { Check(true, name); }
        }
        static string Answer(string body) => $"<unattend xmlns='{XmlMerge.Namespace}'>{body}</unattend>";
        static string Nest(int depth) => string.Concat(Enumerable.Repeat("<Group>",depth)) + string.Concat(Enumerable.Repeat("</Group>",depth));
        static string Attributes(int count) => string.Concat(Enumerable.Range(0,count).Select(i=>$" a{i}='1'"));
        foreach (string kind in new[] { "taskbar", "tiles" })
        {
            string sample = kind == "taskbar" ? ShellSettings.TaskbarExample : ShellSettings.TilesExample;
            string Layout(string extra) => sample.Replace("</LayoutModificationTemplate>", extra + "</LayoutModificationTemplate>");
            ShellSettings.ValidateDocument(kind, sample);
            ShellSettings.ValidateDocument(kind, Layout(Nest(63)));
            Reject(() => ShellSettings.ValidateDocument(kind, Layout(Nest(64))), kind + " depth");
            Reject(() => ShellSettings.ValidateDocument(kind, Layout("<?note local?>")), kind + " instruction");
            Reject(() => ShellSettings.ValidateDocument(kind, Layout("<Group" + Attributes(129) + "/>")), kind + " attributes");
            Reject(() => ShellSettings.ValidateDocument(kind, "<!DOCTYPE LayoutModificationTemplate>" + sample), kind + " DTD");
        }
        _ = XmlMerge.Read(Answer("<Group" + Attributes(128) + "/>"));
        Reject(() => XmlMerge.Read(Answer("<Group" + Attributes(129) + "/>")), "answer attributes");
        Reject(() => XmlMerge.Read(Answer(Nest(128))), "answer depth");
        Reject(() => XmlMerge.Read(Answer("<?test local?>")), "answer processing instruction");
        Reject(() => DefaultAppAssociations.CreateDraft("<DefaultAssociations>" + Nest(3) + "</DefaultAssociations>"), "association depth");
        Reject(() => AppControlSettings.ReadPolicy("<AppLockerPolicy Version='1'>" + Nest(64) + "</AppLockerPolicy>"), "app policy depth");
        const string wlan = "<WLANProfile xmlns='http://www.microsoft.com/networking/WLAN/profile/v1'><MSM><security><sharedKey><keyMaterial>sample-wireless-value</keyMaterial></sharedKey></security></MSM></WLANProfile>";
        Reject(() => WifiSettings.ReadProfile(wlan.Replace("<MSM>", Nest(64)+"<MSM>")), "wireless depth");
        string xml = Answer("<settings pass='specialize'><component name='custom'><Password>sample-password-value</Password>" +
            "<ProductKey>sample-product-value</ProductKey><Label>public-label</Label></component></settings>" +
            "<Extensions xmlns='urn:sample'><File path='profile.xml'>" + wlan + "</File></Extensions>");
        byte[] bytes = Encoding.UTF8.GetBytes(xml);
        foreach (bool english in new[]{false,true})
        {
            var preview = GeneratorService.Preview(bytes, english:english);
            Check(!preview.Contains("sample-wireless-value"), "inline wireless redaction");
            Check(!preview.Contains("sample-password-value"), "direct password redaction");
            Check(!preview.Contains("sample-product-value"), "direct product key redaction");
            Check(preview.Contains("public-label") && Encoding.UTF8.GetString(bytes) == xml, "preview keeps ordinary data and original input");
        }
        if (failures.Count>0) throw new Exception("Import safeguards: " + string.Join(", ",failures));
        return checks;
    }
}
