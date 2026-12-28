namespace UnattendLocal.Localization;

/// <summary>Maps a Windows UI language to a shipped display pack, independent of number formats and Setup.</summary>
public static class DisplayLanguage
{
    // Deliberately outside the language-code grammar. Never use it as a path or CultureInfo.
    public const string SystemDefault = "System";

    public static string Resolve(string preference, string? windowsLanguage)
    {
        if (preference != SystemDefault)
            return UiText.IsSupported(preference) ? preference : throw new ArgumentOutOfRangeException(nameof(preference));

        var languages = UiText.BuiltInLanguages;
        var exact = languages.FirstOrDefault(x => string.Equals(x.Code, windowsLanguage, StringComparison.OrdinalIgnoreCase));
        if (exact != null) return exact.Code;

        string[] tags = (windowsLanguage ?? "").Replace('_', '-').ToLowerInvariant().Split('-');
        var primary = tags[0];
        if (primary == "zh")
        {
            // Explicit script takes precedence over region (for example zh-Hans-HK).
            return tags.ElementAtOrDefault(1) switch
            {
                "hant" or "cht" or "tw" or "hk" or "mo" => "zh-Hant",
                _ => "zh-CN"
            };
        }
        // Never auto-select an arbitrary external pack, or guess between multiple regional variants.
        var family = languages.Where(x => x.Code.Split('-')[0] == primary).ToArray();
        return family.Length == 1 ? family[0].Code : "en-US";
    }
}
