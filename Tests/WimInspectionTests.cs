using System.Globalization;
using UnattendLocal.Core;
using UnattendLocal.Desktop;
using UnattendLocal.Localization;

internal static class WimInspectionTests
{
    public static int Run()
    {
        int count = 0;
        void Check(bool condition, string what)
        {
            if (!condition) throw new Exception("WIM inspection: " + what);
            count++;
        }
        const string xml = """
            <WIM>
              <TOTALBYTES>100</TOTALBYTES>
              <IMAGE INDEX="7">
                <DISPLAYNAME>Windows 11 教育版</DISPLAYNAME><NAME>Education</NAME>
                <TOTALBYTES>10737418240</TOTALBYTES><DIRCOUNT>145</DIRCOUNT><FILECOUNT>3210</FILECOUNT>
                <CREATIONTIME><HIGHPART>0x019DB1DE</HIGHPART><LOWPART>0xD53E8000</LOWPART></CREATIONTIME>
                <LASTMODIFICATIONTIME><HIGHPART>27111902</HIGHPART><LOWPART>3577643008</LOWPART></LASTMODIFICATIONTIME>
                <WINDOWS>
                  <EDITIONID>Education</EDITIONID><ARCH>9</ARCH><INSTALLATIONTYPE>Client</INSTALLATIONTYPE>
                  <LANGUAGES><LANGUAGE>en-US</LANGUAGE><LANGUAGE>zh-CN</LANGUAGE><LANGUAGE>EN-US</LANGUAGE><DEFAULT>zh-CN</DEFAULT></LANGUAGES>
                  <VERSION><MAJOR>10</MAJOR><MINOR>0</MINOR><BUILD>26100</BUILD><SPBUILD>7561</SPBUILD></VERSION>
                </WINDOWS>
              </IMAGE>
              <IMAGE INDEX="3"><NAME>检查与导出</NAME><WINDOWS><ARCH>12</ARCH></WINDOWS></IMAGE>
            </WIM>
            """;
        var entries = WimCatalog.Parse(xml);
        var item = entries[0];
        Check(item.ExpandedBytes == 10737418240 && entries[1].ExpandedBytes == null, "size is per image");
        Check(item.DisplayName == "Windows 11 教育版" && item.Name == "Education", "independent names");
        Check(item.Created == DateTimeOffset.UnixEpoch && item.Modified == DateTimeOffset.UnixEpoch, "unsigned FILETIME parts");
        Check(item.Version == "10.0.26100.7561" && item.InstallationType == "Client", "version and installation");
        Check(item.FileCount == 3210 && item.DirectoryCount == 145, "counters");
        Check(item.DefaultLanguage == "zh-CN" && item.Languages.SequenceEqual(new[] { "en-US", "zh-CN" }), "language metadata");
        var plan = new InstallPlan { ImageSelection = UiText.Source("text.5965e61aee4c"), ImageName = item.DisplayName };
        Check(WimCatalog.Match(plan, entries) == null, "display name is not a selector");
        plan.ImageName = "education";
        Check(WimCatalog.Match(plan, entries) == item, "name match");
        Check(WimCatalog.Match(plan, WimCatalog.Parse(xml.Replace("检查与导出","EDUCATION"))) == null, "duplicate names");
        plan.ImageSelection = UiText.Source("text.9cbbdbe44e5d");
        plan.ImageIndex = 7;
        Check(WimCatalog.Match(plan, entries) == item, "non-sequential index");
        var row = new WimPresentation(item, true);
        var missing = new WimPresentation(entries[1], false);
        Check(row.Matches && row.Architecture == "x64" && missing.Architecture == "ARM64", "architecture presentation");
        Check(missing.DisplayName == "—" && missing.Created == "—" && missing.ExpandedSize == "—" &&
            missing.Details.All(x => x.Value == "—"), "missing fields never invented");
        Check(row.Created == DateTimeOffset.UnixEpoch.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture), "local timestamp");
        var bad = WimCatalog.Parse(xml.Replace("0x019DB1DE", "0xFFFFFFFF").Replace("3577643008", "-1")
            .Replace("10737418240", "18446744073709551616").Replace("<SPBUILD>7561</SPBUILD>", ""))[0];
        Check(bad.Created == null && bad.Modified == null && bad.ExpandedBytes == null && bad.Version == "10.0.26100",
            "invalid optional fields and partial version");
        var zero = WimCatalog.Parse("<WIM><IMAGE INDEX='1'><TOTALBYTES>0</TOTALBYTES><FILECOUNT>0</FILECOUNT></IMAGE></WIM>")[0];
        Check(new WimPresentation(zero, false).ExpandedSize == "0 B" && zero.FileCount == 0, "zero differs from absent");
        string prior = UiText.Language;
        try
        {
            foreach (var language in new[]{"zh-CN","zh-Hant","en-US","ja-JP","ko-KR","id-ID"})
            {
                UiText.SetLanguage(language);
                Check(row.Cells.Length == 6 && row.RowText.Split('\t').SequenceEqual(row.Cells), "ordered clipboard row");
                Check(row.Cells[0] == "7" && row.Cells[4].EndsWith(" GiB") && row.Cells[5] == row.Created, "cell fields");
                Check(row.Details.Length == 8 && row.Details[0].Value == "10.0.26100.7561" && row.Details[1].Value == "Education", "details");
                Check(row.DetailsText().Contains(UiText.Get("wimInfo.edition") + "\tEducation") &&
                      row.DetailsText().Contains(row.ExactSize) && row.DetailsText().Split(Environment.NewLine).Length == 14, "full copy");
                Check(missing.ImageName == "检查与导出" && missing.RowText.Contains("检查与导出"), "never translate metadata");
            }
        }
        finally { UiText.SetLanguage(prior); }
        return count;
    }
}
