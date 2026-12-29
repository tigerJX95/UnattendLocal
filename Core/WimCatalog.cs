using System.Globalization;
using System.Xml;
using System.Xml.Linq;
using UnattendLocal.Localization;

namespace UnattendLocal.Core;

public sealed record WimEntry(int Index, string Name, string Edition, string Architecture, string[] Languages)
{
    public string DisplayName { get; init; } = "";
    public ulong? ExpandedBytes { get; init; }
    public DateTimeOffset? Created { get; init; }
    public DateTimeOffset? Modified { get; init; }
    public string Version { get; init; } = "";
    public string DefaultLanguage { get; init; } = "";
    public string InstallationType { get; init; } = "";
    public ulong? FileCount { get; init; }
    public ulong? DirectoryCount { get; init; }
}

public static class WimCatalog
{
    public const int MaxMetadataBytes = 8 * 1024 * 1024;
    public static IReadOnlyList<WimEntry> Parse(string xml)
    {
        using var reader = XmlReader.Create(new StringReader(xml), new XmlReaderSettings {
            DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null, MaxCharactersInDocument = MaxMetadataBytes / 2
        });
        var root = XElement.Load(reader);
        if (root.Name != "WIM") throw new InvalidDataException();
        var entries = new List<WimEntry>();
        var indexes = new HashSet<int>();
        foreach (var image in root.Elements("IMAGE"))
        {
            if (entries.Count >= 512 || !int.TryParse((string?)image.Attribute("INDEX"), NumberStyles.None,
                CultureInfo.InvariantCulture, out int index) || index < 1 || !indexes.Add(index))
                throw new InvalidDataException();
            var windows = image.Element("WINDOWS");
            var arch = Field(windows?.Element("ARCH")) switch
            {
                "9" => "amd64", "12" => "arm64", "0" => "x86", "5" => "arm", var other => other
            };
            var languages = windows?.Element("LANGUAGES");
            var tags = languages?.Elements("LANGUAGE").Select(Field).Where(x => x.Length > 0)
                .Distinct(StringComparer.OrdinalIgnoreCase).ToArray() ?? [];
            entries.Add(new(index, Field(image.Element("NAME")), Field(windows?.Element("EDITIONID")), arch, tags)
            {
                DisplayName = Field(image.Element("DISPLAYNAME")),
                // The WIM root also has a TOTALBYTES value. Only this IMAGE's size belongs to the row.
                ExpandedBytes = Number(image.Element("TOTALBYTES")),
                Created = FileTime(image.Element("CREATIONTIME")),
                Modified = FileTime(image.Element("LASTMODIFICATIONTIME")),
                Version = ReadVersion(windows?.Element("VERSION")),
                DefaultLanguage = Field(languages?.Element("DEFAULT")),
                InstallationType = Field(windows?.Element("INSTALLATIONTYPE")),
                FileCount = Number(image.Element("FILECOUNT")),
                DirectoryCount = Number(image.Element("DIRCOUNT"))
            });
        }
        if (entries.Count == 0) throw new InvalidDataException();
        return entries.AsReadOnly();
    }

    private static string Field(XElement? element)
    {
        if (element == null) return "";
        if (element.HasElements || element.Value.Length > 1024) throw new InvalidDataException();
        return string.Concat(element.Value.Where(c => !char.IsControl(c)
            && CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.Format
            && c is not ('\u2028' or '\u2029'))).Trim();
    }

    private static ulong? Number(XElement? field) =>
        ulong.TryParse(Field(field), NumberStyles.None, CultureInfo.InvariantCulture, out var value) ? value : null;

    private static string ReadVersion(XElement? version)
    {
        if (version == null) return "";
        var parts = new List<string>();
        foreach (var key in new[] { "MAJOR", "MINOR", "BUILD", "SPBUILD" })
        {
            if (Number(version.Element(key)) is not ulong value || value > uint.MaxValue) break;
            parts.Add(value.ToString(CultureInfo.InvariantCulture));
        }
        return parts.Count < 2 ? "" : string.Join('.', parts);
    }

    private static DateTimeOffset? FileTime(XElement? time)
    {
        static bool Part(XElement? element, out uint value)
        {
            string text = Field(element);
            var style = NumberStyles.None;
            if (text.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
            {
                text = text[2..];
                style = NumberStyles.AllowHexSpecifier;
            }
            return uint.TryParse(text, style, CultureInfo.InvariantCulture, out value);
        }
        if (!Part(time?.Element("HIGHPART"), out uint high) || !Part(time?.Element("LOWPART"), out uint low))
            return null;
        ulong ticks = ((ulong)high << 32) | low;
        if (ticks == 0 || ticks > (ulong)DateTime.MaxValue.ToFileTimeUtc()) return null;
        return new DateTimeOffset(DateTime.FromFileTimeUtc((long)ticks));
    }

    // DISPLAYNAME is descriptive. Only the real index or NAME can identify the installation target.
    public static WimEntry? Match(InstallPlan p, IReadOnlyList<WimEntry> entries)
    {
        IEnumerable<WimEntry> matches;
        if (p.ImageSelection == UiText.Source("text.9cbbdbe44e5d"))
            matches = entries.Where(x => x.Index == p.ImageIndex);
        else if (p.ImageSelection == UiText.Source("text.5965e61aee4c"))
            matches = entries.Where(x => x.Name.Length > 0 && string.Equals(x.Name, p.ImageName?.Trim(), StringComparison.OrdinalIgnoreCase));
        else return null;
        var selected = matches.Take(2).ToArray();
        return selected.Length == 1 ? selected[0] : null;
    }

    // Logical SKU IDs from WindowsEdition.json. NAME, DISPLAYNAME and the index
    // locate a row but cannot establish its edition, key validity or activation.
    private static readonly Dictionary<string, string> EditionIds = new(StringComparer.Ordinal)
    {
        ["home"] = "Core", ["home_n"] = "CoreN", ["home_single"] = "CoreSingleLanguage",
        ["pro"] = "Professional", ["pro_n"] = "ProfessionalN",
        ["pro_education"] = "ProfessionalEducation", ["pro_education_n"] = "ProfessionalEducationN",
        ["pro_workstations"] = "ProfessionalWorkstation", ["pro_workstations_n"] = "ProfessionalWorkstationN",
        ["education"] = "Education", ["education_n"] = "EducationN",
        ["enterprise"] = "Enterprise", ["enterprise_n"] = "EnterpriseN"
    };

    public enum EditionResult { NotSelected, Unknown, Compatible, Conflict }

    public static EditionResult CompareEdition(InstallPlan plan, WimEntry? match)
    {
        if (match is null) return EditionResult.NotSelected;
        if (plan.UseGeneratedPe || plan.EditionMode != UiText.Source("text.cc706914a2ad")
            || string.IsNullOrEmpty(plan.EditionId) || !EditionIds.TryGetValue(plan.EditionId, out var expected)
            || !EditionIds.Values.Contains(match.Edition, StringComparer.OrdinalIgnoreCase))
            return EditionResult.Unknown;
        return expected.Equals(match.Edition, StringComparison.OrdinalIgnoreCase)
            ? EditionResult.Compatible : EditionResult.Conflict;
    }

    public static string EditionReview(InstallPlan plan, WimEntry? match)
    {
        var result = CompareEdition(plan, match);
        if (match is null) return "";
        if (plan.UseGeneratedPe) return UiText.Source("v169.wim.pe");
        if (result == EditionResult.Unknown)
            return UiText.Source(plan.EditionMode == UiText.Source("text.cc706914a2ad")
                ? "v169.wim.unknown" : "v169.wim.manual");
        return UiText.Format(result == EditionResult.Compatible ? "v169.wim.ok" : "v169.wim.conflict",
            GeneratorService.EditionLabel(plan.EditionId, plan.EditionId), UiText.Arg(match.Index),
            UiText.Arg(string.IsNullOrEmpty(match.Name) ? "—" : ReviewDisplay.Field(match.Name)),
            UiText.Arg(match.Edition));
    }

    public static string Review(InstallPlan p, IReadOnlyList<WimEntry> entries)
    {
        if (p.ImageSelection != UiText.Source("text.9cbbdbe44e5d") && p.ImageSelection != UiText.Source("text.5965e61aee4c"))
            return UiText.Source("v167.wimManual");
        var item = Match(p, entries);
        if (item == null) return UiText.Source("v167.wimMissing");
        var notes = new List<string> { UiText.Format("v167.wimFound", UiText.Arg(item.Index)) };
        if (item.Architecture is "x86" or "amd64" or "arm64" or "arm"
            && !item.Architecture.Equals(p.Architecture, StringComparison.OrdinalIgnoreCase))
            notes.Add(UiText.Source("v167.wimArch"));
        if (!p.InteractiveLanguage && item.Languages.Length > 0 &&
            !item.Languages.Contains(p.ImageLanguage, StringComparer.OrdinalIgnoreCase)
            && !item.DefaultLanguage.Equals(p.ImageLanguage, StringComparison.OrdinalIgnoreCase))
            notes.Add(UiText.Source("v167.wimLanguage"));
        return UiText.Join("\n", notes);
    }
}
