using System.ComponentModel;
using System.Diagnostics;
using System.Security;
using System.Windows;
using UnattendLocal.Localization;

namespace UnattendLocal.Desktop;

internal static class BrowserLink
{
    internal static void Open(Window owner, Uri address, string title)
    {
        try
        {
            Process.Start(new ProcessStartInfo(address.AbsoluteUri) { UseShellExecute = true });
        }
        catch (Exception ex) when (ex is Win32Exception or InvalidOperationException or SecurityException)
        {
            LocalizedMessageBox.Show(owner, UiText.Source("about.linkOpenError"), title, image: MessageBoxImage.Information);
        }
    }
}
