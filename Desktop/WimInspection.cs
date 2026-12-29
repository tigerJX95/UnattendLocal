using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Xml;
using Microsoft.Win32;
using UnattendLocal.Core;
using UnattendLocal.Localization;

namespace UnattendLocal.Desktop;

internal static class WimInspection
{
    [DllImport("wimgapi.dll", ExactSpelling = true, CharSet = CharSet.Unicode, SetLastError = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static extern IntPtr WIMCreateFile(string path, uint access, uint disposition, uint flags, uint compression, out uint creation);
    [DllImport("wimgapi.dll", ExactSpelling = true, SetLastError = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static extern bool WIMGetImageInformation(IntPtr handle, out IntPtr xml, out uint bytes);
    [DllImport("wimgapi.dll", ExactSpelling = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static extern bool WIMCloseHandle(IntPtr handle);
    [DllImport("kernel32.dll", ExactSpelling = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static extern IntPtr LocalFree(IntPtr buffer);

    internal static IReadOnlyList<WimEntry> Read(string path)
    {
        if (!Path.IsPathFullyQualified(path) || path.StartsWith('\\') || path.StartsWith('/')
            || !Path.GetExtension(path).Equals(".wim", StringComparison.OrdinalIgnoreCase)
            || new DriveInfo(Path.GetPathRoot(path)!).DriveType is not (DriveType.Fixed or DriveType.Removable or DriveType.CDRom))
            throw new InvalidDataException();
        for (FileSystemInfo? file = new FileInfo(path); file != null;
             file = file is FileInfo f ? f.Directory : ((DirectoryInfo)file).Parent)
            if ((file.Attributes & FileAttributes.ReparsePoint) != 0) throw new InvalidDataException();

        const uint readOnly = 0x80000000, openExisting = 3;
        var handle = WIMCreateFile(path, readOnly, openExisting, 0, 0, out _);
        if (handle == IntPtr.Zero || handle == new IntPtr(-1)) throw new IOException();
        try
        {
            if (!WIMGetImageInformation(handle, out var data, out uint bytes) || data == IntPtr.Zero)
                throw new IOException();
            try
            {
                if (bytes == 0 || bytes % 2 != 0 || bytes > WimCatalog.MaxMetadataBytes) throw new InvalidDataException();
                var xml = Marshal.PtrToStringUni(data, (int)bytes / 2)!.TrimStart('\uFEFF').TrimEnd('\0');
                return WimCatalog.Parse(xml);
            }
            finally { _ = LocalFree(data); }
        }
        finally { _ = WIMCloseHandle(handle); }
    }
    internal static string? Choose(Window owner)
    {
        var picker = new OpenFileDialog {
            Title = UiText.Get("v167.wim"), Filter = UiText.Get("v167.wimFilter"),
            CheckFileExists = true, Multiselect = false
        };
        return picker.ShowLocalized(owner) == true ? picker.FileName : null;
    }

    internal static async Task<IReadOnlyList<WimEntry>?> ReadAsync(Window owner, string path)
    {
        try { return await Task.Run(() => Read(path)); }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or InvalidDataException or
            XmlException or ArgumentException or DllNotFoundException or EntryPointNotFoundException or BadImageFormatException or NotSupportedException)
        {
            if (owner.IsVisible) LocalizedMessageBox.Show(owner, UiText.Source("v167.wimFailed"), UiText.Source("v167.wim"),
                MessageBoxButton.OK, MessageBoxImage.Warning);
            return null;
        }
    }
}

public partial class MainWindow
{
    private async void InspectWimClick(object sender, RoutedEventArgs e)
    {
        if (WimInspection.Choose(this) is not string path) return;
        InspectWimButton.IsEnabled = false;
        WimBusy.Visibility = Visibility.Visible;
        try
        {
            var entries = await WimInspection.ReadAsync(this, path);
            if (entries == null || !IsVisible) return;
            WimBusy.Visibility = Visibility.Collapsed;
            if (new WimInfoWindow(vm.Plan, path, entries) { Owner = this }.ShowDialog() == true)
                NavigateToSetting(SettingsSearchCatalog.All.Single(item => item.Target == "SettingAnchor043"), SettingNavigationMode.Edit);
        }
        finally
        {
            WimBusy.Visibility = Visibility.Collapsed;
            InspectWimButton.IsEnabled = true;
        }
    }
}
