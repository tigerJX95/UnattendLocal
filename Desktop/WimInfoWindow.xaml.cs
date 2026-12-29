using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using UnattendLocal.Core;
using UnattendLocal.Localization;

namespace UnattendLocal.Desktop;

public partial class WimInfoWindow : Window
{
    private readonly InstallPlan plan;
    private IReadOnlyList<WimEntry> images;
    private readonly DispatcherTimer feedbackTimer = new() { Interval = TimeSpan.FromSeconds(2) };
    private WimPresentation? Current => Images.SelectedItem as WimPresentation;

    public WimInfoWindow(InstallPlan plan, string path, IReadOnlyList<WimEntry> images)
    {
        this.plan = plan;
        this.images = images;
        InitializeComponent();
        Rect workArea = SystemParameters.WorkArea;
        Width = Math.Clamp(workArea.Width - 32, MinWidth, Width);
        Height = Math.Clamp(workArea.Height - 32, MinHeight, Height);
        SourceInitialized += (_, _) => UiTheme.UpdateTitleBar(this);
        feedbackTimer.Tick += (_, _) => { feedbackTimer.Stop(); Feedback.Text = ""; };
        Loaded += (_, _) =>
        {
            UiText.LanguageChanged += RefreshLanguage;
            plan.PropertyChanged += PlanChanged;
            Images.Focus();
            if (Current != null) Images.ScrollIntoView(Current);
        };
        Closed += (_, _) =>
        {
            UiText.LanguageChanged -= RefreshLanguage;
            plan.PropertyChanged -= PlanChanged;
            feedbackTimer.Stop();
        };
        ShowImages(path, images);
    }

    private void PlanChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(InstallPlan.ImageIndex) or nameof(InstallPlan.ImageName) or nameof(InstallPlan.ImageSelection))
            ShowImages(FilePath.Text, images);
        else RefreshLanguage(this, EventArgs.Empty);
    }

    private void EditSkuClick(object sender, RoutedEventArgs e) => DialogResult = true;

    private void ShowImages(string path, IReadOnlyList<WimEntry> entries)
    {
        images = entries;
        var match = WimCatalog.Match(plan, entries);
        var rows = entries.OrderBy(item => item.Index)
            .Select(item => new WimPresentation(item, item.Index == match?.Index)).ToArray();
        Images.ItemsSource = rows;
        var selected = rows.FirstOrDefault(row => row.Matches) ?? rows[0];
        Images.SelectedItem = selected;
        Images.CurrentCell = new DataGridCellInfo(selected, Images.Columns[0]);
        Images.ScrollIntoView(selected, Images.Columns[0]);
        FilePath.Text = path;
        FilePath.CaretIndex = path.Length;
        FilePath.ScrollToEnd();
        ImageCount.Text = entries.Count.ToString();
        ReadStatus.Visibility = Visibility.Collapsed;
        RefreshLanguage(this, EventArgs.Empty);
    }

    private void RefreshLanguage(object? sender, EventArgs e)
    {
        string summary = WimCatalog.Review(plan, images);
        var match = WimCatalog.Match(plan, images);
        string edition = WimCatalog.EditionReview(plan, match);
        Review.Text = UiText.Translate(summary) + (edition.Length == 0 ? "" : "\n" + UiText.Translate(edition));
        bool conflict = WimCatalog.CompareEdition(plan, match) == WimCatalog.EditionResult.Conflict;
        EditSku.Visibility = conflict ? Visibility.Visible : Visibility.Collapsed;
        bool warning = conflict || summary == UiText.Source("v167.wimMissing") || summary.Contains('\n');
        Review.SetResourceReference(ForegroundProperty, warning ? "WarningBrush" : "AccentTextBrush");
        if (ReadStatus.Visibility == Visibility.Visible)
            ReadStatus.Text = UiText.Get(BrowseButton.IsEnabled ? "wimInfo.previous" : "v167.wimBusy");
        ShowDetails();
    }

    private void ImageSelectionChanged(object sender, SelectionChangedEventArgs e) => ShowDetails();

    private void ShowDetails()
    {
        Feedback.Text = "";
        SelectedTitle.Text = Current is { } row ? $"{row.Index} · {row.ImageName}" : "";
        Properties.ItemsSource = Current?.Details;
    }

    private async void BrowseClick(object sender, RoutedEventArgs e)
    {
        if (WimInspection.Choose(this) is not string path) return;
        BrowseButton.IsEnabled = false;
        ReadStatus.Text = UiText.Get("v167.wimBusy");
        ReadStatus.Visibility = Visibility.Visible;
        try
        {
            var loaded = await WimInspection.ReadAsync(this, path);
            if (!IsVisible) return;
            // Commit the new path, metadata, match and selection together, only after a successful read.
            if (loaded != null) ShowImages(path, loaded);
            else ReadStatus.Text = UiText.Get("wimInfo.previous");
        }
        finally { BrowseButton.IsEnabled = true; }
    }

    private void PrepareGridMenu(object sender, ContextMenuEventArgs e)
    {
        if (e.CursorLeft >= 0)
        {
            var target = e.OriginalSource as DependencyObject;
            while (target != null && target is not DataGridCell)
                target = target is Visual ? VisualTreeHelper.GetParent(target) : LogicalTreeHelper.GetParent(target);
            if (target is not DataGridCell cell || cell.DataContext is not WimPresentation row)
            {
                e.Handled = true;
                return;
            }
            Images.SelectedItem = row;
            Images.CurrentCell = new DataGridCellInfo(row, cell.Column);
        }
        if (Current == null || !Images.CurrentCell.IsValid) e.Handled = true;
    }

    private void Copy(string? text)
    {
        if (string.IsNullOrEmpty(text)) return;
        try
        {
            Clipboard.SetText(text);
            Feedback.Text = UiText.Get("wimInfo.copied");
        }
        catch (ExternalException) { Feedback.Text = UiText.Get("wimInfo.copyFailed"); }
        feedbackTimer.Stop();
        feedbackTimer.Start();
    }

    private void CopyCell(object sender, RoutedEventArgs e)
    {
        if (Images.CurrentCell is { IsValid: true, Item: WimPresentation row } cell)
        {
            int index = Images.Columns.IndexOf(cell.Column);
            var cells = row.Cells;
            if (index >= 0 && index < cells.Length) Copy(cells[index]);
        }
    }
    private void CopyRow(object sender, RoutedEventArgs e) => Copy(Current?.RowText);
    private void CopyDetails(object sender, RoutedEventArgs e) => Copy(Current?.DetailsText());
    private void CopyProperty(object sender, RoutedEventArgs e)
    {
        if (sender is MenuItem item && ItemsControl.ItemsControlFromItemContainer(item) is ContextMenu menu
            && menu.PlacementTarget is FrameworkElement { DataContext: WimPresentation.Detail detail })
            Copy(detail.Value);
    }
    private void WindowKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape) { e.Handled = true; Close(); }
    }
    private void GridKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.C || Keyboard.Modifiers != ModifierKeys.Control) return;
        e.Handled = true;
        CopyCell(sender, e);
    }
}
