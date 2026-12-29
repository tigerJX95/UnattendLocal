using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Microsoft.Win32;
using UnattendLocal.Core;
using UnattendLocal.Localization;

namespace UnattendLocal.Desktop;

public partial class SetupLogWindow : Window
{
    private SetupLogPreview? preview;
    private string? logPath;

    public SetupLogWindow()
    {
        InitializeComponent();
        SourceInitialized += (_, _) => UiTheme.UpdateTitleBar(this);
        Loaded += (_, _) => OpenButton.Focus();
    }

    private void CloseExecuted(object sender, ExecutedRoutedEventArgs e) => Close();

    private void CopyLogsPathChanged(object sender, TextChangedEventArgs e)
    {
        if (SetupLogCommand is null || SetupLogCommandStatus is null) return;
        SetupLogCommandStatus.Text = "";
        SetupLogCommand.Clear();
        SetupLogCommand.Visibility = Visibility.Collapsed;
        if (SetupAnswerPath.Text.Length == 0 || SetupLogDestination.Text.Length == 0) return;

        try
        {
            SetupLogCommand.Text = SetupFailureLogs.BuildCommand(SetupAnswerPath.Text, SetupLogDestination.Text);
            SetupLogCommand.Visibility = Visibility.Visible;
        }
        catch (ArgumentException error)
        {
            SetupLogCommandStatus.Text = UiText.Translate(error.Message);
        }
    }

    private void CopySetupLogsCommandClick(object sender, RoutedEventArgs e)
    {
        if (SetupLogCommand.Text.Length == 0) return;
        try
        {
            Clipboard.SetText(SetupLogCommand.Text);
            SetupLogCommandStatus.Text = UiText.Get("setupCopyLogs.copied");
        }
        catch (ExternalException error)
        {
            SetupLogCommandStatus.Text = "";
            ErrorDialog.Show(this, error, UiText.Source("setupCopyLogs.title"));
        }
    }

    private async void OpenClick(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog
        {
            Title = UiText.Get("setupLogs.choose"),
            Filter = SetupLogPreview.DialogFilter,
            CheckFileExists = true
        };
        if (dialog.ShowLocalized(this) == true)
            await ReadLogAsync(dialog.FileName, clearFilter: true);
    }

    private async void ReloadClick(object sender, RoutedEventArgs e)
    {
        if (logPath is { } path)
            await ReadLogAsync(path, clearFilter: false);
    }

    private async Task ReadLogAsync(string path, bool clearFilter)
    {
        OpenButton.IsEnabled = ReloadButton.IsEnabled = false;
        try
        {
            var loaded = await Task.Run(() => SetupLogPreview.Read(path));
            if (!IsVisible) return;

            if (clearFilter) { LogFilter.Clear(); ErrorsOnly.IsChecked = false; }
            preview = loaded;
            logPath = path;
            string stage = SetupLogPreview.Stage(path);
            LogName.Text = DateTime.Now.ToString("G") + " · " + Path.GetFileName(path) + (stage.Length == 0 ? "" : " · " + stage);
            LogName.ToolTip = path;
            StaleNotice.Visibility = Visibility.Collapsed;
            LogName.Visibility = Visibility.Visible;
            ErrorsOnly.IsEnabled = LogFilter.IsEnabled = true;
            TruncatedNotice.Visibility = loaded.Truncated ? Visibility.Visible : Visibility.Collapsed;
            RefreshPreview();
        }
        catch (Exception error) when (error is ArgumentException or IOException or UnauthorizedAccessException)
        {
            if (preview != null) StaleNotice.Visibility = Visibility.Visible;
            if (IsVisible)
                ErrorDialog.Show(this, error, UiText.Source("setupLogs.failed"));
        }
        finally
        {
            OpenButton.IsEnabled = true;
            ReloadButton.IsEnabled = logPath != null;
        }
    }

    private void ErrorsOnlyClick(object sender, RoutedEventArgs e) => RefreshPreview();

    private void FilterChanged(object sender, TextChangedEventArgs e) => RefreshPreview();

    private void RefreshPreview()
    {
        if (preview is null) return;
        LogText.Text = preview.Filter(LogFilter.Text, ErrorsOnly.IsChecked == true, out int? matchingLines);
        LogStatus.Text = matchingLines switch
        {
            0 => UiText.Get("setupLogs.noMatches"),
            int count => UiText.Translate(UiText.Format("setupLogs.matches", UiText.Arg(count))),
            _ => LogText.Text.Length == 0 ? UiText.Get("setupLogs.empty") : ""
        };
        LogText.ScrollToHome();
    }
}
