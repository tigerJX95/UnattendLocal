using System.Globalization;
using System.Runtime.InteropServices;
using System.Security;
using Microsoft.Win32;

namespace UnattendLocal.Desktop;

internal static class WindowsDisplay
{
    // Capture this before UiText changes the thread UI culture. Regional format, keyboard
    // and the Windows installation language can all differ from the user's UI language.
    private static readonly string InitialLanguage = CultureInfo.CurrentUICulture.Name;

    public static string Language
    {
        get
        {
            ushort id = GetUserDefaultUILanguage();
            if (id is 0 or 0x1000) return InitialLanguage;
            try { return CultureInfo.GetCultureInfo(id).Name; }
            catch (CultureNotFoundException) { return InitialLanguage; }
        }
    }

    public static bool AppsUseLightTheme
    {
        get
        {
            try
            {
                using var key = Registry.CurrentUser.OpenSubKey(
                    @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", writable: false);
                return key?.GetValue("AppsUseLightTheme") is not 0;
            }
            catch (Exception e) when (e is System.IO.IOException or UnauthorizedAccessException or SecurityException)
            {
                return true;
            }
        }
    }

    [DllImport("kernel32.dll")]
    private static extern ushort GetUserDefaultUILanguage();
}
