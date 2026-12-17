using UnattendLocal.Core;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Threading;
using UnattendLocal.Localization;
namespace UnattendLocal.Desktop;

public partial class SettingsSearchWindow : Window
{
    private readonly SettingsSearchSession session;
    private readonly DispatcherTimer refreshTimer = new() { Interval = TimeSpan.FromMilliseconds(120) };
    private bool ready, composing;
    private bool categoryChangedInDropDown;
    private SettingSearchResult? pressedResult;
    public SettingSearchResult? Selected { get; private set; }
    private int? PageIndex => (CategoryPicker.SelectedItem as SettingsSearchCatalog.Category)?.PageIndex;

    public SettingsSearchWindow() : this(InstallPlan.New(), new GeneratorService()) { }

    public SettingsSearchWindow(InstallPlan plan, GeneratorService service)
    {
        session = new SettingsSearchSession(plan, service);
        InitializeComponent();
        Language = XmlLanguage.GetLanguage(UiText.Language);
        CategoryPicker.ItemsSource = SettingsSearchCatalog.Categories;
        CategoryPicker.SelectedIndex = 0;
        refreshTimer.Tick += RefreshTick;
        TextCompositionManager.AddPreviewTextInputStartHandler(QueryBox, CompositionStarted);
        TextCompositionManager.AddPreviewTextInputHandler(QueryBox, CompositionCompleted);
        ready = true;
        RequestRefresh(immediate: true);
        SourceInitialized += (_, _) => UiTheme.UpdateTitleBar(this);
        Loaded += (_, _) => FocusQuery();
        Closed += (_, _) =>
        {
            ready = false;
            refreshTimer.Stop(); refreshTimer.Tick -= RefreshTick;
            TextCompositionManager.RemovePreviewTextInputStartHandler(QueryBox, CompositionStarted);
            TextCompositionManager.RemovePreviewTextInputHandler(QueryBox, CompositionCompleted);
        };
    }

    private void FocusQuery() { QueryBox.Focus(); QueryBox.SelectAll(); }
    private void FilterChanged(object sender, RoutedEventArgs e) => RequestRefresh(immediate: true);
    private void QueryChanged(object sender, TextChangedEventArgs e) => RequestRefresh();
    private void CategoryChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!ready || !ReferenceEquals(e.Source, CategoryPicker)) return;
        categoryChangedInDropDown |= CategoryPicker.IsDropDownOpen;
        RequestRefresh(immediate: true);
    }

    private void CategoryDropDownClosed(object? sender, EventArgs e)
    {
        if (!categoryChangedInDropDown) return;
        categoryChangedInDropDown = false;
        // The drop-down restores its own focus before we give it back to the query.
        Dispatcher.BeginInvoke(DispatcherPriority.Input, new Action(() =>
        {
            if (ready && !CategoryPicker.IsDropDownOpen && CategoryPicker.IsKeyboardFocusWithin)
            {
                QueryBox.Focus();
                QueryBox.CaretIndex = QueryBox.Text.Length;
            }
        }));
    }
    private void RequestRefresh(bool immediate = false)
    {
        if (!ready) return;
        pressedResult = null;
        refreshTimer.Stop();
        session.Request(QueryBox.Text, PageIndex, ConfiguredOnly.IsChecked == true, ChangedOnly.IsChecked == true);
        Results.IsEnabled = false;
        CountText.Text = global::UnattendLocal.Localization.UiText.Translate(composing ? global::UnattendLocal.Localization.UiText.Source("text.a76384631aba") : global::UnattendLocal.Localization.UiText.Source("text.17b50b3fb946"));
        if (composing) return;
        if (immediate) Refresh(); else refreshTimer.Start();
    }
    private void RefreshTick(object? sender, EventArgs e) => Refresh();
    private void Refresh()
    {
        refreshTimer.Stop();
        if (!ready || composing || !session.IsPending) return;
        session.Refresh();
        Results.ItemsSource = session.Results;
        Results.IsEnabled = true;
        Results.SelectedIndex = session.Results.Count > 0 ? 0 : -1;
        session.Select(Results.SelectedItem as SettingSearchResult);
        string category = ((SettingsSearchCatalog.Category)CategoryPicker.SelectedItem).Label;
        CountText.Text = global::UnattendLocal.Localization.UiText.Translate(session.Results.Count == 0
            ? (PageIndex.HasValue ? global::UnattendLocal.Localization.UiText.Format("message.9fef9b79ea72", new string[] { global::UnattendLocal.Localization.UiText.Arg((category), 0, null) }) : global::UnattendLocal.Localization.UiText.Source("text.5c25e9075b12"))
            : global::UnattendLocal.Localization.UiText.Format("message.25dcd97d4076", new string[] { global::UnattendLocal.Localization.UiText.Arg((category), 0, null), global::UnattendLocal.Localization.UiText.Arg((session.Results.Count), 0, null) }));
    }
    private void CompositionStarted(object sender, TextCompositionEventArgs e) { composing = true; RequestRefresh(); }
    private void CompositionCompleted(object sender, TextCompositionEventArgs e)
    {
        if (!composing) return;
        composing = false;
        // TextInput is previewed before the committed text reaches TextBox.
        Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(() => RequestRefresh()));
    }
    private void ClearQueryClick(object sender, RoutedEventArgs e)
    {
        composing = false;
        QueryBox.Clear();
        RequestRefresh(immediate: true);
        FocusQuery();
    }
    private void ResultSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!ready || !ReferenceEquals(e.Source, Results)) return;
        session.Select(Results.SelectedItem as SettingSearchResult);
    }
    private void Locate()
    {
        if (composing) return;
        Refresh(); // Enter immediately after typing must use the latest query.
        if (session.Selected is {} result) { Selected = result; DialogResult = true; }
    }
    private SettingSearchResult? ResultAt(MouseButtonEventArgs e) =>
        e.OriginalSource is DependencyObject source &&
        ItemsControl.ContainerFromElement(Results, source) is ListBoxItem { Content: SettingSearchResult result }
            ? result : null;

    private void ResultPressed(object sender, MouseButtonEventArgs e) =>
        pressedResult = session.IsPending || CategoryPicker.IsDropDownOpen ? null : ResultAt(e);

    private void ResultsMouseLeave(object sender, MouseEventArgs e) => pressedResult = null;

    private void ResultReleased(object sender, MouseButtonEventArgs e)
    {
        var target = pressedResult;
        pressedResult = null;
        // A category click can release over the result list after the drop-down closes.
        if (target is null || session.IsPending || CategoryPicker.IsDropDownOpen || !ReferenceEquals(target, ResultAt(e))) return;
        session.Select(target);
        if (session.Selected is null) return;
        e.Handled = true;
        Locate();
    }
    private void SearchKeyDown(object sender, KeyEventArgs e)
    {
        if (composing || e.Key == Key.ImeProcessed) return;
        if (CategoryPicker.IsDropDownOpen) return;
        if (e.Key == Key.Escape) { e.Handled = true; Close(); }
        else if (e.Key == Key.L && Keyboard.Modifiers == ModifierKeys.Control) { FocusQuery(); e.Handled = true; }
        else if (e.Key == Key.Enter && (QueryBox.IsKeyboardFocusWithin || Results.IsKeyboardFocusWithin)) { Locate(); e.Handled = true; }
        else if ((e.Key == Key.Down || e.Key == Key.Up) && QueryBox.IsKeyboardFocusWithin)
        {
            if (session.IsPending) Refresh();
            if (Results.Items.Count > 0)
            {
                Results.SelectedIndex = Math.Clamp(Results.SelectedIndex + (e.Key == Key.Down ? 1 : -1), 0, Results.Items.Count - 1);
                Results.ScrollIntoView(Results.SelectedItem);
            }
            e.Handled = true;
        }
    }
}
