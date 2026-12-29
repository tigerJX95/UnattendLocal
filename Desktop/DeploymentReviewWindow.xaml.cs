using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;
using System.Xml;
using Microsoft.Win32;
using UnattendLocal.Core;
using UnattendLocal.Localization;

namespace UnattendLocal.Desktop;

public enum DeploymentReviewKind { ConfigurationSet, AppLockerEvents, OfflinePackages }

public partial class DeploymentReviewWindow : Window
{
    private readonly DeploymentReviewKind kind;
    private readonly string prefix;
    private readonly string packageList;
    private CancellationTokenSource? pending;
    private bool closed;
    private readonly bool? configurationSetTarget;
    public bool? RequestedConfigurationSet { get; private set; }

    public DeploymentReviewWindow(DeploymentReviewKind kind, InstallPlan? plan = null)
    {
        this.kind = kind;
        InitializeComponent();
        prefix = kind switch
        {
            DeploymentReviewKind.ConfigurationSet => "oemReview",
            DeploymentReviewKind.OfflinePackages => "v158.packageReview",
            _ => "eventReview"
        };
        packageList = plan?.PeOfflinePackageNames ?? "";
        Title = UiText.Get(prefix + ".title");
        OpenButton.Content = UiText.Get(prefix + ".choose");
        ScopeText.Text = UiText.Get(prefix + ".hint");
        if (kind == DeploymentReviewKind.ConfigurationSet && plan is not null)
        {
            ScopeText.Text += "\n" + UiText.Translate(ConfigurationSetReview.PlanScope(plan));
            configurationSetTarget = !plan.UseConfigurationSet;
            OemActions.Visibility = Visibility.Visible;
            ChangeConfigurationSet.Content = UiText.Get(plan.UseConfigurationSet ? "oemReview.disable" : "oemReview.enable");
            OemEffect.Text = UiText.Get(plan.UseConfigurationSet ? "oemReview.whenDisabled" :
                plan.UseGeneratedPe ? "oemReview.whenEnabledPe" : "oemReview.whenEnabledSetup");
        }
        SourceInitialized += (_, _) => UiTheme.UpdateTitleBar(this);
        Loaded += (_, _) => OpenButton.Focus();
        Closed += (_, _) => { closed = true; pending?.Cancel(); };
    }

    // Choosing a local folder is read-only. Only an explicit action can change the plan.
    private void ChangeConfigurationSetClick(object sender, RoutedEventArgs e)
    {
        if (closed || pending is not null || configurationSetTarget is null) return;
        RequestedConfigurationSet = configurationSetTarget;
        DialogResult = true;
    }

    private void CloseExecuted(object sender, ExecutedRoutedEventArgs e) => Close();

    private async void OpenClick(object sender, RoutedEventArgs e)
    {
        string path;
        if (kind is DeploymentReviewKind.ConfigurationSet or DeploymentReviewKind.OfflinePackages)
        {
            var dialog = new OpenFolderDialog { Title = UiText.Get(prefix + ".choose"), Multiselect = false };
            if (dialog.ShowDialog(this) != true) return;
            path = dialog.FolderName;
        }
        else
        {
            var dialog = new OpenFileDialog
            {
                Title = UiText.Get("eventReview.choose"), Filter = UiText.Get("eventReview.fileFilter"), CheckFileExists = true
            };
            if (dialog.ShowLocalized(this) != true) return;
            path = dialog.FileName;
        }

        using var cancellation = new CancellationTokenSource();
        pending = cancellation;
        OpenButton.IsEnabled = false;
        ChangeConfigurationSet.IsEnabled = false;
        StatusText.Text = UiText.Get("deploymentReview.loading");
        ReportText.Clear();
        SourceName.Text = "";
        SourceName.ToolTip = null;
        try
        {
            // Only filesystem/XML analysis runs in the worker; translate on the UI thread.
            object report = await Task.Run<object>(() => kind switch
            {
                DeploymentReviewKind.ConfigurationSet => ConfigurationSetReview.Read(path, cancellation.Token),
                DeploymentReviewKind.OfflinePackages => OfflinePackageDirectoryReview.Read(path, packageList, cancellation.Token),
                _ => AppLockerEventReview.Read(path, cancellation.Token)
            }, cancellation.Token);
            if (closed) return;
            string text = report switch
            {
                ConfigurationSetReview configuration => configuration.Describe(),
                OfflinePackageDirectoryReview packages => packages.Describe(),
                _ => ((AppLockerEventReview)report).Describe()
            };
            ReportText.Text = UiText.Translate(text);
            bool folder = kind is DeploymentReviewKind.ConfigurationSet or DeploymentReviewKind.OfflinePackages;
            SourceName.Text = folder ? path : Path.GetFileName(Path.TrimEndingDirectorySeparator(path));
            if (folder) SourceName.ToolTip = path;
            StatusText.Text = UiText.Get("deploymentReview.complete");
            ReportText.ScrollToHome();
        }
        catch (OperationCanceledException) when (cancellation.IsCancellationRequested) { }
        catch (Exception error) when (error is ArgumentException or IOException or UnauthorizedAccessException or XmlException or NotSupportedException)
        {
            if (!closed)
            {
                StatusText.Text = UiText.Get("deploymentReview.failed");
                ErrorDialog.Show(this, error, UiText.Source("deploymentReview.failed"));
            }
        }
        finally
        {
            pending = null;
            if (!closed) OpenButton.IsEnabled = ChangeConfigurationSet.IsEnabled = true;
        }
    }
}
