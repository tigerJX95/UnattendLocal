using System.IO;
using System.Text;
using System.Text.Json;
using UnattendLocal.Core;
using UnattendLocal.Localization;

namespace UnattendLocal.Desktop;

public record UiDisplayPreferences(string Theme = UiPreferences.SystemTheme, string Language = DisplayLanguage.SystemDefault);

public static class UiPreferences
{
    public const string SystemTheme = "System";
    private static string DefaultPath => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "UnattendLocal", "ui-preferences.json");
    public static bool ValidLanguage(string? value) => value == DisplayLanguage.SystemDefault || UiText.IsSupported(value);
    public static bool ValidTheme(string? value) => value is SystemTheme or "Light" or "Dark";

    public static string ResolveTheme(string theme, bool appsUseLightTheme) => theme switch
    {
        SystemTheme => appsUseLightTheme ? "Light" : "Dark",
        "Light" or "Dark" => theme,
        _ => throw new ArgumentOutOfRangeException(nameof(theme))
    };

    public static UiDisplayPreferences LoadState(string? path = null)
    {
        try
        {
            path ??= DefaultPath;
            if (!File.Exists(path)) return new();
            using var doc = JsonDocument.Parse(TextFileImport.Read(path, 4096, "UI preferences file is too large."));
            if (doc.RootElement.ValueKind != JsonValueKind.Object) return new();
            string? Read(string key) => doc.RootElement.TryGetProperty(key, out var item) &&
                item.ValueKind == JsonValueKind.String ? item.GetString() : null;
            string? theme = Read("theme"), language = Read("language");
            return new(ValidTheme(theme) ? theme! : SystemTheme,
                ValidLanguage(language) ? language! : DisplayLanguage.SystemDefault);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or ArgumentException or NotSupportedException)
        { return new(); }
    }

    public static string Load(string? path = null) => LoadState(path).Theme;
    public static string LoadLanguage(string? path = null) => LoadState(path).Language;
    public static bool Save(string theme, string? path = null) =>
        ValidTheme(theme) && Write(LoadState(path) with { Theme = theme }, path);
    public static bool SaveLanguage(string language, string? path = null) =>
        ValidLanguage(language) && Write(LoadState(path) with { Language = language }, path);

    private static bool Write(UiDisplayPreferences state, string? path)
    {
        try
        {
            path = Path.GetFullPath(path ?? DefaultPath);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            AtomicFile.WriteAllText(path, JsonSerializer.Serialize(new { theme = state.Theme, language = state.Language }),
                new UTF8Encoding(false, true));
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        { return false; }
    }
}
