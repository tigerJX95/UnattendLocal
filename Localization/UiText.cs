using System.Collections.Concurrent;
using System.ComponentModel;
using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace UnattendLocal.Localization;

// Canonical source values never depend on the display language. Only presentation
// adapters call Translate/Get. This preserves existing plans and generated XML.
public static class UiText
{
    private sealed record Entry(string Source, string[] Contexts, bool[] RawArgs, bool Opaque = false, string[]? ProtectedTokens = null, string[]? FilterPatterns = null, bool StructuredLines = false);
    private sealed record Projection(string? Key, string[] Parts, bool[] Raw, string? Separator = null, int Line = -1, int Part = -1);
    public sealed class LanguageState : INotifyPropertyChanged
    {
        public event PropertyChangedEventHandler? PropertyChanged;
        public int Revision { get; private set; }
        public string this[string key] => UiText.Get(key);
        internal void Changed() { Revision++; PropertyChanged?.Invoke(this, new(nameof(Revision))); PropertyChanged?.Invoke(this, new("Item[]")); }
    }
    public static LanguageState State { get; } = new();
    public static event EventHandler? LanguageChanged;
    public static string Language { get; private set; } = "zh-CN";
    public static bool IsEnglish => Language == "en-US";
    public static bool IsTraditionalChinese => Language == "zh-Hant";
    private static readonly JsonSerializerOptions Json = new() { PropertyNameCaseInsensitive = true };
    private static readonly JsonSerializerOptions ExternalJson = new() { PropertyNameCaseInsensitive = true, AllowDuplicateProperties = false };
    private static readonly Encoding ExternalUtf8 = new UTF8Encoding(true, true);
    private static readonly Encoding[] ExternalBomEncodings =
    [
        new UTF32Encoding(false, true, true), new UTF32Encoding(true, true, true),
        new UnicodeEncoding(false, true, true), new UnicodeEncoding(true, true, true),
        ExternalUtf8
    ];
    // Keep token matching linear for untrusted language packs. Boundary checks
    // below preserve escaped-brace behavior without unsupported lookarounds.
    private static readonly Regex PlaceholderPattern = new(@"\{\d+(?:,[^{}]+)?(?::[^{}]+)?\}", RegexOptions.CultureInvariant | RegexOptions.NonBacktracking, TimeSpan.FromMilliseconds(250));
    private static readonly Dictionary<string, Entry> Catalog = Read<Dictionary<string, Entry>>("catalog");
    private static readonly IReadOnlyList<UiLanguage> RegisteredLanguages = Array.AsReadOnly(Read<UiLanguage[]>("languages"));
    // Drafts created by the contributor tool have a manifest entry but no localized menu key.
    public static IReadOnlyList<UiLanguage> BuiltInLanguages { get; } = Array.AsReadOnly(
        RegisteredLanguages.Where(item => Catalog.ContainsKey("language.menu." + item.Code)).ToArray());
    public static IEnumerable<string> BuiltInCodes => BuiltInLanguages.Select(item => item.Code);
    private static readonly Dictionary<string, Dictionary<string, string>> BuiltInPacks =
        BuiltInCodes.ToDictionary(code => code, code => Read<Dictionary<string, string>>(code), StringComparer.Ordinal);
    private static Dictionary<string, string> Chinese => BuiltInPacks["zh-CN"];
    private static Dictionary<string, string> English => BuiltInPacks["en-US"];
    public static IReadOnlyDictionary<string, string> ResourcesFor(string code) => BuiltInPacks[code];
    private static readonly Dictionary<string, string> SourceKeys = Catalog.GroupBy(p => p.Value.Source).ToDictionary(g => g.Key, g => g.First().Key, StringComparer.Ordinal);
    private static readonly Dictionary<string, string> NormalizedKeys = Catalog.Where(p => p.Value.Source.Any(c => c is >= '\u4e00' and <= '\u9fff')).GroupBy(p => Normalize(p.Value.Source)).ToDictionary(g => g.Key, g => g.First().Key, StringComparer.Ordinal);
    private static readonly ConcurrentDictionary<string, Projection> Projections = new(StringComparer.Ordinal);
    // Application-authored help remains alive with its cached view models. Keep
    // that small immutable graph separate from bounded, transient diagnostics.
    private static readonly ConcurrentDictionary<string, Projection> Authored = new(StringComparer.Ordinal);
    private static readonly Dictionary<string, Dictionary<string, string>> Overrides = new();
    public static IReadOnlyDictionary<string, string> SourceResources => Chinese;
    public static IReadOnlyDictionary<string, string> EnglishResources => English;
    public static IReadOnlyDictionary<string, string> TraditionalChineseResources => ResourcesFor("zh-Hant");
    public static IReadOnlyDictionary<string,string> JapaneseResources => ResourcesFor("ja-JP");
    public static IReadOnlyDictionary<string,string> IndonesianResources => ResourcesFor("id-ID");
    public static IReadOnlyDictionary<string,string> KoreanResources => ResourcesFor("ko-KR");
    public static IEnumerable<string> BuiltInTexts(string source)
    {
        foreach (var language in BuiltInLanguages)
            yield return Render(source, new HashSet<string>(StringComparer.Ordinal), 0, language.Code);
    }

    // Redaction markers must remain invalid credentials after changing languages.
    public static bool MatchesLabel(string key, string value) =>
        BuiltInPacks.Values.Any(pack => pack.TryGetValue(key, out var label) && label == value) ||
        Overrides.Values.Any(pack => pack.TryGetValue(key, out var label) && label.Trim() == value);

    public sealed record UiLanguage(string Code,string Name)
    {
        // The manifest retains endonyms for third-party packs. A menu entry
        // is a label in the current UI language, independent of the target OS.
        public string MenuLabel()
        {
            string key = "language.menu." + Code;
            return Catalog.ContainsKey(key) ? Get(key) : Name;
        }
    }
    public static IReadOnlyList<UiLanguage> Languages {get;private set;} = RegisteredLanguages;
    public static bool IsSupported(string? code) => Languages.Any(l=>l.Code==code);
    // File names are case insensitive on Windows. Also exclude DOS device
    // names and control characters that can hide part of a translated label.
    private static bool UnsafeText(string text) => text.Any(ch =>
        ch is '\u061C' or '\u200E' or '\u200F' or >= '\u202A' and <= '\u202E' or >= '\u2066' and <= '\u2069'
        or '\uFFFE' or '\uFFFF' || (char.IsControl(ch) && ch is not ('\r' or '\n' or '\t')));
    private static bool ValidLanguage(UiLanguage item) =>
        !string.IsNullOrEmpty(item.Code) && item.Code.Length <= 64 &&
        Regex.IsMatch(item.Code, @"\A[a-z]{2,3}(?:-[A-Za-z0-9]{2,8})*\z", RegexOptions.CultureInvariant) &&
        item.Code is not ("con" or "aux" or "nul" or "prn") &&
        !RegisteredLanguages.Any(lang => lang.Code != item.Code && string.Equals(lang.Code,item.Code,StringComparison.OrdinalIgnoreCase)) &&
        !string.IsNullOrWhiteSpace(item.Name) && item.Name.Length <= 80 &&
        !UnsafeText(item.Name) && !item.Name.Any(char.IsControl);

    public static bool LoadLanguageManifest(string path,out string? error){
        error=null;
        try{
            var items=ReadExternalJson<UiLanguage[]>(path,65536,"Language manifest is too large.")??throw new ArgumentException("Invalid language manifest.");
            if(items.Any(i=>i is null)||items.Length>64||items.Select(i=>i.Code).Distinct(StringComparer.OrdinalIgnoreCase).Count()!=items.Length||!items.Any(i=>i.Code=="zh-CN")||!items.Any(i=>i.Code=="en-US"))throw new ArgumentException("Required or duplicate language codes.");
            foreach(var item in items){if(!ValidLanguage(item))throw new ArgumentException("Invalid language identity.");_ = CultureInfo.GetCultureInfo(item.Code);}
            // An older external manifest can still register its custom packs.
            var codes = items.Select(item => item.Code).ToHashSet(StringComparer.Ordinal);
            Languages = Array.AsReadOnly(items.Concat(RegisteredLanguages.Where(item => !codes.Contains(item.Code))).ToArray());
            return true;
        }catch(Exception ex)when(ex is IOException or UnauthorizedAccessException or ArgumentException or JsonException or NotSupportedException){error=ex.Message;return false;}
    }
    private static T? ReadExternalJson<T>(string path, int maxBytes, string sizeError)
    {
        using var input = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
        long length = input.Length;
        if (length > maxBytes) throw new ArgumentException(sizeError);
        var bytes = new byte[(int)length];
        input.ReadExactly(bytes);
        if (input.ReadByte() != -1) throw new IOException("Language file changed while it was being read.");

        // Honor previously supported BOMs without switching to a permissive decoder.
        var content = bytes.AsSpan();
        foreach (var encoding in ExternalBomEncodings)
            if (content.StartsWith(encoding.Preamble))
                return JsonSerializer.Deserialize<T>(encoding.GetString(content[encoding.Preamble.Length..]), ExternalJson);
        return JsonSerializer.Deserialize<T>(ExternalUtf8.GetString(content), ExternalJson);
    }
    private static T Read<T>(string name)
    {
        using var stream = typeof(UiText).Assembly.GetManifestResourceStream("UnattendLocal.Localization." + name + ".json") ?? throw new InvalidOperationException("Missing localization resource: " + name);
        return JsonSerializer.Deserialize<T>(stream, Json) ?? throw new InvalidOperationException("Invalid localization resource: " + name);
    }
    private static string Normalize(string text) => string.Concat(text.Where(c => !char.IsWhiteSpace(c)));
    public static string Source(string key) => Catalog.TryGetValue(key, out var value) ? value.Source : throw new ArgumentException("Unknown localization key: " + key);
    public static bool IsKnownSource(string source) => SourceKeys.ContainsKey(source) || Authored.ContainsKey(source) || Projections.ContainsKey(source);

    // Runtime diagnostics can include English prose, paths or input values.
    // Keep application messages and use typed, localized summaries for other errors.
    public static string DescribeError(Exception error)
    {
        if (IsKnownSource(error.Message)) return error.Message;
        return error switch
        {
            System.Xml.XmlException xml when xml.LineNumber > 0 && xml.LinePosition > 0 =>
                Format("diagnostic.xml.position", Arg(xml.LineNumber), Arg(xml.LinePosition)),
            System.Xml.XmlException => Source("diagnostic.xml.syntax"),
            System.Xml.Schema.XmlSchemaException => Source("diagnostic.xml.schema"),
            JsonException json when json.LineNumber is long line && json.BytePositionInLine is long position =>
                Format("diagnostic.json.position", Arg(line + 1), Arg(position + 1)),
            JsonException => Source("diagnostic.json.syntax"),
            OverflowException or ArgumentOutOfRangeException => Source("diagnostic.numberOutOfRange"),
            FileNotFoundException or DirectoryNotFoundException => Source("diagnostic.file.missing"),
            PathTooLongException => Source("diagnostic.file.pathTooLong"),
            UnauthorizedAccessException or System.Security.SecurityException => Source("diagnostic.file.access"),
            IOException => Source("diagnostic.file.io"),
            FormatException or ArgumentException => Source("diagnostic.invalidInput"),
            _ => Source("diagnostic.unexpected")
        };
    }

    public static string Get(string key) => GetFor(Language,key);
    private static string GetFor(string code,string key, bool paragraphs = true)
    {
        if(Catalog.TryGetValue(key,out var entry)&&entry.Opaque)return entry.Source;
        if (Overrides.TryGetValue(code, out var pack) && pack.TryGetValue(key, out var text)) return paragraphs ? DisplayParagraphs(text,code) : text;
        // Partial contributor packs fall through to English before the canonical source.
        string value = BuiltInPacks.TryGetValue(code, out var packForCode) && packForCode.TryGetValue(key, out var translated)
            ? translated : English.GetValueOrDefault(key, Chinese.GetValueOrDefault(key, Source(key)));
        return paragraphs ? DisplayParagraphs(value,code) : value;
    }
    private static string DisplayParagraphs(string text, string code)
    {
        // Only authored prose opts into Chinese paragraph indentation. Labels,
        // summaries, opaque examples and raw format arguments keep their layout.
        bool indent = (code is "zh-CN" or "zh-Hant") && text.StartsWith("　　", StringComparison.Ordinal);
        string display = SplitParagraphs(indent ? text[2..] : text, code);
        return indent ? string.Join("\n", display.Split('\n').Select(line =>
            string.IsNullOrWhiteSpace(line) ? line : "　　" + line.TrimStart('　'))) : display;
    }
    private static string SplitParagraphs(string text, string code)
    {
        if (text.Contains('\n')) return text;
        if (code == "ko-KR" && text.Length > 120) return Regex.Replace(text, @"(?<=[.!?]) +(?=[가-힣A-Z])", "\n\n");
        if (code is not ("zh-CN" or "zh-Hant" or "ja-JP")) return text.Length > 200 ? Regex.Replace(text, @"(?<=[.!?]) +(?=[A-Z])", "\n\n") : text;
        if (text.Length < 110) return text;
        var result = new StringBuilder(text.Length + 32);
        var closing = new Stack<char>();
        foreach (char value in text)
        {
            char end = value switch { '（' => '）', '(' => ')', '【' => '】', '[' => ']', '“' => '”', '「' => '」', _ => '\0' };
            if (end != '\0') closing.Push(end);
            else if (closing.TryPeek(out char expected) && value == expected) closing.Pop();
            result.Append(value);
            if (closing.Count == 0 && value is '。' or '；') result.Append("\n\n");
        }
        return result.ToString().TrimEnd('\n');
    }
    public static string EnglishText(string source) => Render(source,new HashSet<string>(StringComparer.Ordinal),0,"en-US");
    public static string TraditionalChineseText(string source) => Render(source, new HashSet<string>(StringComparer.Ordinal), 0, "zh-Hant");
    public static string LanguagePreference { get; private set; } = "zh-CN";
    public static void SetLanguage(string code)
    {
        if (!IsSupported(code)) throw new ArgumentOutOfRangeException(nameof(code));
        SetLanguagePreference(code, null);
    }

    public static void SetLanguagePreference(string preference, string? windowsLanguage)
    {
        string code = DisplayLanguage.Resolve(preference, windowsLanguage);
        var culture = CultureInfo.GetCultureInfo(code);
        LanguagePreference = preference;
        CultureInfo.CurrentUICulture = CultureInfo.DefaultThreadCurrentUICulture = culture;
        if (Language == code) return;
        Language = code;
        // Numeric parsing/formatting and installation language are deliberately independent.
        State.Changed(); LanguageChanged?.Invoke(null, EventArgs.Empty);
    }
    public static bool LoadExternalPack(string code, string path, out string? error)
    {
        error = null;
        try
        {
            if (!IsSupported(code)) throw new ArgumentException("Unsupported language pack.");
            var pack = ReadExternalJson<Dictionary<string, string>>(path, 4 * 1024 * 1024, "Language pack is too large.")
                ?? throw new ArgumentException("Invalid language pack.");
            foreach (var item in pack)
                if (!IsValidEntry(item.Key, item.Value)) throw new ArgumentException("Invalid language entry: " + item.Key);
            Overrides[code] = pack;
            if (Language == code) { State.Changed(); LanguageChanged?.Invoke(null, EventArgs.Empty); }
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or JsonException or NotSupportedException)
        { error = ex.Message; return false; }
    }
    // Packs are data only. Never evaluate markup, commands or scripts from a pack.
    public static bool IsValidEntry(string key, string? value)
    {
        try { return ValidateEntry(key, value); }
        catch (RegexMatchTimeoutException) { return false; }
    }
    private static bool ValidateEntry(string key, string? value)
    {
        if (!Catalog.TryGetValue(key, out var entry) || string.IsNullOrWhiteSpace(value) || UnsafeText(value)) return false;
        if (Placeholders(Chinese[key]) != Placeholders(value)) return false;
        try { if (ArgumentCount(Chinese[key]) > 0) _ = string.Format(CultureInfo.InvariantCulture, value, Enumerable.Repeat<object>("test", ArgumentCount(Chinese[key])).ToArray()); }
        catch (FormatException) { return false; }
        if (entry.StructuredLines)
        {
            var originalLines = entry.Source.Split('\n'); var translatedLines = value.Split('\n');
            if (originalLines.Length != translatedLines.Length) return false;
            for (int i = 0; i < originalLines.Length; i++)
                if (Placeholders(originalLines[i]) != Placeholders(translatedLines[i]) || originalLines[i].Contains('：') && Colon(translatedLines[i]) < 0) return false;
        }
        if (entry.Opaque && value != entry.Source) return false;
        if (entry.ProtectedTokens?.Any(token => !value.Contains(token, StringComparison.Ordinal)) == true) return false;
        if (entry.FilterPatterns is { } patterns)
        {
            var parts = value.Split('|');
            if (parts.Length != patterns.Length * 2) return false;
            for (int i = 0; i < patterns.Length; i++)
                if (string.IsNullOrWhiteSpace(parts[2*i]) || parts[2*i+1] != patterns[i]) return false;
        }
        return true;
    }
    private static IEnumerable<Match> PlaceholderMatches(string text) => PlaceholderPattern.Matches(text).Cast<Match>()
        .Where(m => (m.Index == 0 || text[m.Index - 1] != '{') && (m.Index + m.Length == text.Length || text[m.Index + m.Length] != '}'));
    private static int ArgumentCount(string value) => PlaceholderMatches(value).Select(m => {
        int end = 1; while (end < m.Value.Length && char.IsDigit(m.Value[end])) end++;
        return checked(int.Parse(m.Value.AsSpan(1, end - 1), CultureInfo.InvariantCulture) + 1);
    }).DefaultIfEmpty(0).Max();
    public static string Placeholders(string text) => string.Join("|", PlaceholderMatches(text).Select(m => m.Value).Order(StringComparer.Ordinal));
    private static void Remember(string source, Projection projection)
    {
        if (source.Length > 16384) return;
        if (Projections.Count > 12000) Projections.Clear();
        Projections[source] = projection;
    }
    public static void PinAuthoredText(string text)
    {
        var visited = new HashSet<string>(StringComparer.Ordinal);
        void Pin(string value, int depth)
        {
            if (depth > 16 || !visited.Add(value) || !Projections.TryGetValue(value, out var projection)) return;
            if (Authored.Count >= 4096 && !Authored.ContainsKey(value)) throw new InvalidOperationException("Authored text graph exceeds its limit.");
            Authored[value] = projection;
            for (int i = 0; i < projection.Parts.Length; i++)
                if (!(i < projection.Raw.Length && projection.Raw[i])) Pin(projection.Parts[i], depth + 1);
        }
        Pin(text, 0);
    }
    public static string Arg<T>(T value, int alignment = 0, string? format = null) =>
        string.Format(CultureInfo.CurrentCulture, "{0" + (alignment == 0 ? "" : "," + alignment.ToString(CultureInfo.InvariantCulture)) + (format == null ? "" : ":" + format) + "}", value);
    public static string Format(string key, params string[] arguments)
    {
        var source = string.Format(CultureInfo.CurrentCulture, Source(key), arguments.Cast<object?>().ToArray());
        RememberFragments(key, arguments);
        Remember(source, new(key, arguments, Catalog[key].RawArgs));
        return source;
    }
    public static string Alias(string canonical, string shaped)
    {
        if (canonical != shaped) {
            Remember(shaped, new(null, [canonical], [false]));
            if (SourceKeys.ContainsKey(canonical)) PinAuthoredText(shaped);
        }
        return shaped;
    }
    // Summaries are grouped using invariant labels. Keep the relationship to the
    // complete resource when the presentation layer separates label and value.
    public static void RememberSummaryParts(string line)
    {
        int colon = line.IndexOf('：');
        if (colon < 0) return;
        string label = line[..colon], value = line[(colon + 1)..].Trim();
        if (SourceKeys.TryGetValue(line, out var key))
        {
            if (!SourceKeys.ContainsKey(label)) Remember(label, new(key, [], [], Line: 0, Part: 0));
            if (!SourceKeys.ContainsKey(value) && !Projections.ContainsKey(value)) Remember(value, new(key, [], [], Line: 0, Part: 1));
        }
        else if (Projections.TryGetValue(line, out var parent))
        {
            if (parent.Key != null)
            {
                if (!SourceKeys.ContainsKey(label)) Remember(label, parent with { Line = Math.Max(0, parent.Line), Part = 0 });
                if (!SourceKeys.ContainsKey(value) && !Projections.ContainsKey(value)) Remember(value, parent with { Line = Math.Max(0, parent.Line), Part = 1 });
            }
            else if (parent.Separator == null && !SourceKeys.ContainsKey(value) && !Projections.ContainsKey(value))
            {
                int skip = colon + 1;
                var parts = new List<string>(); var raw = new List<bool>();
                for (int i = 0; i < parent.Parts.Length; i++)
                {
                    string part = parent.Parts[i];
                    if (skip >= part.Length) { skip -= part.Length; continue; }
                    string remainder = part[skip..];
                    if (skip > 0 && !(i < parent.Raw.Length && parent.Raw[i])) { RememberSummaryParts(part); Alias(remainder.Trim(), remainder); }
                    parts.Add(remainder); raw.Add(i < parent.Raw.Length && parent.Raw[i]); skip = 0;
                }
                Remember(value, new(null, parts.ToArray(), raw.ToArray()));
            }
        }
    }
    private static int Colon(string text) { int full = text.IndexOf('：'), ascii = text.IndexOf(':'); return full < 0 ? ascii : ascii < 0 ? full : Math.Min(full, ascii); }
    private static void RememberFragments(string key, string[] arguments)
    {
        var entry = Catalog[key];
        var lines = entry.Source.Split('\n');
        for (int index = 0; index < lines.Length; index++)
        {
            string template = lines[index];
            void Add(string part, int section)
            {
                if (string.IsNullOrWhiteSpace(part) || Regex.IsMatch(part, @"^\s*\{\d+\}\s*$")) return;
                string value = string.Format(CultureInfo.CurrentCulture, part, arguments.Cast<object?>().ToArray());
                Remember(value.Trim(), new(key, arguments, entry.RawArgs, Line: index, Part: section));
            }
            if (lines.Length > 1) Add(template, -1);
            int colon = template.IndexOf('：');
            if (colon >= 0) { Add(template[..colon], 0); Add(template[(colon + 1)..], 1); }
        }
    }
    public static string Concat(object?[] parts, bool[] raw)
    {
        var values = parts.Select(p => p?.ToString() ?? "").ToArray();
        var source = string.Concat(values); Remember(source, new(null, values, raw)); return source;
    }
    public static string Join<T>(string separator, IEnumerable<T> items, bool raw = false)
    {
        var values = items.Select(p => p?.ToString() ?? "").ToArray();
        // A single translated item already owns its projection.
        if (!raw && values.Length == 1) return values[0];
        var source = string.Join(separator, values);
        Remember(source, new(null, values, Enumerable.Repeat(raw, values.Length).ToArray(), separator)); return source;
    }
    public static string Join<T>(char separator, IEnumerable<T> items, bool raw = false) => Join(separator.ToString(), items, raw);
    public static string Join(string separator, string item, bool raw = false) => item;
    public static string Join(char separator, string item, bool raw = false) => item;
    private static readonly ConcurrentDictionary<string,string> PresentedSources = new(StringComparer.Ordinal);
    public static string Original(string? displayed) => displayed != null && PresentedSources.TryGetValue(displayed,out var source) ? source : displayed ?? "";
    public static string Translate(string? source)
    {
        source??="";
        string value=Render(source,new HashSet<string>(StringComparer.Ordinal),0,Language);
        if(value!=source && source.Length<16384){if(PresentedSources.Count>12000)PresentedSources.Clear();PresentedSources[value]=source;}
        return value;
    }
    private static string Render(string source, HashSet<string> stack, int depth,string code)
    {
        if (source.Length == 0 || depth > 16) return source;
        if (SourceKeys.TryGetValue(source, out var key) && !key.StartsWith("message.", StringComparison.Ordinal)) return GetFor(code,key);
        if (!stack.Add(source)) return source;
        try
        {
            if (Authored.TryGetValue(source, out var p) || Projections.TryGetValue(source, out p))
            {
                var parts = p.Parts.Select((v, i) => i < p.Raw.Length && p.Raw[i] ? v : Render(v, stack, depth + 1,code)).ToArray();
                if (p.Key != null)
                {
                    try {
                        string template = GetFor(code,p.Key, false);
                        if (p.Line >= 0) {
                            var lines = template.Split('\n');
                            if (p.Line >= lines.Length) return source;
                            template = lines[p.Line];
                            if (p.Part >= 0) { int colon = Colon(template); if (colon < 0) return source; template = p.Part == 0 ? template[..colon] : template[(colon + 1)..].TrimStart(); }
                        }
                        return string.Format(CultureInfo.CurrentCulture, DisplayParagraphs(template,code), parts.Cast<object?>().ToArray());
                    }
                    catch (FormatException) { return source; }
                }
                if (p.Separator == null) return string.Concat(parts);
                var separator = p.Separator == "、" && code is not ("zh-CN" or "zh-Hant" or "ja-JP")
                    ? ", " : Render(p.Separator, stack, depth + 1,code);
                return string.Join(separator, parts);
            }
            if (NormalizedKeys.TryGetValue(Normalize(source), out key)) return GetFor(code,key);
            if (source.Contains('\n')) return string.Join('\n', source.Split('\n').Select(line => Render(line, stack, depth + 1,code)));
            return source;
        }
        finally { stack.Remove(source); }
    }
}
