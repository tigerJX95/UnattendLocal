using System.Globalization;
using UnattendLocal.Core;
using UnattendLocal.Localization;

namespace UnattendLocal.Desktop;

// Metadata stays literal, even if an image name happens to match a UI string.
public sealed class WimPresentation(WimEntry entry, bool matches)
{
    public sealed record Detail(string Label, string Value);

    public const string Missing = "—";
    private static string Show(string? value) => string.IsNullOrWhiteSpace(value) ? Missing : value;
    private static string LocalTime(DateTimeOffset? value) =>
        value?.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture) ?? Missing;
    private static string Size(ulong? bytes)
    {
        if (bytes is not ulong n) return Missing;
        if (n < 1024) return $"{n} B";
        if (n < 1024 * 1024) return $"{n / 1024m:N2} KiB";
        if (n < 1024 * 1024 * 1024) return $"{n / 1048576m:N2} MiB";
        return $"{n / 1073741824m:N2} GiB";
    }

    public bool Matches { get; } = matches;
    public int Index => entry.Index;
    public string DisplayName => Show(entry.DisplayName);
    public string ImageName => Show(entry.Name);
    public string Architecture => entry.Architecture switch
    {
        "amd64" => "x64", "arm64" => "ARM64", "arm" => "ARM", var arch => Show(arch)
    };
    public string ExpandedSize => Size(entry.ExpandedBytes);
    public string ExactSize => entry.ExpandedBytes is ulong n ? $"{n:N0} B" : Missing;
    public string Created => LocalTime(entry.Created);
    public string[] Cells => [Index.ToString(CultureInfo.InvariantCulture), DisplayName, ImageName, Architecture, ExpandedSize, Created];
    public string RowText => string.Join('\t', Cells);
    public Detail[] Details =>
    [
        new(UiText.Get("wimInfo.version"), Show(entry.Version)),
        new(UiText.Get("wimInfo.edition"), Show(entry.Edition)),
        new(UiText.Get("wimInfo.default"), Show(entry.DefaultLanguage)),
        new(UiText.Get("wimInfo.languages"), Show(string.Join(", ", entry.Languages))),
        new(UiText.Get("wimInfo.type"), Show(entry.InstallationType)),
        new(UiText.Get("wimInfo.files"), entry.FileCount?.ToString("N0") ?? Missing),
        new(UiText.Get("wimInfo.folders"), entry.DirectoryCount?.ToString("N0") ?? Missing),
        new(UiText.Get("wimInfo.modified"), LocalTime(entry.Modified))
    ];

    public string DetailsText()
    {
        string[] labels = ["index", "displayName", "name", "arch", "size", "created"];
        var lines = Cells.Select((cell, i) => UiText.Get("wimInfo." + labels[i]) + "\t" +
            (i == 4 && cell != Missing ? cell + " (" + ExactSize + ")" : cell));
        return string.Join(Environment.NewLine, lines.Concat(Details.Select(pair => pair.Label + "\t" + pair.Value)));
    }
}
