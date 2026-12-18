using UnattendLocal.Localization;

namespace UnattendLocal.Core;

public partial class InstallPlan
{
    private string shortDateFormat = RegionalFormats.Default, clockFormat = RegionalFormats.Default;
    public string ShortDateFormat { get => shortDateFormat; set => Set(ref shortDateFormat,value); }
    public string ClockFormat { get => clockFormat; set => Set(ref clockFormat,value); }
}

// Only modify the user overrides of the first account to log on. Do not replace its
// culture, account language, calendar, time zone or system-wide defaults.
public static class RegionalFormats
{
    public const string Default = "Default";
    public sealed record Format(string Id, string Label, string Pattern, string LongPattern = "");
    public static IReadOnlyList<Format> Dates { get; } = Array.AsReadOnly<Format>(
        [new(Default,"regional.keep",""), new("ISO","regional.iso","yyyy-MM-dd"),
         new("YMD","regional.ymd","yyyy/MM/dd"), new("DMY","regional.dmy","dd/MM/yyyy"),
         new("MDY","regional.mdy","MM/dd/yyyy")]);
    public static IReadOnlyList<Format> Clocks { get; } = Array.AsReadOnly<Format>(
        [new(Default,"regional.keep",""),new("Hour24","regional.h24","HH:mm","HH:mm:ss"),
         new("Hour12","regional.h12","h:mm tt","h:mm:ss tt")]);

    private const string Header = """
        $ErrorActionPreference = 'Stop';
        if (-not ('UnattendLocal.UserFormats' -as [type])) {
            Add-Type -TypeDefinition @'
        using System;
        using System.Runtime.InteropServices;
        namespace UnattendLocal {
            public static class UserFormats {
                [DllImport("kernel32.dll", CharSet=CharSet.Unicode, ExactSpelling=true, SetLastError=true)]
                private static extern bool SetLocaleInfoW(uint locale, uint field, string value);
                [DllImport("user32.dll", CharSet=CharSet.Unicode, ExactSpelling=true)]
                private static extern IntPtr SendMessageTimeoutW(IntPtr hwnd, uint msg, UIntPtr w, string area, uint flags, uint timeout, out UIntPtr result);
                public static void Set(uint field, string value) {
                    if (!SetLocaleInfoW(0x0400, field, value))
                        throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());
                }
                public static void Notify() {
                    UIntPtr result;
                    SendMessageTimeoutW(new IntPtr(0xffff), 0x001a, UIntPtr.Zero, "intl", 2, 1000, out result);
                }
            }
        }
        '@
        }
        try {
        """;
    private const string Footer = """
        } finally {
            [UnattendLocal.UserFormats]::Notify();
        }
        """;

    public static string? BuildScript(InstallPlan plan)
    {
        Format Get(IReadOnlyList<Format> options, string id, string field) =>
            options.SingleOrDefault(f => f.Id == id) ?? throw new ConfigurationValidationException(field, UiText.Source("regional.invalid"));
        return Render(Get(Dates,plan.ShortDateFormat,nameof(plan.ShortDateFormat)),Get(Clocks,plan.ClockFormat,nameof(plan.ClockFormat)));
    }

    private static string? Render(Format date, Format clock)
    {
        if (date.Id == Default && clock.Id == Default) return null;
        var lines = new List<string> { Header };
        // LOCALE_SSHORTDATE, LOCALE_STIMEFORMAT, LOCALE_SSHORTTIME. Fixed patterns only.
        if (date.Id != Default) lines.Add($"    [UnattendLocal.UserFormats]::Set(0x001F, '{date.Pattern}');");
        if (clock.Id != Default)
        {
            lines.Add($"    [UnattendLocal.UserFormats]::Set(0x1003, '{clock.LongPattern}');");
            lines.Add($"    [UnattendLocal.UserFormats]::Set(0x0079, '{clock.Pattern}');");
        }
        lines.Add(Footer);
        return string.Join('\n', lines).Replace("\r\n","\n");
    }

    public static bool TryImport(InstallPlan plan, string script)
    {
        string body = script.Replace("\r\n","\n");
        foreach (var date in Dates)
        foreach (var clock in Clocks)
        {
            if (Render(date,clock) != body) continue;
            plan.ShortDateFormat = date.Id;
            plan.ClockFormat = clock.Id;
            return true;
        }
        return false;
    }

    internal static IEnumerable<string> Describe(InstallPlan plan)
    {
        string Line(string title, IReadOnlyList<Format> options, string id) =>
            UiText.Format("v163.clipboard.summary",UiText.Source(title),
                UiText.Source(options.FirstOrDefault(f => f.Id == id)?.Label ?? "v163.search.unrecognized"));
        if (plan.ShortDateFormat != Default) yield return Line("regional.date",Dates,plan.ShortDateFormat);
        if (plan.ClockFormat != Default) yield return Line("regional.time",Clocks,plan.ClockFormat);
    }
}
