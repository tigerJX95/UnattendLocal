using System.Globalization;
using System.Runtime.InteropServices;
using System.Windows.Interop;
using System.Text;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Threading;
using System.Xml.Linq;
using UnattendLocal.Core;
using UnattendLocal.Desktop;
using UnattendLocal.Localization;

internal static class Program
{
    // Flush inherited DataContext and binding attachment work before assertions.
    private static void DrainDispatcher() => Dispatcher.CurrentDispatcher.Invoke(
        () => { }, DispatcherPriority.ApplicationIdle, CancellationToken.None, TimeSpan.FromSeconds(5));

    [STAThread]
    private static void Main(string[] args)
    {
        bool indonesian = args.Length == 2 && args[1] == "--indonesian";
        if (args.Length != 1 && !indonesian)
            throw new ArgumentException("Provide MainWindow.xaml and optionally --indonesian.");
        CheckSearchLinePrecision();
        if (indonesian)
        {
            var host = new CultureInfo("id-ID", false);
            CultureInfo.CurrentCulture = CultureInfo.DefaultThreadCurrentCulture = host;
            UiText.SetLanguage("id-ID");
            if (UiText.Get("navigation.title") != "Navigasi" || !UiText.BuiltInCodes.All(UiText.IsSupported))
                throw new InvalidOperationException("Built-in Indonesian not active.");
        }
        var xaml = XDocument.Load(args[0]);
        XNamespace ns = "http://schemas.microsoft.com/winfx/2006/xaml/presentation";
        XNamespace x = "http://schemas.microsoft.com/winfx/2006/xaml";
        int checks = 0;
        foreach (var culture in indonesian ? new[] { "id-ID" } : new[] { "en-US", "zh-CN" })
        foreach (var mode in new[] { "fixed", "match", "interactive", "script" })
        foreach (var field in new[] { "PeMinCapacityEditor", "PeMaxCapacityEditor" })
        {
            // Use the production XAML binding, including its converter and validation settings.
            var original = xaml.Descendants(ns + "TextBox").Single(e => (string?)e.Attribute(x + "Name") == field);
            var host = (StackPanel)XamlReader.Parse(
                "<StackPanel xmlns=\"" + ns + "\" xmlns:x=\"" + x + "\" xmlns:local=\"clr-namespace:UnattendLocal.Desktop;assembly=UnattendLocal\">" +
                "<StackPanel.Resources><local:OptionalIntegerConverter x:Key=\"OptionalInteger\"/></StackPanel.Resources>" + original + "</StackPanel>");
            var editor = (TextBox)host.Children[0];
            var plan = new InstallPlan { PeTargetMode = mode, PeTargetScript = "WScript.Echo 0" };
            host.Language = XmlLanguage.GetLanguage(culture);
            var viewModel = new MainViewModel { Plan = plan };
            host.DataContext = viewModel;
            DrainDispatcher();
            var expression = editor.GetBindingExpression(TextBox.TextProperty)
                ?? throw new Exception($"{culture}/{mode}/{field}: production Text binding is missing.");
            int? Value() => field == "PeMinCapacityEditor" ? plan.PeMinDiskGiB : plan.PeMaxDiskGiB;
            void Check(bool condition, string message)
            {
                if (!condition)
                {
                    string errors = string.Join("; ", Validation.GetErrors(editor).Select(e => e.ErrorContent?.ToString()));
                    throw new Exception($"{culture}/{mode}/{field}: {message} Status={expression.Status}; Text=[{editor.Text}]; Plan={Value()?.ToString(CultureInfo.InvariantCulture) ?? "null"}; ResolvedProperty={expression.ResolvedSourcePropertyName}; Validation=[{errors}]");
                }
                checks++;
            }
            void Enter(string text)
            {
                editor.SetCurrentValue(TextBox.TextProperty, text);
                DrainDispatcher();
                Check(ReferenceEquals(expression, editor.GetBindingExpression(TextBox.TextProperty)), "Editing must retain the binding.");
            }
            string property = field == "PeMinCapacityEditor" ? nameof(InstallPlan.PeMinDiskGiB) : nameof(InstallPlan.PeMaxDiskGiB);
            Check(expression.Status == BindingStatus.Active && ReferenceEquals(expression.DataItem, viewModel)
                && ReferenceEquals(expression.ResolvedSource, plan) && expression.ResolvedSourcePropertyName == property,
                "Binding must resolve to the intended plan property before testing input.");
            Check(editor.Text == "" && !Validation.GetHasError(editor), "Initial null must display blank without an error.");
            // An empty editor alone cannot prove that a nullable binding is attached.
            if (field == "PeMinCapacityEditor") plan.PeMinDiskGiB = 32; else plan.PeMaxDiskGiB = 32;
            DrainDispatcher();
            Check(editor.Text == "32" && !Validation.GetHasError(editor), "Plan changes must reach the editor.");
            if (field == "PeMinCapacityEditor") plan.PeMinDiskGiB = null; else plan.PeMaxDiskGiB = null;
            DrainDispatcher();
            Check(editor.Text == "" && !Validation.GetHasError(editor), "Clearing the plan must clear the editor.");
            Enter("64");
            Check(Value() == 64 && !Validation.GetHasError(editor), "Valid input must reach the plan.");
            plan.ConfirmWipeDisk = true;
            Enter("");
            Check(Value() is null && !Validation.GetHasError(editor) && !plan.ConfirmWipeDisk, "Clearing must write null and revoke disk consent.");
            Enter(" \t ");
            Check(Value() is null && !Validation.GetHasError(editor), "Whitespace must mean no capacity limit.");
            Enter("128");
            Check(Value() == 128 && !Validation.GetHasError(editor), "A second valid value must reach the plan.");
            foreach (var invalid in new[] { "abc", "64abc", "64.5", "64,5", "1.234", "1,234", "99999999999999999999" })
            {
                Enter(invalid);
                Check(Validation.GetHasError(editor) && Value() == 128, "Invalid input must remain a blocking binding error.");
            }
            Enter("");
            Check(Value() is null && !Validation.GetHasError(editor), "Clearing invalid input must recover the binding.");
            Enter("256");
            Check(Value() == 256 && !Validation.GetHasError(editor), "Recovered binding must accept valid input.");
            Console.WriteLine($"PASS {culture}/{mode}/{field}");
            BindingOperations.ClearAllBindings(editor);
            host.DataContext = null;
            DrainDispatcher();
        }
        Console.WriteLine($"Optional capacity WPF bindings: {checks} checks passed.");
        if (indonesian)
        {
            CheckIndonesianWindows();
            Console.WriteLine("Indonesian WPF regression passed.");
        }
        else CheckLocalAccountsListTheme();
    }

    // The Indonesian UI regression runs in a dedicated process. Never mutate user language preferences.
    private static void CheckIndonesianWindows()
    {
        var app = new App();
        app.InitializeComponent();
        // App.OnStartup reads the saved language before raising Startup. Restore the
        // test language there, before WPF constructs the window from StartupUri.
        app.Startup += (_, _) => UiText.SetLanguage("id-ID");
        DrainDispatcher();
        var window = app.MainWindow as MainWindow
            ?? throw new InvalidOperationException("WPF startup did not create the main window.");
        try
        {
            window.UpdateLayout();
            if (UiText.Language != "id-ID" || window.Language != XmlLanguage.GetLanguage("id-ID") ||
                CultureInfo.CurrentUICulture.Name != "id-ID")
                throw new Exception($"Incorrect Indonesian WPF culture: UI={UiText.Language}, " +
                    $"window={window.Language.IetfLanguageTag}, culture={CultureInfo.CurrentUICulture.Name}.");
            CheckLanguageMenu(window);
            CheckEditionBindings(window);
            CheckTimeZoneBindings(window);
            foreach (string theme in new[] { "Light", "Dark" })
            {
                UiTheme.Apply(theme, save: false);
                var search = new SettingsSearchWindow();
                try
                {
                    search.Show();
                    DrainDispatcher();
                    var query = (TextBox)search.FindName("QueryBox");
                    if (query.Language != XmlLanguage.GetLanguage("id-ID"))
                        throw new Exception("Indonesian query language lost.");
                    CheckSearchResultsTheme(search);
                    foreach (var term in new[] { "Tombol Sticky", "kunci produk", "nama komputer", "Pengaturan dasar" })
                        CheckSearchQueryFits(query, term);
                    query.FontSize = 26;
                    CheckSearchQueryFits(query, "Pengaturan");
                }
                finally { search.Close(); }
            }
            CheckPinsAndWim(window);
            CheckInlineImageActions(window);
            CheckPackageAndScriptActions(window);
            CheckIndependentPolicies(window);
            Console.WriteLine("PASS id-ID window, search, SKU, time zone, themes, menu and layout.");
        }
        finally { window.Close(); }
    }

    private static void CheckIndependentPolicies(MainWindow window)
    {
        var pages = (TabControl)window.FindName("Pages");
        var vm = (MainViewModel)window.DataContext;
        var originalPlan = vm.Plan;
        var originalPage = pages.SelectedItem;
        try
        {
            var plan = InstallPlan.New();
            vm.Plan = plan;
            foreach (var (page, left, right, first, second) in new[]
            {
                (6, "SettingAnchor125", "DeviceCoInstallers", nameof(plan.PreventDeviceMetadataFromNetwork), nameof(plan.DisableCoInstallers)),
                (10, "SettingAnchor184", "EdgeInstallShortcut", nameof(plan.DeleteEdgeDesktopIcon), nameof(plan.PreventEdgeDesktopShortcut))
            })
            {
                pages.SelectedIndex = page;
                DrainDispatcher();
                var a = (CheckBox)window.FindName(left);
                var b = (CheckBox)window.FindName(right);
                var pa = typeof(InstallPlan).GetProperty(first)!;
                var pb = typeof(InstallPlan).GetProperty(second)!;
                if (a.IsChecked != false || b.IsChecked != false || !a.IsEnabled || !b.IsEnabled)
                    throw new Exception($"Unexpected initial state: {left}/{right}");
                a.SetCurrentValue(ToggleButton.IsCheckedProperty, true);
                DrainDispatcher();
                if (!(bool)pa.GetValue(plan)! || (bool)pb.GetValue(plan)! || b.IsChecked != false)
                    throw new Exception($"Unexpected coupling: {left} -> {right}");
                b.SetCurrentValue(ToggleButton.IsCheckedProperty, true);
                DrainDispatcher();
                if (!(bool)pa.GetValue(plan)! || !(bool)pb.GetValue(plan)!)
                    throw new Exception($"Unable to select both policies: {left}/{right}");
                pa.SetValue(plan, false);
                DrainDispatcher();
                if (a.IsChecked != false || b.IsChecked != true)
                    throw new Exception($"Unexpected coupling: {right} -> {left}");
            }
        }
        finally
        {
            vm.Plan = originalPlan;
            pages.SelectedItem = originalPage;
            DrainDispatcher();
        }
        Console.WriteLine("PASS independent device settings and Edge policy bindings.");
    }

    private static void CheckLocalAccountsListTheme()
    {
        var app = new App();
        app.InitializeComponent();
        var window = new MainWindow();
        try
        {
            var list = (ListBox)window.FindName("LocalUsersList");
            var accountMode = (ComboBox)window.FindName("SettingAnchor070");
            var pages = (TabControl)window.FindName("Pages");
            pages.SelectedItem = pages.Items.OfType<TabItem>()
                .Single(page => Equals(page.Header, UiText.Source("text.4e21977cff0f")));
            var plan = ((MainViewModel)window.DataContext).Plan;
            var automatic = UiText.Source("text.cdaa9a6700f6");
            var modes = accountMode.Items.Cast<ComboBoxItem>().Select(item => (string)item.Content).ToArray();
            foreach (var theme in new[] { "Dark", "Light", "Dark" })
            {
                UiTheme.Apply(theme, save: false);
                foreach (var mode in modes)
                {
                    plan.AccountMode = mode;
                    DrainDispatcher();
                    list.ApplyTemplate();
                    var border = list.Template.FindName("ListBorder", list) as Border;
                    var inputBrush = (SolidColorBrush)app.FindResource("InputBrush");
                    if (list.IsEnabled != (mode == automatic)
                        || border?.Background is not SolidColorBrush background
                        || background.Color != inputBrush.Color)
                        throw new Exception($"{theme}/{mode}: the account list must use the current theme in both enabled and disabled states.");
                }
            }
            Console.WriteLine("PASS local account list theme across account modes and theme switches.");
            CheckSidebarLayout(window);
            CheckSearchInputLanguages();
            CheckSettingsSearchCategory();
            CheckExportErrorNavigation(window);
            CheckButtonToolTips(window);
            CheckTimeZoneBindings(window);
            CheckEditionBindings(window);
            CheckLanguageMenu(window);
            PowerTimeoutBindings.Run(DrainDispatcher);
            CheckPinsAndWim(window);
            CheckInitialVolume(window);
            CheckInlineImageActions(window);
            CheckPackageAndScriptActions(window);
            CheckIndependentPolicies(window);
            StorageRegionalBindings.Run(window, DrainDispatcher);
            ExampleEditorBindings.Run(window, DrainDispatcher, CheckScriptExampleCopy);
            CheckAdvancedXmlFormThemes(window);
            CheckSetupLogTheme(window);
            CheckDeploymentReviewWindows(window);
            CheckAboutWindowLayout(window);
        }
        finally
        {
            window.Close();
        }
    }

    private static void CheckScriptExampleCopy(MainWindow window)
    {
        var editor = (TextBox)window.FindName("ScriptExampleEditor");
        var vm = (MainViewModel)window.DataContext;
        var script = new ScriptEntry();
        vm.Plan.Scripts.Add(script);
        vm.SelectedScript = script;
        try
        {
            DrainDispatcher();
            editor.ApplyTemplate();
            var hint = (TextBlock)editor.Template.FindName("CopyExampleHint", editor);
            if (string.IsNullOrEmpty(ExampleText.GetValue(editor)) || hint.Visibility != Visibility.Collapsed
                || ExampleText.CopyCommand.CanExecute(editor) || ExampleText.CopyContentCommand.CanExecute(editor))
                throw new Exception("A guide-only empty editor must display guidance without enabling either copy command.");

            script.Content = "Write-Output 'User script'";
            DrainDispatcher();
            if (ExampleText.CopyCommand.CanExecute(editor) || !ExampleText.CopyContentCommand.CanExecute(editor))
                throw new Exception("Typing a script must enable copying its content independently of the example.");

            script.Content = "";
            script.Type = "Cmd";
            DrainDispatcher();
            if (hint.Visibility != Visibility.Visible || !ExampleText.CopyCommand.CanExecute(editor)
                || ExampleText.GetValue(editor) != CustomScripts.DirectoryExample || ExampleText.CopyContentCommand.CanExecute(editor))
                throw new Exception("Switching to System CMD must enable only the built-in example copy command.");

            script.Type = "Ps1";
            DrainDispatcher();
            if (hint.Visibility != Visibility.Collapsed || ExampleText.CopyCommand.CanExecute(editor))
                throw new Exception("Returning to System PowerShell must disable copying guidance again.");
        }
        finally
        {
            vm.Plan.Scripts.Remove(script);
        }
        Console.WriteLine("PASS script editor guidance, example and content copy availability.");
    }

    private static void CheckSearchResultsTheme(SettingsSearchWindow dialog)
    {
        var results = (ListBox)dialog.FindName("Results");
        var query = (TextBox)dialog.FindName("QueryBox");
        var clear = (Button)dialog.FindName("ClearQueryButton");
        void CheckSurface(bool enabled)
        {
            // Disabled WPF themes can override the rendered border while ListBox.Background
            // still reports the expected color. Check the template surface itself.
            results.ApplyTemplate();
            if (results.IsEnabled != enabled ||
                results.Template.FindName("ListBorder", results) is not Border surface ||
                surface.Background is not SolidColorBrush background ||
                surface.BorderBrush is not SolidColorBrush outline ||
                background.Color != ((SolidColorBrush)dialog.FindResource("SurfaceBrush")).Color ||
                outline.Color != ((SolidColorBrush)dialog.FindResource("BorderBrush")).Color)
                throw new Exception($"{UiTheme.Current}/{UiText.Language}: unexpected search list surface, enabled={enabled}.");
        }

        CheckSurface(true);
        // Inspect synchronously before the debounce timer replaces the old results.
        foreach (string term in new[] { "W", "WI", "WIM", "WI", "W", "" })
        {
            query.Text = term;
            CheckSurface(false);
        }
        clear.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        CheckSurface(true);
    }

    private static void CheckSearchInputLanguages()
    {
        var han = UiText.SourceResources.Values.Concat(UiText.TraditionalChineseResources.Values)
            .SelectMany(text => text.EnumerateRunes())
            .Where(rune => rune.Value is >= 0x3400 and <= 0x4DBF or >= 0x4E00 and <= 0x9FFF
                or >= 0xF900 and <= 0xFAFF or >= 0x20000 and <= 0x2FA1F or >= 0x30000 and <= 0x323AF)
            .Distinct().OrderBy(rune => rune.Value).ToArray();
        var groups = han.Chunk(16).Select(group => string.Concat(group.Select(rune => rune.ToString()))).ToArray();
        string previousLanguage = UiText.Language;
        try
        {
            foreach (string language in UiText.BuiltInCodes)
            {
                UiText.SetLanguage(language);
                var dialog = new SettingsSearchWindow();
                try
                {
                    dialog.Show();
                    DrainDispatcher();
                    var query = (TextBox)dialog.FindName("QueryBox");
                    var clear = (Button)dialog.FindName("ClearQueryButton");
                    if (query.Language != XmlLanguage.GetLanguage(language))
                        throw new Exception($"{language}: the search field must use the active language for font fallback.");

                    CheckSearchResultsTheme(dialog);
                    foreach (string input in groups)
                        CheckSearchQueryFits(query, input);
                    foreach (string input in new[] { "简体中文（动画）", "繁體中文（動畫）", "Windows 11: signed-in", "Ｗｉｎｄｏｗｓ 11・動畫", "动画𠮷龘", "gy É ï", "サインイン アニメーション", "첫 로그인 애니메이션", "Animasi masuk pertama" })
                        CheckSearchQueryFits(query, input);

                    query.FontSize = 26;
                    CheckSearchQueryFits(query, "動畫 Windows gy");
                    if (clear.ActualHeight != query.ActualHeight)
                        throw new Exception($"{language}: the clear button must grow with the search field.");
                }
                finally { dialog.Close(); }
            }
        }
        finally { UiText.SetLanguage(previousLanguage); }
        Console.WriteLine($"PASS search input viewport for {han.Length} Han characters from the language packs, plus English, mixed queries, and enlarged text.");
    }

    private static bool SearchLineFits(double viewportHeight, double lineHeight)
    {
        // WPF TextDpi.ToTextDpi rounds to 1/300 DIP. Glyph bounds can retain
        // finer font metrics than the viewport, even for the same formatted line.
        const double textUnitsPerDip = 300;
        return Math.Round(viewportHeight * textUnitsPerDip) >= Math.Round(lineHeight * textUnitsPerDip);
    }

    private static void CheckSearchLinePrecision()
    {
        // Observed at 96 DPI for "Pengaturan" at font size 26. A shortfall of
        // one text unit must still fail, as must a full DIP of clipping.
        if (!SearchLineFits(33.02, 33.0205078125) || SearchLineFits(33.02, 33.02 + 1.0 / 300) ||
            SearchLineFits(33.02, 34.02))
            throw new Exception("Search height must be compared at WPF text precision.");
        Console.WriteLine("PASS search line height rounding and clipping boundaries.");
    }

    private static void CheckSearchQueryFits(TextBox query, string input)
    {
        query.SelectAll();
        query.SelectedText = input;
        query.UpdateLayout();
        var start = query.GetRectFromCharacterIndex(0);
        var end = query.GetRectFromCharacterIndex(input.Length - 1, trailingEdge: true);
        if (query.Text != input || start.IsEmpty || end.IsEmpty || start.Height <= 0 ||
            !SearchLineFits(query.ViewportHeight, Math.Max(start.Height, end.Height)) || Math.Abs(start.Top - end.Top) > 0.5)
            throw new Exception($"{query.Language.IetfLanguageTag}: the complete search query must fit on one line: {input}. " +
                $"Text matches={query.Text == input}, font={query.FontSize}, height={query.ActualHeight}, " +
                $"viewport={query.ViewportHeight}, start={start}, end={end}, dpi={VisualTreeHelper.GetDpi(query).PixelsPerInchY}.");
    }

    private static void CheckSettingsSearchCategory()
    {
        var dialog = new SettingsSearchWindow();
        var category = (ComboBox)dialog.FindName("CategoryPicker");
        var query = (TextBox)dialog.FindName("QueryBox");
        var clear = (Button)dialog.FindName("ClearQueryButton");
        var results = (ListBox)dialog.FindName("Results");
        var network = SettingsSearchCatalog.Categories.Single(item => item.PageIndex == 5);
        SettingSearchResult? expected = null;
        var exercise = dialog.Dispatcher.InvokeAsync(() =>
        {
            try
            {
                if (query.Text.Length != 0 || category.SelectedIndex != 0)
                    throw new Exception("Search must open with all categories and an empty query.");
                if (!query.IsEnabled || ExampleText.CopyCommand.CanExecute(query) || ExampleText.GetAllowCopyExample(query))
                    throw new Exception("Search must accept input without offering to copy its instructions.");
                if (query.IsReadOnly || query.CaretBrush is not SolidColorBrush { Color.A: 0 })
                    throw new Exception("The search field must stay editable with a hidden caret.");
                if (Grid.GetColumn(category) != 0 || Grid.GetColumn(query) != 1 || Grid.GetColumn(clear) != 2 ||
                    query.ActualHeight <= 0 || category.ActualHeight != query.ActualHeight || clear.ActualHeight != query.ActualHeight)
                    throw new Exception("The category, query and clear controls must share one row and height.");

                query.Text = "DNS";
                category.IsDropDownOpen = true;
                category.SelectedItem = network;
                category.IsDropDownOpen = false;
                dialog.UpdateLayout();
                if (!dialog.IsVisible || query.Text != "DNS" ||
                    results.Items.Count == 0 || results.Items.Cast<SettingSearchResult>().Any(item => item.PageIndex != network.PageIndex))
                    throw new Exception("Changing search category must keep the dialog and query and filter the results.");

                expected = (SettingSearchResult)results.Items[0];
                results.ScrollIntoView(expected);
                dialog.UpdateLayout();
                var row = (ListBoxItem)results.ItemContainerGenerator.ContainerFromItem(expected);
                void SendMouse(RoutedEvent action) => results.RaiseEvent(
                    new MouseButtonEventArgs(Mouse.PrimaryDevice, Environment.TickCount, MouseButton.Left)
                    {
                        RoutedEvent = action,
                        Source = row,
                    });

                SendMouse(UIElement.PreviewMouseLeftButtonUpEvent);
                if (!dialog.IsVisible || dialog.Selected is not null)
                    throw new Exception("Releasing the category click over a result must not navigate.");

                clear.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                if (!dialog.IsVisible || query.Text.Length != 0 || !ReferenceEquals(category.SelectedItem, network) ||
                    results.Items.Count != SettingsSearchCatalog.Search("", network.PageIndex).Count)
                    throw new Exception("Clearing the query must keep the category and show all settings within it.");

                expected = (SettingSearchResult)results.Items[0];
                results.ScrollIntoView(expected);
                dialog.UpdateLayout();
                row = (ListBoxItem)results.ItemContainerGenerator.ContainerFromItem(expected);
                SendMouse(UIElement.PreviewMouseLeftButtonDownEvent);
                SendMouse(UIElement.PreviewMouseLeftButtonUpEvent);
            }
            finally
            {
                if (dialog.IsVisible) dialog.Close();
            }
        }, DispatcherPriority.ApplicationIdle);

        bool? accepted = dialog.ShowDialog();
        exercise.Task.GetAwaiter().GetResult();
        if (accepted != true || expected is null || !ReferenceEquals(expected, dialog.Selected))
            throw new Exception("Clicking a search result must close the dialog and return that result.");
        var reopened = new SettingsSearchWindow();
        try
        {
            if (((TextBox)reopened.FindName("QueryBox")).Text.Length != 0 ||
                ((ComboBox)reopened.FindName("CategoryPicker")).SelectedIndex != 0)
                throw new Exception("A new search window must reset the query and category.");
        }
        finally { reopened.Close(); }
        Console.WriteLine("PASS search layout, category filtering, clearing, and explicit result navigation.");
    }

    private static void CheckExportErrorNavigation(MainWindow window)
    {
        var vm = (MainViewModel)window.DataContext;
        var pages = (TabControl)window.FindName("Pages");
        var exportPage = (TabItem)window.FindName("ExportPage");
        var editor = (TextBox)window.FindName("PinsExampleEditor");
        var editGroup = (StackPanel)editor.Parent;
        var cardBody = (StackPanel)editGroup.Parent;
        var card = (Border)cardBody.Parent;
        var layoutPage = pages.Items.OfType<TabItem>().Single(tab => tab.Content is ScrollViewer page && page.Content == card.Parent);
        var scroll = (ScrollViewer)layoutPage.Content;
        var originalPage = pages.SelectedItem;
        var originalPlan = vm.Plan;
        var originalLanguage = (UiText.LanguagePreference, UiText.Language, WindowLanguage: window.Language);
        double originalHeight = window.Height;
        double originalMaxHeight = scroll.MaxHeight;
        try
        {
            var plan = InstallPlan.New();
            plan.Users[0].Password = "ExampleNavigation1";
            plan.StartPinsMode = ShellSettings.CustomJson;
            plan.StartPinsJson = """{"pinnedList":[],"pinnedList":[]}""";
            vm.Plan = plan;
            window.Height = 960;
            // Exercise both the previous default and the English Windows runner, independent
            // of saved preferences. Wrapping and the available work area affect what fits.
            foreach (string language in new[] { "zh-CN", "en-US" })
            {
                UiText.SetLanguage(language);
                window.Language = XmlLanguage.GetLanguage(language);
                pages.SelectedItem = layoutPage;
                scroll.MaxHeight = originalMaxHeight;
                DrainDispatcher();
                window.UpdateLayout();

                CheckPinsAtHeight(card.ActualHeight + 16);
                CheckPinsAtHeight(card.ActualHeight - 12); // Body fits, outer border can be clipped.
                CheckPinsAtHeight(editGroup.ActualHeight + 16);
                CheckPinsAtHeight(editor.ActualHeight + 16);
            }

            void CheckPinsAtHeight(double limit)
            {
                editor.Select(0, 0);
                scroll.MaxHeight = limit;
                scroll.ScrollToTop();
                DrainDispatcher();
                pages.SelectedItem = exportPage;
                DrainDispatcher();
                var export = VisualDescendants<Button>((ScrollViewer)exportPage.Content).Single(button =>
                    button.GetBindingExpression(ContentControl.ContentProperty)?.ParentBinding.Path.Path == nameof(MainViewModel.ExportXmlButtonText));

                // Show the actual validation dialog and choose its correction action.
                var accept = window.Dispatcher.InvokeAsync(() =>
                {
                    var dialog = window.OwnedWindows.OfType<Window>().Single();
                    var locate = VisualDescendants<Button>(dialog).SingleOrDefault(button =>
                        Equals(button.Content, UiText.Get("text.90e01acb5c9e")));
                    var confirm = VisualDescendants<Button>(dialog).SingleOrDefault(button =>
                        Equals(button.Content, UiText.Get("text.fac2a67ad878")));
                    if (locate == null || confirm == null || !confirm.IsDefault)
                    {
                        dialog.Close();
                        throw new Exception("The export dialog must offer Go to and keep OK as the default button.");
                    }
                    locate.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                }, DispatcherPriority.ApplicationIdle);
                export.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                DrainDispatcher();
                accept.Task.GetAwaiter().GetResult();
                window.UpdateLayout();

                var viewport = (ScrollContentPresenter)scroll.Template.FindName("PART_ScrollContentPresenter", scroll);
                if (pages.SelectedItem != layoutPage || !editor.IsVisible ||
                    editor.SelectedText != plan.StartPinsJson || plan.StartPinsJson != """{"pinnedList":[],"pinnedList":[]}""")
                    throw new Exception($"{UiText.Language}: export navigation changed the page, JSON or selection.");

                // MaxHeight is only a ceiling. Verify the largest complete context that
                // fits the measured viewport, including the panel inside the card padding.
                FrameworkElement[] contexts = [card, cardBody, editGroup, editor];
                if (contexts.Any(element => !element.IsVisible || element.ActualHeight <= 0))
                    throw new Exception($"{UiText.Language}: Start pins layout was not measured.");
                var expected = contexts.FirstOrDefault(element => element.ActualHeight <= viewport.ActualHeight)
                    ?? throw new Exception($"{UiText.Language}: viewport {viewport.ActualHeight} cannot fit editor {editor.ActualHeight}.");
                double top = expected.TranslatePoint(new Point(), viewport).Y;
                if (top < -1 || top + expected.ActualHeight > viewport.ActualHeight + 1)
                    throw new Exception($"{UiText.Language}: export navigation clipped {expected.GetType().Name}: top={top}, height={expected.ActualHeight}, viewport={viewport.ActualHeight}, limit={limit}.");
            }

            plan.StartPinsMode = InstallPlan.New().StartPinsMode;
            plan.InteractiveLanguage = false;
            plan.ImageLanguage = "";
            var languagePage = pages.Items.OfType<TabItem>().Single(tab => Equals(tab.Header, UiText.Source("text.692873ddd8f4")));

            foreach (bool navigate in new[] { false, true })
            {
                pages.SelectedItem = exportPage;
                DrainDispatcher();
                var export = VisualDescendants<Button>((ScrollViewer)exportPage.Content).Single(button =>
                    button.GetBindingExpression(ContentControl.ContentProperty)?.ParentBinding.Path.Path == nameof(MainViewModel.ExportXmlButtonText));
                var accept = window.Dispatcher.InvokeAsync(() =>
                {
                    var dialog = window.OwnedWindows.OfType<Window>().Single();
                    var buttons = VisualDescendants<Button>(dialog).ToArray();
                    var confirm = buttons.SingleOrDefault(button => Equals(button.Content, UiText.Get("text.fac2a67ad878")));
                    var locate = buttons.SingleOrDefault(button => Equals(button.Content, UiText.Get("text.90e01acb5c9e")));
                    if (confirm == null || locate == null)
                    {
                        dialog.Close();
                        throw new Exception("An empty display language must offer both OK and Go to.");
                    }
                    (navigate ? locate : confirm).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                }, DispatcherPriority.ApplicationIdle);
                export.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                DrainDispatcher();
                accept.Task.GetAwaiter().GetResult();
                if (pages.SelectedItem != (navigate ? languagePage : exportPage))
                    throw new Exception("OK must stay on export; Go to must open Basic settings.");
            }
        }
        finally
        {
            UiText.SetLanguagePreference(originalLanguage.LanguagePreference, originalLanguage.Language);
            window.Language = originalLanguage.WindowLanguage;
            scroll.MaxHeight = originalMaxHeight;
            window.Height = originalHeight;
            vm.Plan = originalPlan;
            pages.SelectedItem = originalPage;
            DrainDispatcher();
        }
        Console.WriteLine("PASS export error navigation reveals the complete Start pins card or the largest fitting editor group.");
    }

    private static void CheckWimTable(MainWindow owner)
    {
        string previousLanguage = UiText.Language, previousTheme = UiTheme.Current;
        const string path = @"C:\fixtures\install.wim";
        const string xml = """
            <WIM><IMAGE INDEX="7"><DISPLAYNAME>Windows 11 Pro</DISPLAYNAME><NAME>Professional</NAME>
            <WINDOWS><EDITIONID>Professional</EDITIONID><ARCH>9</ARCH></WINDOWS></IMAGE>
            <IMAGE INDEX="1"><NAME>Education</NAME><WINDOWS><EDITIONID>Education</EDITIONID></WINDOWS></IMAGE></WIM>
            """;
        var plan = new InstallPlan { ImageSelection = UiText.Source("text.9cbbdbe44e5d"), ImageIndex = 7 };
        var dialog = new WimInfoWindow(plan, path, WimCatalog.Parse(xml)) { Owner = owner, ShowActivated = false };
        try
        {
            dialog.Show();
            DrainDispatcher();
            var grid = (DataGrid)dialog.FindName("Images");
            var details = (ItemsControl)dialog.FindName("Properties");
            var file = (TextBox)dialog.FindName("FilePath");
            if (!grid.IsReadOnly || grid.CanUserAddRows || grid.CanUserDeleteRows || grid.Columns.Count != 6 ||
                grid.Items.Count != 2 || grid.SelectedItem is not WimPresentation { Index: 7, Matches: true } ||
                !file.IsReadOnly || file.Text != path || details.Items.Count != 8)
                throw new Exception("WIM inspection must open on the unique match with a read-only list and path.");
            var editSku = (Button)dialog.FindName("EditSku");
            var review = (TextBlock)dialog.FindName("Review");
            plan.EditionMode = UiText.Source("text.cc706914a2ad");
            plan.EditionId = "home";
            DrainDispatcher();
            if (!editSku.IsVisible || !review.Text.Contains("Professional") || plan.ImageIndex != 7)
                throw new Exception("Conflicting WIM metadata must expose the SKU action without changing the index.");
            plan.EditionId = "pro";
            DrainDispatcher();
            if (editSku.Visibility != Visibility.Collapsed || plan.ImageIndex != 7)
                throw new Exception("Changing the SKU must clear the old conflict.");
            grid.SelectedIndex = 0;
            string[] headers = ["index", "displayName", "name", "arch", "size", "created"];
            foreach (string theme in new[] { "Light", "Dark" })
            {
                UiTheme.Apply(theme, save: false);
                foreach (string language in UiText.BuiltInCodes.Where(code => code != "zh-CN").Append("zh-CN"))
                {
                    UiText.SetLanguage(language);
                    DrainDispatcher();
                    if (grid.SelectedItem is not WimPresentation { Index: 1, Matches: false } ||
                        grid.Items[1] is not WimPresentation { Index: 7, Matches: true } || plan.ImageIndex != 7 ||
                        details.Items[1] is not WimPresentation.Detail { Value: "Education" } detail ||
                        detail.Label != UiText.Get("wimInfo.edition") || dialog.Title != UiText.Get("wimInfo.title") ||
                        grid.Columns.Where((column, i) => !Equals(column.Header, UiText.Get("wimInfo." + headers[i]))).Any() ||
                        grid.ContextMenu?.Items.Count != 3 ||
                        !Equals(((MenuItem)grid.ContextMenu.Items[0]).Header, UiText.Get("wimInfo.cell")))
                        throw new Exception($"{theme}/{language}: WIM browsing or localized table failed.");
                }
            }
        }
        finally
        {
            dialog.Close();
            UiText.SetLanguage(previousLanguage);
            UiTheme.Apply(previousTheme, save: false);
            DrainDispatcher();
        }
    }

    private static void CheckPinsAndWim(MainWindow window)
    {
        CheckWimTable(window);
        var vm = (MainViewModel)window.DataContext;
        var tabs = (TabControl)window.FindName("Pages");
        var original = (vm.Plan, tabs.SelectedIndex, UiText.Language);
        try
        {
            var plan = QuickPresets.Create(QuickPresets.Minimal);
            vm.Plan = plan;
            tabs.SelectedIndex = 9;
            var calendar = (ComboBox)window.FindName("TaskbarCalendar");
            var center = (ComboBox)window.FindName("NotificationCenter");
            var warning = (TextBlock)window.FindName("ExportCalendarWarning");
            tabs.SelectedIndex = 1;
            DrainDispatcher();
            if (!calendar.IsVisible || !Equals(calendar.SelectedValue, "keep") || calendar.Items.Count != 4)
                throw new Exception("The calendar must retain system settings by default.");
            calendar.SetCurrentValue(ComboBox.SelectedValueProperty, "lunarTraditional");
            tabs.SelectedIndex = 9;
            DrainDispatcher();
            if (!center.IsVisible || !Equals(center.SelectedValue, "keep") || center.Items.Count != 3)
                throw new Exception("The notification center must retain system settings by default.");
            center.SetCurrentValue(ComboBox.SelectedValueProperty, "off");
            tabs.SelectedIndex = 14;
            DrainDispatcher();
            if (!warning.IsVisible || warning.Text != UiText.Get("v169.center.conflict") ||
                plan.NotificationCenter != "off" || plan.TaskbarCalendar != "lunarTraditional")
                throw new Exception("Show the calendar conflict without changing the selection.");
            plan.NotificationCenter = "on";
            DrainDispatcher();
            if (warning.Visibility != Visibility.Collapsed || plan.TaskbarCalendar != "lunarTraditional")
                throw new Exception("The old calendar warning must disappear.");
            plan.TaskbarCalendar = plan.NotificationCenter = "keep";
            tabs.SelectedIndex = 9;
            var once = (CheckBox)window.FindName("ApplyPinsOnceToggle");
            DrainDispatcher();
            if (once.IsEnabled) throw new Exception("Default Start pins must be untouched.");
            plan.StartPinsMode = ShellSettings.CustomJson;
            plan.StartPinsJson = "{";
            DrainDispatcher();
            if (once.IsEnabled || plan.StartPinsJson != "{") throw new Exception("Invalid pins draft must remain editable.");
            plan.StartPinsJson = ShellSettings.PinsExample;
            DrainDispatcher();
            if (!once.IsEnabled || !once.IsVisible) throw new Exception("Missing Start pins control.");
            once.SetCurrentValue(ToggleButton.IsCheckedProperty, true);
            DrainDispatcher();
            string draft = plan.StartPinsJson;
            if (ShellSettings.PinsOnce(plan) != true) throw new Exception("Start pins checkbox did not update JSON.");
            tabs.SelectedIndex = 3;
            var inspect = (Button)window.FindName("InspectWimButton");
            foreach (var language in UiText.BuiltInCodes.Where(code => code != "zh-CN").Append("zh-CN"))
            {
                UiText.SetLanguage(language);
                DrainDispatcher();
                if (!inspect.IsVisible || AutomationProperties.GetName(inspect) != UiText.Get("v167.wim") ||
                    plan.StartPinsJson != draft || once.IsChecked != true)
                    throw new Exception($"{language}: WIM action or Start pins binding failed.");
            }
        }
        finally
        {
            UiText.SetLanguage(original.Language);
            (vm.Plan, tabs.SelectedIndex) = (original.Plan, original.SelectedIndex);
            DrainDispatcher();
        }
    }

    private static void CheckButtonToolTips(MainWindow window)
    {
        var style = (Style)window.FindResource(typeof(Button));
        string previousLanguage = UiText.Language;
        try
        {
            foreach (string culture in new[] { "zh-CN", "en-US" })
            {
                UiText.SetLanguage(culture);
                foreach (string key in new[] { "text.b5141d3d19e9", "text.0c70665b6eb6", "text.fac2a67ad878",
                    "text.2cd0f3be8738", "text.3fd47edce45b", "review.diagnostic.export" })
                {
                    string label = UiText.Get(key);
                    var button = new Button { Style = style, Content = label, ContentTemplate = null };
                    DrainDispatcher();
                    if (button.ToolTip != null || AutomationProperties.GetName(button) != label)
                        throw new Exception($"{culture}/{key}: text buttons must keep their accessible name without an automatic tooltip.");
                }

                var helpButton = new Button { Style = style, Content = UiText.Source("plan.open") };
                var titleOnlyButton = new Button { Style = style, Content = UiText.Source("v122.copyScriptContent") };
                var explicitTip = new ToolTip { Content = UiText.Get("plan.open.help") };
                var textWithHelp = new Button { Style = style, Content = UiText.Get("plan.open"), ContentTemplate = null, ToolTip = explicitTip };
                DrainDispatcher();
                if (helpButton.ToolTip is not HelpTopic { Sections.Count: > 0 } help || UiText.Translate(help.Title) != UiText.Get("plan.open"))
                    throw new Exception($"{culture}: the icon button must retain its translated name and instructions.");
                if (titleOnlyButton.ToolTip is not HelpTopic { Sections.Count: 0 } titleOnly || UiText.Translate(titleOnly.Title) != UiText.Get("v122.copyScriptContent"))
                    throw new Exception($"{culture}: icon help that only names an action must display the name once.");
                if (!ReferenceEquals(textWithHelp.ToolTip, explicitTip))
                    throw new Exception($"{culture}: an explicit explanatory tooltip must override the text-button default.");
            }
            Console.WriteLine("Button tooltip WPF bindings passed in both interface languages.");
        }
        finally { UiText.SetLanguage(previousLanguage); }
    }

    private static void CheckLanguageMenu(MainWindow window)
    {
        var button = (Button)window.FindName("LanguagePickerButton");
        var menu = button.ContextMenu ?? throw new Exception("Missing language menu.");
        var themeButton = (Button)window.FindName("ThemeToggleButton");
        var themes = themeButton.ContextMenu ?? throw new Exception("Missing theme menu.");
        var vm = (MainViewModel)window.DataContext;
        string previous = UiText.Language, preference = UiText.LanguagePreference, originalTheme = UiTheme.Preference;
        string plan = PlanStore.Serialize(vm.Plan, includeSecrets: true);
        void VerifyMenu(ContextMenu current, string selected, Dictionary<string, string> labels)
        {
            current.IsOpen = true;
            DrainDispatcher();
            current.UpdateLayout();
            var items = current.Items.OfType<MenuItem>().ToArray();
            if (items.Length != labels.Count || items.Count(item => item.IsChecked) != 1)
                throw new Exception(UiText.Language + ": expected one selected preference.");
            foreach (var (code, text) in labels)
            {
                var item = items.Single(i => Equals(i.Tag, code));
                item.ApplyTemplate();
                var label = (TextBlock)item.Template.FindName("LanguageLabel", item);
                var mark = (FrameworkElement)item.Template.FindName("SelectedMark", item);
                bool active = selected == code;
                if (item.IsChecked != active || (mark.Visibility == Visibility.Visible) != active ||
                    !Equals(item.Header, text) || label.Text != text)
                    throw new Exception($"{UiText.Language}/{code}: wrong label or check mark in {current.Name}.");
            }
            current.IsOpen = false;
            DrainDispatcher();
        }
        try
        {
            menu.PlacementTarget = button;
            themes.PlacementTarget = themeButton;
            foreach (string ui in UiText.Languages.Select(item => item.Code).Append("zh-CN"))
            {
                UiText.SetLanguage(ui);
                string automatic = UiText.Get("appearance.system");
                var languageLabels = UiText.Languages.ToDictionary(x => x.Code, x => x.MenuLabel());
                languageLabels.Add(DisplayLanguage.SystemDefault, automatic);
                VerifyMenu(menu, ui, languageLabels);
                if (UiText.BuiltInCodes.Contains(ui))
                {
                    UiText.SetLanguagePreference(DisplayLanguage.SystemDefault, ui);
                    VerifyMenu(menu, DisplayLanguage.SystemDefault, languageLabels);
                    UiText.SetLanguage(ui);
                }
                var themeLabels = new Dictionary<string, string>
                {
                    [UiPreferences.SystemTheme] = automatic,
                    ["Light"] = UiText.Get("text.aa0819dfc4d8"), ["Dark"] = UiText.Get("text.a6b75d068032")
                };
                foreach (string theme in themeLabels.Keys)
                {
                    UiTheme.Apply(theme, save: false);
                    UiTheme.RefreshSystemTheme();
                    VerifyMenu(themes, theme, themeLabels);
                    if (UiTheme.Preference != theme || (theme != UiPreferences.SystemTheme && UiTheme.Current != theme))
                        throw new Exception("Automatic refresh changed a pinned theme.");
                    var icon = theme switch { "Dark" => "ThemeMoon", "Light" => "ThemeSun", _ => "ThemeSystem" };
                    foreach (var name in new[] { "ThemeSystem", "ThemeMoon", "ThemeSun" })
                        if ((((FrameworkElement)window.FindName(name)).Visibility == Visibility.Visible) != (name == icon))
                            throw new Exception("Wrong theme icon: " + theme);
                }
            }
            if (plan != PlanStore.Serialize(vm.Plan, includeSecrets: true))
                throw new Exception("Display preferences changed the installation plan.");
            Console.WriteLine("PASS language and theme menus, system mode, labels, icons and single selection.");
        }
        finally
        {
            menu.IsOpen = themes.IsOpen = false;
            UiTheme.Apply(originalTheme, save: false);
            UiText.SetLanguagePreference(preference, previous);
            DrainDispatcher();
        }
    }

    private static void CheckEditionBindings(MainWindow window)
    {
        var pages = (TabControl)window.FindName("Pages");
        var vm = (MainViewModel)window.DataContext;
        var combo = (ComboBox)window.FindName("SettingAnchor043");
        var preview = (TextBox)window.FindName("GenericInstallationKeyPreview");
        var plan = vm.Plan;
        var page = pages.SelectedItem;
        string previous = UiText.Language;
        void Verify(string? id)
        {
            DrainDispatcher();
            var input = (TextBox)combo.Template.FindName("SearchInput", combo);
            var row = id == null ? null : vm.Editions.Single(c => c.Id == id);
            string display = row == null ? "" : UiText.Translate(row.Label);
            string key = row == null ? "" : vm.Service.GenericInstallationKey(row.Id);
            if (!combo.IsVisible || !Equals(combo.SelectedValue, id) || !ReferenceEquals(combo.SelectedItem, row)
                || (row != null && string.IsNullOrWhiteSpace(display)) || input.Text != display || preview.Text != key)
                throw new Exception($"{UiText.Language}/{id}: SKU selection, closed search box and generic key disagree.");
        }
        try
        {
            vm.Plan = InstallPlan.New();
            pages.SelectedIndex = 2;
            Verify("pro");
            foreach (string code in UiText.Languages.Select(item => item.Code))
            {
                UiText.SetLanguage(code);
                Verify("pro");
            }
            vm.Plan.EditionMode = UiText.Source("text.5056d73b13ec");
            DrainDispatcher();
            vm.Plan.EditionMode = UiText.Source("text.cc706914a2ad");
            Verify("pro");
            combo.SetCurrentValue(Selector.SelectedItemProperty, ComboSearch.GetResults(combo)
                .Single(o => o.Item is GeneratorService.Choice { Id: "home" }).Item);
            Verify("home");
            if (vm.Plan.EditionId != "home") throw new Exception("SKU edit was not committed.");
            pages.SelectedIndex = 0;
            DrainDispatcher();
            var mixed = InstallPlan.New();
            mixed.EditionId = "Pro";
            vm.Plan = mixed;
            pages.SelectedIndex = 2;
            Verify("pro");
            if (vm.Plan.EditionId != "Pro") throw new Exception("Loading changed the original plan.");
            vm.Plan = InstallPlan.NewCustom();
            Verify(null);
            vm.Plan.EditionId = "enterprise";
            Verify("enterprise");
            vm.Plan.EditionId = "unknown";
            Verify(null);
            Console.WriteLine("PASS SKU display, search, key and plan binding across six languages.");
        }
        finally
        {
            vm.Plan = plan;
            pages.SelectedItem = page;
            UiText.SetLanguage(previous);
            DrainDispatcher();
        }
    }

    private static void CheckTimeZoneBindings(MainWindow window)
    {
        var pages = (TabControl)window.FindName("Pages");
        var viewModel = (MainViewModel)window.DataContext;
        var mode = (ComboBox)window.FindName("SettingAnchor021");
        var zone = (ComboBox)window.FindName("SettingAnchor022");
        var originalPlan = viewModel.Plan;
        var originalPage = pages.SelectedItem;
        string language = UiText.Language;
        string automatic = UiText.Source("text.499ff33c1078");
        string specified = UiText.Source("text.980f34c4425d");
        try
        {
            pages.SelectedItem = pages.Items.OfType<TabItem>()
                .Single(page => Equals(page.Header, UiText.Source("text.692873ddd8f4")));
            foreach (string culture in new[] { "en-US", "zh-CN", "id-ID" })
            {
                UiText.SetLanguage(culture);
                viewModel.Plan = InstallPlan.New();
                DrainDispatcher();
                if (!Equals(mode.SelectedValue, automatic) || zone.IsEnabled || zone.SelectedIndex != -1)
                    throw new Exception($"{culture}: new plans must show automatic time zone with no active selection.");
                mode.SetCurrentValue(Selector.SelectedValueProperty, specified);
                DrainDispatcher();
                if (!zone.IsEnabled || viewModel.Plan.TimeZoneMode != specified)
                    throw new Exception($"{culture}: choosing an explicit mode must enable the time zone picker.");
                zone.SetCurrentValue(Selector.SelectedValueProperty, "India Standard Time");
                UiText.SetLanguage(culture == "en-US" ? "zh-CN" : "en-US");
                DrainDispatcher();
                if (!Equals(mode.SelectedValue, specified) || !Equals(zone.SelectedValue, "India Standard Time") ||
                    viewModel.Plan.TimeZone != "India Standard Time")
                    throw new Exception($"{culture}: changing language must preserve an explicit time zone.");
            }
            Console.WriteLine("Time zone WPF bindings passed in the selected interface languages.");
        }
        finally
        {
            UiText.SetLanguage(language);
            viewModel.Plan = originalPlan;
            pages.SelectedItem = originalPage;
            DrainDispatcher();
        }
    }

    private static void CheckPackageAndScriptActions(MainWindow window)
    {
        var vm = (MainViewModel)window.DataContext;
        var pages = (TabControl)window.FindName("Pages");
        var original = (vm.Plan, pages.SelectedItem, window.Width, UiText.Language);
        void ShowPage(string key)
        {
            pages.SelectedItem = pages.Items.OfType<TabItem>().Single(t => Equals(t.Header, UiText.Source(key)));
            DrainDispatcher();
            window.UpdateLayout();
        }
        string CheckAction(string name, string titleKey, string captionKey)
        {
            var button = (Button)window.FindName(name);
            string context = $"{name}/{UiText.Language}/{window.Width}";
            if (!button.IsVisible || button.ContentTemplate == null || Math.Abs(button.ActualWidth - 36) > 1 ||
                button.ToolTip is not HelpTopic topic || UiText.Translate(topic.Title) != UiText.Get(titleKey) ||
                AutomationProperties.GetName(button) != UiText.Get(titleKey) ||
                button.Parent is not DockPanel row || row.Children[1] is not TextBlock caption ||
                caption.Text != UiText.Get(captionKey) || caption.TextWrapping != TextWrapping.Wrap)
                throw new Exception($"{context}: missing icon, localized action name, tooltip or caption.");
            Point edge = caption.TranslatePoint(new Point(caption.ActualWidth, caption.ActualHeight / 2), row);
            Point icon = button.TranslatePoint(new Point(0, button.ActualHeight / 2), row);
            if (caption.ActualWidth <= 0 || Math.Abs(icon.X - edge.X - 10) > 1.5 || Math.Abs(icon.Y - edge.Y) > 1.5 ||
                icon.X + button.ActualWidth > row.ActualWidth + 1.5)
                throw new Exception($"{context}: inline icon is not centered or does not fit.");
            return VisualDescendants<System.Windows.Shapes.Path>(button).FirstOrDefault()?.Data?.ToString()
                ?? throw new Exception($"{context}: a text button replaced the icon.");
        }
        try
        {
            vm.Plan = InstallPlan.New();
            vm.Plan.UseGeneratedPe = true;
            vm.Plan.PeApplyOfflinePackages = true;
            var selector = (ComboBox)window.FindName("ScriptTemplateSelector");
            var scriptPreview = (TextBox)window.FindName("ScriptTemplatePreview");
            var scriptList = (ListBox)window.FindName("ScriptList");
            var editor = (TextBox)window.FindName("ScriptExampleEditor");
            var templateButton = (Button)window.FindName("AddTemplateButton");
            var blankButton = (Button)window.FindName("AddBlankScriptButton");
            foreach (double width in new[] { window.MinWidth, original.Width })
            foreach (string code in UiText.BuiltInCodes)
            {
                window.Width = width;
                UiText.SetLanguage(code);
                ShowPage("text.32a2f4068ea1");
                foreach (bool enabled in new[] { false, true })
                {
                    vm.Plan.UseConfigurationSet = enabled;
                    DrainDispatcher();
                    CheckAction("OemReviewButton", "oemReview.open", enabled ? "oemReview.on" : "oemReview.off");
                    if (!((Button)window.FindName("OemReviewButton")).IsEnabled)
                        throw new Exception($"{code}: configuration set manager must be accessible in both states.");
                }
                string review = CheckAction("ReviewOfflinePackagesButton", "v158.packageReview.open", "v156.pePackages.files");
                ShowPage("text.2f8dd7280e0a");
                if (!scriptPreview.IsVisible || !scriptPreview.IsReadOnly || scriptPreview.IsUndoEnabled ||
                    AutomationProperties.GetName(scriptPreview) != UiText.Get("v169.script.preview") ||
                    scriptPreview.TranslatePoint(new Point(), selector).Y < selector.ActualHeight ||
                    editor.TranslatePoint(new Point(), scriptList).Y - scriptList.ActualHeight is < 0 or > 110 ||
                    editor.TranslatePoint(new Point(0, editor.ActualHeight), (TextBox)window.FindName("ScriptNameEditor")).Y > 0)
                    throw new Exception($"{code}/{width}: template preview and list editor must follow their respective selectors.");
                string pencil = CheckAction("AddBlankScriptButton", "text.19b1169c38e9", "text.19b1169c38e9");
                if (selector.Parent is not Grid grid || grid != templateButton.Parent ||
                    !((Border)window.FindName("ScriptTemplateCard")).IsAncestorOf(grid) ||
                    !((Border)window.FindName("BlankScriptCard")).IsAncestorOf(blankButton) ||
                    ((Border)window.FindName("ScriptListCard")).IsAncestorOf(blankButton) ||
                    !templateButton.IsVisible || Math.Abs(templateButton.ActualWidth - 36) > 1 ||
                    templateButton.ToolTip is not HelpTopic help || UiText.Translate(help.Title) != UiText.Get("text.ad426ab3cd79") ||
                    AutomationProperties.GetName(templateButton) != UiText.Get("text.ad426ab3cd79") ||
                    VisualDescendants<System.Windows.Shapes.Path>(templateButton).FirstOrDefault()?.Data is not { } icon ||
                    icon.ToString() == pencil)
                    throw new Exception($"{code}/{width}: separate the template and blank script actions and their icons.");
                Point edge = selector.TranslatePoint(new Point(selector.ActualWidth, selector.ActualHeight / 2), grid);
                Point start = templateButton.TranslatePoint(new Point(0, templateButton.ActualHeight / 2), grid);
                if (selector.ActualWidth <= 0 || Math.Abs(start.X - edge.X - 10) > 1.5 ||
                    Math.Abs(start.Y - edge.Y) > 1.5 || Math.Abs(start.X + templateButton.ActualWidth - grid.ActualWidth) > 1.5)
                    throw new Exception($"{code}/{width}: template picker and add icon must share one row with a 10 DIP gap.");
                string directory = CheckAction("DirectoryExampleButton", "text.ea75a2df9f71", "v169.script.directory");
                string network = CheckAction("NetworkExampleButton", "text.fafc01bcbd67", "v169.script.network");
                var warning = (TextBlock)window.FindName("ScriptCredentialsWarning");
                if (new[] { review, directory, network }.Distinct().Count() != 3 || warning.Margin.Left != 0 ||
                    warning.Text != UiText.Get("text.3cb88008e742") || warning.Text.TrimStart() != warning.Text)
                    throw new Exception($"{code}: actions need separate icons and a flush-left script warning.");
            }
            foreach (var (name, phase, type, content) in new[] {
                ("DirectoryExampleButton", "System", "Cmd", CustomScripts.DirectoryExample),
                ("NetworkExampleButton", "FirstLogon", "Ps1", CustomScripts.NetworkExample) })
            {
                int before = vm.Plan.Scripts.Count;
                ((Button)window.FindName(name)).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                DrainDispatcher();
                if (vm.Plan.Scripts.Count != before + 1 || vm.SelectedScript is not { Enabled: false } sample ||
                    sample.Phase != phase || sample.Type != type || sample.Content != content)
                    throw new Exception($"{name}: expected one new disabled script of the correct type.");
            }
            var choice = vm.ScriptTemplateChoices.Single(t => t.Id == "autorun");
            int count = vm.Plan.Scripts.Count;
            string existing = editor.Text;
            static string Normalize(string text) => text.Replace("\r\n", "\n");
            foreach (var template in vm.ScriptTemplateChoices)
            {
                selector.SetCurrentValue(Selector.SelectedItemProperty, template);
                DrainDispatcher();
                if (Normalize(scriptPreview.Text) != Normalize(template.Content) || editor.Text != existing ||
                    vm.Plan.Scripts.Count != count || scriptPreview.VerticalOffset > 1)
                    throw new Exception($"Preview must show the original script from the top without editing the list: {template.Id}");
            }
            selector.SetCurrentValue(Selector.SelectedItemProperty, choice);
            DrainDispatcher();
            if (vm.SelectedScriptTemplate != choice || vm.Plan.Scripts.Count != count)
                throw new Exception("Selecting a template must only update the preview.");
            templateButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            DrainDispatcher();
            if (vm.Plan.Scripts.Count != count + 1 || vm.SelectedScript is not { Enabled: false } added ||
                added.Content != choice.Content || editor.Text.Replace("\r\n", "\n") != choice.Content.Replace("\r\n", "\n"))
                throw new Exception("The template icon must select and display the pre-filled disabled entry.");
            added.Content = "Write-Output 'edited copy'";
            DrainDispatcher();
            if (Normalize(scriptPreview.Text) != Normalize(choice.Content) || editor.Text != added.Content)
                throw new Exception("Edits to a template copy must not appear in the source preview.");
            added.Content = choice.Content;
            DrainDispatcher();
            blankButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            DrainDispatcher();
            if (vm.Plan.Scripts.Count != count + 2 || vm.SelectedScript is not { Enabled: true, Content: "" } ||
                editor.Text.Length != 0 || added.Content != choice.Content || added.Enabled)
                throw new Exception("The pencil must open an empty editor and preserve the template entry.");
            Console.WriteLine("PASS package review and script entry layouts at both widths in all six languages, plus script actions.");
        }
        finally
        {
            window.Width = original.Width;
            vm.Plan = original.Plan;
            pages.SelectedItem = original.SelectedItem;
            UiText.SetLanguage(original.Language);
            DrainDispatcher();
        }
    }

    private static void CheckInlineImageActions(MainWindow window)
    {
        var vm = (MainViewModel)window.DataContext;
        var pages = (TabControl)window.FindName("Pages");
        var page = pages.SelectedItem;
        var savedPlan = vm.Plan;
        var language = UiText.Language;
        double width = window.Width;
        try
        {
            vm.Plan = InstallPlan.New();
            pages.SelectedItem = pages.Items.OfType<TabItem>()
                .Single(p => Equals(p.Header, UiText.Source("text.3d42fd8cced1")));
            var rowStyle = (Style)window.FindResource("InlineActionRow");
            foreach (double size in new[] { window.MinWidth, width })
            foreach (string code in UiText.Languages.Select(item => item.Code))
            foreach (bool script in new[] { false, true })
            {
                window.Width = size;
                UiText.SetLanguage(code);
                vm.Plan.WallpaperMode = script ? WallpaperSettings.Script : WallpaperSettings.Default;
                vm.Plan.LockScreenMode = script ? ImageBackgroundSettings.LockScript : ImageBackgroundSettings.LockDefault;
                DrainDispatcher();
                window.UpdateLayout();
                var rows = VisualDescendants<DockPanel>(window)
                    .Where(r => r.IsVisible && r.Style == rowStyle).ToArray();
                foreach (string target in new[] { "wallpaper", "lockscreen" })
                {
                    var actions = rows.Where(r => r.Children[0] is Button b && Equals(b.Tag, target)).ToArray();
                    if (actions.Length != (script ? 2 : 1))
                        throw new Exception($"{target}/{code}: expected one image action and a script example only in script mode.");
                    foreach (var row in actions)
                    {
                        var caption = (TextBlock)row.Children[1];
                        var action = (Button)row.Children[0];
                        Point right = caption.TranslatePoint(new Point(caption.ActualWidth, caption.ActualHeight / 2), row);
                        Point left = action.TranslatePoint(new Point(0, action.ActualHeight / 2), row);
                        if (string.IsNullOrWhiteSpace(caption.Text) || caption.ActualWidth <= 0 ||
                            caption.TextWrapping != TextWrapping.Wrap || action.ActualWidth < 35 || action.ToolTip == null ||
                            Math.Abs(left.Y - right.Y) > 1.5 || Math.Abs(left.X - right.X - 10) > 1.5 ||
                            left.X + action.ActualWidth > row.ActualWidth + 1.5)
                            throw new Exception($"{target}/{code}/{size}: inline control overlaps, overflows or is not centered.");
                    }
                }
            }
            Console.WriteLine("PASS image actions aligned at both window widths across all six UI languages.");
        }
        finally
        {
            window.Width = width;
            vm.Plan = savedPlan;
            pages.SelectedItem = page;
            UiText.SetLanguage(language);
            DrainDispatcher();
        }
    }

    private static void CheckInitialVolume(MainWindow window)
    {
        var pages = (TabControl)window.FindName("Pages");
        var vm = (MainViewModel)window.DataContext;
        var slider = (Slider)window.FindName("InitialVolumeSlider");
        var editor = (TextBox)window.FindName("InitialVolumeEditor");
        var originalPage = pages.SelectedItem;
        var originalPlan = vm.Plan;
        string originalTheme = UiTheme.Current;
        void CheckValue(int value)
        {
            DrainDispatcher();
            if (slider.Value != value || vm.Plan.InitialVolume != value ||
                editor.Text != value.ToString(CultureInfo.InvariantCulture) || Validation.GetHasError(editor))
                throw new Exception($"{UiTheme.Current}: volume slider, plan and editor must agree at {value}%.");
        }
        try
        {
            pages.SelectedItem = window.FindName("OobePage");
            vm.Plan = InstallPlan.New();
            DrainDispatcher();
            if (slider.IsEnabled || editor.IsEnabled)
                throw new Exception("Volume controls must remain disabled until requested.");
            vm.Plan.SetInitialVolume = true;
            foreach (string theme in new[] { "Light", "Dark" })
            {
                UiTheme.Apply(theme, save: false);
                DrainDispatcher();
                if (!slider.IsEnabled || !editor.IsEnabled || slider.Orientation != Orientation.Horizontal ||
                    slider.Minimum != 0 || slider.Maximum != 100 || !slider.IsSnapToTickEnabled || slider.TickFrequency != 1)
                    throw new Exception($"{theme}: expected an enabled horizontal volume slider in whole percent steps.");
                slider.SetCurrentValue(RangeBase.ValueProperty, 0d);
                CheckValue(0);
                editor.SetCurrentValue(TextBox.TextProperty, "57");
                CheckValue(57);
                window.UpdateLayout();
                if (slider.Template.FindName("PART_Track", slider) is not Track track ||
                    track.Thumb is not Thumb thumb ||
                    !VisualDescendants<System.Windows.Shapes.Ellipse>(thumb).Any(e =>
                        e.ActualWidth > 0 && Math.Abs(e.ActualWidth - e.ActualHeight) < 1) ||
                    track.DecreaseRepeatButton is not RepeatButton lower || track.IncreaseRepeatButton is not RepeatButton upper ||
                    !VisualDescendants<Border>(lower).Any(b => b.CornerRadius.TopLeft > 0) ||
                    !VisualDescendants<Border>(upper).Any(b => b.CornerRadius.TopRight > 0))
                    throw new Exception($"{theme}: the volume slider must have a circular thumb and a rounded rail.");
                vm.Plan.InitialVolume = 100;
                CheckValue(100);
            }
            Console.WriteLine("PASS rounded volume slider and synchronized input at 0%, 57% and 100% in both themes.");
        }
        finally
        {
            UiTheme.Apply(originalTheme, save: false);
            vm.Plan = originalPlan;
            pages.SelectedItem = originalPage;
            DrainDispatcher();
        }
    }

    private static void CheckAdvancedXmlFormThemes(MainWindow window)
    {
        var pages = (TabControl)window.FindName("Pages");
        object selectedPage = pages.SelectedItem;
        string language = UiText.Language;
        string themeBeforeTest = UiTheme.Current;
        var section = (StackPanel)window.FindName("AdditionalXmlSection");
        var card = (Border)section.Parent;
        var offlinePaths = (TextBox)window.FindName("OfflineDriverPaths");
        var offlineLabel = (Label)window.FindName("OfflineDriverPathsLabel");
        var offlineAdd = (Button)window.FindName("AddOfflineDriverButton");
        var xmlEntries = (ListBox)window.FindName("AdditionalXmlEntries");
        var forms = new[]
        {
            (Form: (Expander)window.FindName("OemSupportForm"), HeaderKey: "xml.oem.form", HelpKey: "xml.oem.help"),
            (Form: (Expander)window.FindName("OfflineDriverForm"), HeaderKey: "xml.offlineDrivers.form", HelpKey: "xml.offlineDrivers.help")
        };
        try
        {
            pages.SelectedItem = pages.Items.OfType<TabItem>()
                .Single(page => Equals(page.Header, UiText.Source("text.2f8dd7280e0a")));
            foreach (string culture in new[] { "zh-CN", "en-US" })
            {
                UiText.SetLanguage(culture);
                foreach (string theme in new[] { "Dark", "Light", "Dark" })
                {
                    UiTheme.Apply(theme, save: false);
                    Color expectedText = theme == "Dark" ? Colors.White : Colors.Black;
                    foreach (var (form, headerKey, helpKey) in forms)
                    foreach (bool expanded in new[] { false, true })
                    {
                        string context = $"{culture}/{theme}/{form.Name}/{(expanded ? "expanded" : "collapsed")}";
                        form.IsExpanded = expanded;
                        DrainDispatcher();
                        window.UpdateLayout();
                        var toggle = VisualDescendants<ToggleButton>(form).FirstOrDefault();
                        var body = (StackPanel)form.Content;
                        if (toggle is null || !toggle.Focusable || !toggle.IsEnabled || toggle.IsChecked != expanded || body.IsVisible != expanded)
                            throw new Exception($"{context}: the header toggle and form content must follow the expansion state.");

                        CheckThemeText(toggle, UiText.Get(headerKey), card.Background, expectedText, context);
                        if (!expanded) continue;

                        CheckThemeText(body, UiText.Get(helpKey), card.Background, expectedText, context);
                        foreach (var label in VisualDescendants<Label>(body))
                            CheckThemeText(label, (string)label.Content, card.Background, expectedText, context);
                        foreach (var input in body.Children.OfType<TextBox>())
                            CheckTextContrast(input.Foreground, input.Background, $"{context}/{input.Name}");
                        if (form.Name == "OfflineDriverForm")
                        {
                            Point inputLeft = offlinePaths.TranslatePoint(new Point(0, 0), section);
                            Point listLeft = xmlEntries.TranslatePoint(new Point(0, 0), section);
                            if (Math.Abs(inputLeft.X - listLeft.X) > 1 || Math.Abs(offlinePaths.ActualWidth - xmlEntries.ActualWidth) > 1)
                                throw new Exception($"{context}: the driver paths editor and XML list must align.");
                            Point labelCenter = offlineLabel.TranslatePoint(new Point(0, offlineLabel.ActualHeight / 2), section);
                            Point actionCenter = offlineAdd.TranslatePoint(new Point(offlineAdd.ActualWidth, offlineAdd.ActualHeight / 2), section);
                            if (Math.Abs(labelCenter.Y - actionCenter.Y) > 1 || Math.Abs(actionCenter.X - inputLeft.X - offlinePaths.ActualWidth) > 1)
                                throw new Exception($"{context}: the add button must share the label row and align to the editor's right edge.");
                        }
                    }
                }
            }
            Console.WriteLine("PASS advanced XML form text contrast, expansion and driver layout in both languages and themes.");
        }
        finally
        {
            foreach (var (form, _, _) in forms) form.IsExpanded = false;
            pages.SelectedItem = selectedPage;
            UiText.SetLanguage(language);
            UiTheme.Apply(themeBeforeTest, save: false);
        }
    }

    private static void CheckThemeText(DependencyObject root, string expected, Brush background, Color expectedColor, string context)
    {
        var text = VisualDescendants<TextBlock>(root).FirstOrDefault(item => item.IsVisible && item.Text == expected);
        if (text?.Foreground is not SolidColorBrush foreground || foreground.Color != expectedColor)
            throw new Exception($"{context}: '{expected}' must render with the current theme text color {expectedColor}.");
        CheckTextContrast(foreground, background, $"{context}/{expected}");
    }

    private static void CheckTextContrast(Brush foreground, Brush background, string context)
    {
        if (foreground is not SolidColorBrush text || background is not SolidColorBrush surface)
            throw new Exception($"{context}: text contrast requires solid foreground and background colors.");

        static double Luminance(Color color) => 0.2126 * color.ScR + 0.7152 * color.ScG + 0.0722 * color.ScB;
        double first = Luminance(text.Color);
        double second = Luminance(surface.Color);
        double contrast = (Math.Max(first, second) + 0.05) / (Math.Min(first, second) + 0.05);
        if (contrast < 4.5)
            throw new Exception($"{context}: text contrast is {contrast:F2}:1, expected at least 4.5:1.");
    }

    private static IEnumerable<T> VisualDescendants<T>(DependencyObject root) where T : DependencyObject
    {
        for (int index = 0; index < VisualTreeHelper.GetChildrenCount(root); index++)
        {
            var child = VisualTreeHelper.GetChild(root, index);
            if (child is T match) yield return match;
            foreach (var descendant in VisualDescendants<T>(child)) yield return descendant;
        }
    }

    private static void CheckSetupLogTheme(MainWindow owner)
    {
        string language = UiText.Language;
        string themeBeforeTest = UiTheme.Current;
        var pages = (TabControl)owner.FindName("Pages");
        var selectedPage = pages.SelectedItem;
        var log = new SetupLogWindow { Owner = owner };
        log.Width = log.MinWidth;
        try
        {
            pages.SelectedItem = pages.Items.OfType<TabItem>()
                .Single(page => Equals(page.Header, UiText.Source("text.3228ab6ef3f1")));
            log.Show();
            var heading = (TextBlock)owner.FindName("SetupLogsHeading");
            var description = (TextBlock)owner.FindName("SetupLogsDescription");
            var logButton = (Button)owner.FindName("SetupLogsButton");
            var form = (Expander)log.FindName("SetupCopyLogsForm");
            var answer = (TextBox)log.FindName("SetupAnswerPath");
            var destination = (TextBox)log.FindName("SetupLogDestination");
            var command = (TextBox)log.FindName("SetupLogCommand");
            var commandStatus = (TextBlock)log.FindName("SetupLogCommandStatus");
            var filterLabel = (Label)log.FindName("LogFilterLabel");
            var errorsOnly = (CheckBox)log.FindName("ErrorsOnly");
            if (errorsOnly.IsEnabled || errorsOnly.IsChecked == true)
                throw new Exception("Log filtering requires an open file.");
            var logFilter = (TextBox)log.FindName("LogFilter");
            var openButton = (Button)log.FindName("OpenButton");
            var reloadButton = (Button)log.FindName("ReloadButton");
            var logName = (TextBlock)log.FindName("LogName");
            var stale = (TextBlock)log.FindName("StaleNotice");
            var logText = (TextBox)log.FindName("LogText");
            var status = (TextBlock)log.FindName("LogStatus");
            var intro = (TextBlock)owner.FindName("ExportIntro");
            var warning = (TextBlock)owner.FindName("ExportImportWarning");
            foreach (string culture in UiText.BuiltInCodes)
            {
                UiText.SetLanguage(culture);
                foreach (string theme in new[] { "Dark", "Light", "Dark" })
                {
                    UiTheme.Apply(theme, save: false);
                    DrainDispatcher();
                    log.UpdateLayout();
                    string context = $"{culture}/{theme}/SetupLogWindow";
                    if (stale.Visibility != Visibility.Collapsed || stale.Text != UiText.Get("v167.staleLog"))
                        throw new Exception(context + ": the initial preview must not display a read failure.");
                    CheckDialogTheme(log, context);
                    owner.UpdateLayout();
                    if (!heading.IsVisible || heading.Text != UiText.Get("setupLogs.section") || heading.FontSize < 16
                        || !logButton.IsVisible || !description.IsVisible || description.Text != UiText.Get("setupLogs.description")
                        || description.TextWrapping != TextWrapping.Wrap || description.ActualWidth <= 0
                        || heading.TranslatePoint(new Point(0, heading.ActualHeight), owner).Y > logButton.TranslatePoint(new Point(), owner).Y)
                        throw new Exception($"{context}: log inspection needs a visible heading and a persistent description beside the button.");
                    var card = (Brush)owner.FindResource("CardBrush");
                    CheckTextContrast(heading.Foreground, card, $"{context}/section");
                    CheckTextContrast(description.Foreground, card, $"{context}/description");
                    foreach (bool expanded in new[] { false, true })
                    {
                        form.IsExpanded = expanded;
                        DrainDispatcher();
                        log.UpdateLayout();
                        var header = VisualDescendants<ToggleButton>(form).First();
                        CheckThemeText(header, UiText.Get("setupCopyLogs.title"), log.Background,
                            ((SolidColorBrush)log.FindResource("ExpanderTextBrush")).Color, context);
                        if (expanded)
                            CheckThemeText(form, UiText.Get("setupCopyLogs.help"), log.Background,
                                ((SolidColorBrush)log.Foreground).Color, context);
                    }
                    var converter = new ActionIconConverter();
                    var folder = converter.Convert(UiText.Source("plan.open"), typeof(Geometry), null!, CultureInfo.InvariantCulture);
                    var icon = VisualDescendants<System.Windows.Shapes.Path>(openButton).FirstOrDefault();
                    if (icon?.Data is null || icon.Data.ToString() != folder.ToString()
                        || VisualDescendants<Button>(form).Any(button => Equals(button.Content, UiText.Source("setupCopyLogs.copy"))))
                        throw new Exception($"{context}: use the open-folder icon and no separate command copy button.");

                    answer.Text = @"E:\My Config\Answer.xml";
                    destination.Text = @"D:\Setup Logs";
                    if (!command.IsVisible || !command.IsReadOnly || command.IsUndoEnabled
                        || command.Text != SetupFailureLogs.BuildCommand(answer.Text, destination.Text)
                        || command.ContextMenu?.Items[0] is not MenuItem copy || !Equals(copy.Header, UiText.Get("setupCopyLogs.copy")))
                        throw new Exception($"{context}: valid paths must preview the full command with a localized copy action.");
                    destination.Text = @"X:\Logs";
                    if (command.IsVisible || command.Text.Length != 0 || commandStatus.Text != UiText.Get("setupCopyLogs.destinationError"))
                        throw new Exception($"{context}: reject invalid paths without leaving an old command.");
                    destination.Text = @"D:\Logs";
                    if (!command.IsVisible || commandStatus.Text.Length != 0 || command.Text != SetupFailureLogs.BuildCommand(answer.Text, destination.Text))
                        throw new Exception($"{context}: the preview must recover after correcting a path.");
                    answer.Clear();
                    if (command.Text.Length != 0 || command.IsVisible || commandStatus.Text.Length != 0)
                        throw new Exception($"{context}: incomplete paths must clear the preview and feedback.");
                    destination.Clear();
                    CheckThemeText(filterLabel, UiText.Get("setupLogs.filter"), log.Background,
                        ((SolidColorBrush)log.Foreground).Color, context);
                    CheckTextContrast(status.Foreground, log.Background, $"{context}/footer");
                    CheckTextContrast(logText.Foreground, logText.Background, $"{context}/contents");
                    if (!logText.IsReadOnly || logFilter.IsEnabled || reloadButton.IsEnabled || !ReferenceEquals(filterLabel.Target, logFilter))
                        throw new Exception($"{context}: preview and keyword filtering must retain their initial state.");
                    var label = filterLabel.TranslatePoint(new Point(filterLabel.ActualWidth, filterLabel.ActualHeight / 2), log);
                    var filter = logFilter.TranslatePoint(new Point(0, logFilter.ActualHeight / 2), log);
                    var reload = reloadButton.TranslatePoint(new Point(0, reloadButton.ActualHeight / 2), log);
                    var open = openButton.TranslatePoint(new Point(0, openButton.ActualHeight / 2), log);
                    if (logFilter.ActualWidth <= 0 || openButton.ActualWidth <= 0 || reloadButton.ActualWidth <= 0
                        || label.X > filter.X + 1 || filter.X + logFilter.ActualWidth > reload.X
                        || reload.X + reloadButton.ActualWidth > open.X || Math.Abs(label.Y - filter.Y) > 1
                        || Math.Abs(filter.Y - reload.Y) > 1 || Math.Abs(filter.Y - open.Y) > 1
                        || logName.Visibility != Visibility.Collapsed)
                        throw new Exception($"{context}: the filter and log actions must share the top row, with Open on the right.");
                    foreach (var paragraph in new[] { intro, warning, status })
                        if (string.IsNullOrEmpty(paragraph.Text) || char.IsWhiteSpace(paragraph.Text[0])
                            || paragraph.TextAlignment != TextAlignment.Left)
                            throw new Exception($"{context}/{paragraph.Name}: the explanation must be left aligned without a first-line indent.");
                }
            }
            if (VisualDescendants<Button>(log).Any(button => button.IsCancel)
                || !log.InputBindings.OfType<KeyBinding>().Any(binding => binding.Key == Key.Escape && binding.Command == ApplicationCommands.Close))
                throw new Exception("The setup log dialog must retain Escape without a second close button.");
            ApplicationCommands.Close.Execute(null, log);
            if (log.IsVisible)
                throw new Exception("The setup log dialog's Escape command must close the window.");
            Console.WriteLine("PASS Windows Setup log dialog layout, themes, Escape, and unindented export instructions.");
        }
        finally
        {
            if (log.IsVisible) log.Close();
            pages.SelectedItem = selectedPage;
            UiText.SetLanguage(language);
            UiTheme.Apply(themeBeforeTest, save: false);
        }
    }

    private static void CheckDialogTheme(Window dialog, string context)
    {
        Color expectedBackground = ((SolidColorBrush)dialog.FindResource("CanvasBrush")).Color;
        Color expectedText = ((SolidColorBrush)dialog.FindResource("ForegroundBrush")).Color;
        if (dialog.Background is not SolidColorBrush background || background.Color != expectedBackground
            || dialog.Foreground is not SolidColorBrush foreground || foreground.Color != expectedText)
            throw new Exception($"{context}: the entire dialog must use the active theme colors.");
        CheckTextContrast(foreground, background, context);
    }

    private static void CheckDialogTextButton(Button button, string caption, string context)
    {
        if (!button.IsVisible || !Equals(button.Content, caption) || button.ActualWidth < 94)
            throw new Exception($"{context}: the full '{caption}' button caption must fit in the dialog.");
        CheckTextContrast(button.Foreground, button.Background, $"{context}/{caption}");
    }

    private static void CheckDeploymentReviewWindows(MainWindow owner)
    {
        var vm = (MainViewModel)owner.DataContext;
        var plan = vm.Plan;
        string before = PlanStore.Serialize(plan, includeSecrets: true);
        string language = UiText.Language;
        if (!plan.UseAppLocker && !((Button)owner.FindName("AppLockerEventsButton")).IsEnabled)
            throw new Exception("Event review must be available without enabling AppLocker in the plan.");
        try
        {
            foreach (string culture in new[] { "zh-CN", "en-US" })
            foreach (string theme in new[] { "Light", "Dark" })
            foreach (var kind in Enum.GetValues<DeploymentReviewKind>())
            {
                UiText.SetLanguage(culture);
                UiTheme.Apply(theme, save: false);
                DrainDispatcher();
                // Preview text is localized. Compare it within the same language and theme.
                string preview = vm.Preview;
                var review = new DeploymentReviewWindow(kind, plan) { Owner = owner };
                try
                {
                    review.Show();
                    DrainDispatcher();
                    string context = $"{culture}/{theme}/{kind}";
                    CheckDialogTheme(review, context);
                    var text = (TextBox)review.FindName("ReportText");
                    var open = (Button)review.FindName("OpenButton");
                    string prefix = kind switch
                    {
                        DeploymentReviewKind.ConfigurationSet => "oemReview",
                        DeploymentReviewKind.AppLockerEvents => "eventReview",
                        DeploymentReviewKind.OfflinePackages => "v158.packageReview",
                        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "Unexpected deployment review kind.")
                    };
                    CheckDialogTextButton(open, UiText.Get(prefix + ".choose"), context);
                    var change = (Button)review.FindName("ChangeConfigurationSet");
                    if (change.IsVisible != (kind == DeploymentReviewKind.ConfigurationSet) || review.RequestedConfigurationSet != null)
                        throw new Exception($"{context}: only a configuration-set review may offer an explicit change.");
                    if (kind == DeploymentReviewKind.ConfigurationSet)
                        CheckDialogTextButton(change, UiText.Get(plan.UseConfigurationSet ? "oemReview.disable" : "oemReview.enable"), context);
                    if (review.Title != UiText.Get(prefix + ".title") || !Equals(open.Content, UiText.Get(prefix + ".choose")) ||
                        !text.IsReadOnly || text.FontSize != 16 || text.Background is not SolidColorBrush brush ||
                        brush.Color != ((SolidColorBrush)Application.Current.FindResource("InputBrush")).Color)
                        throw new Exception($"{culture}/{theme}/{kind}: review window localization, readability, or theme mismatch.");
                    string scope = ((TextBlock)review.FindName("ScopeText")).Text;
                    string expectedScope = UiText.Get(prefix + ".hint");
                    if (kind == DeploymentReviewKind.ConfigurationSet)
                        expectedScope += "\n" + UiText.Translate(ConfigurationSetReview.PlanScope(plan));
                    if (scope != expectedScope)
                        throw new Exception($"{culture}/{theme}/{kind}: unexpected plan scope.");
                    if (review.FindName("CloseButton") is not null || !review.InputBindings.OfType<KeyBinding>()
                        .Any(binding => binding.Key == Key.Escape && binding.Command == ApplicationCommands.Close))
                        throw new Exception($"{context}: review must offer Escape without a duplicate close button.");
                }
                finally { review.Close(); }
                DrainDispatcher();
                if (!ReferenceEquals(vm.Plan, plan) || PlanStore.Serialize(plan, includeSecrets: true) != before)
                    throw new Exception($"{culture}/{theme}/{kind}: Opening and closing a review window must preserve the plan.");
                if (vm.Preview != preview)
                    throw new Exception($"{culture}/{theme}/{kind}: Opening and closing a review window must preserve the preview.");
            }
            foreach (bool enabled in new[] { false, true })
            foreach (bool confirm in new[] { false, true })
            {
                var fixture = new InstallPlan { UseConfigurationSet = enabled };
                var dialog = new DeploymentReviewWindow(DeploymentReviewKind.ConfigurationSet, fixture) { Owner = owner };
                dialog.ContentRendered += (_, _) =>
                {
                    if (confirm) ((Button)dialog.FindName("ChangeConfigurationSet")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    if (dialog.IsVisible) dialog.Close();
                };
                bool accepted = dialog.ShowDialog() == true;
                if (accepted != confirm || dialog.RequestedConfigurationSet != (confirm ? !enabled : (bool?)null) ||
                    fixture.UseConfigurationSet != enabled)
                    throw new Exception("The dialog must only return an explicit configuration change without mutating the plan.");
            }
            Console.WriteLine("PASS deployment review localization, themes, read-only preview and explicit configuration changes.");
        }
        finally { UiText.SetLanguage(language); }
    }

    private static void CheckAboutWindowLayout(MainWindow owner)
    {
        string previousLanguage = UiText.Language;
        try
        {
            foreach (string culture in new[] { "zh-CN", "en-US" })
            {
                UiText.SetLanguage(culture);
                var about = new AboutWindow { Owner = owner };
                try
                {
                    about.Show();
                    DrainDispatcher();
                    var scroll = (ScrollViewer)about.FindName("AboutScroll");
                    var content = (StackPanel)about.FindName("AboutContent");
                    double requiredHeight = about.ActualHeight + scroll.ScrollableHeight;
                    if (scroll.ScrollableHeight > 1 && requiredHeight + 1 < SystemParameters.WorkArea.Height - 24)
                        throw new Exception($"{culture}: the About window should fit the content when there is space.");
                    var introduction = (TextBlock)content.Children[1];
                    if (culture == "zh-CN" && about.ActualWidth >= 940 && introduction.ActualHeight > 3 * introduction.LineHeight + 1)
                        throw new Exception("The Chinese introduction must fit without wrapping its opening sentence.");

                    about.Width = about.MinWidth;
                    about.Height = about.MinHeight;
                    DrainDispatcher();
                    if (scroll.ScrollableHeight <= 0)
                        throw new Exception($"{culture}: About text must remain scrollable in the compact window.");
                    foreach (var block in content.Children.OfType<FrameworkElement>().Skip(1))
                    {
                        double top = block.TranslatePoint(new Point(), scroll).Y;
                        if (top < scroll.ViewportHeight && top + block.ActualHeight > scroll.ViewportHeight &&
                            block.Opacity != 0)
                            throw new Exception($"{culture}: the opening viewport shows a clipped About block.");
                    }
                    scroll.ScrollToBottom();
                    DrainDispatcher();
                    var footer = (FrameworkElement)content.Children[^1];
                    if (footer.Opacity != 1 || footer.TranslatePoint(new Point(), scroll).Y + footer.ActualHeight > scroll.ViewportHeight + 1)
                        throw new Exception($"{culture}: the full About footer must be readable when scrolled.");
                }
                finally { about.Close(); }
            }
        }
        finally { UiText.SetLanguage(previousLanguage); }
        Console.WriteLine("PASS About window sizing and scroll fallback in both languages.");
    }

    [DllImport("user32.dll", EntryPoint = "SendMessageW", ExactSpelling = true)]
    private static extern IntPtr IconMessage(IntPtr hwnd, uint message, IntPtr size, IntPtr value);

    private static void CheckStartupIcons(MainWindow window)
    {
        const uint getIcon = 0x007F, setIcon = 0x0080;
        var initialIcon = window.Icon;
        bool cleared = false;
        void RemoveStartupIcons(object sender, RoutedEventArgs args)
        {
            window.Loaded -= RemoveStartupIcons;
            var hwnd = new WindowInteropHelper(window).Handle;
            if (hwnd == IntPtr.Zero) throw new Exception("Missing test window handle.");
            // Simulate a window whose initial native icon association was lost.
            // WPF owns the previous handles. Do not release them here.
            IconMessage(hwnd, setIcon, 0, 0);
            IconMessage(hwnd, setIcon, 1, 0);
            cleared = true;
        }
        window.Loaded += RemoveStartupIcons;
        window.Show();
        DrainDispatcher();
        var handle = new WindowInteropHelper(window).Handle;
        if (!cleared || !window.ShowInTaskbar || initialIcon == null || ReferenceEquals(initialIcon, window.Icon) ||
            window.Icon is not System.Windows.Media.Imaging.BitmapFrame frame || frame.PixelWidth < 32 ||
            IconMessage(handle, getIcon, 0, 0) == IntPtr.Zero || IconMessage(handle, getIcon, 1, 0) == IntPtr.Zero)
            throw new Exception("Main window must restore the small and large native icons after startup.");
        Console.WriteLine("PASS main window startup icon recovery.");
    }

    private static void CheckSidebarLayout(MainWindow window)
    {
        var pages = (TabControl)window.FindName("Pages");
        var viewModel = (MainViewModel)window.DataContext;
        object selectedPage = pages.SelectedItem;
        CheckStartupIcons(window);
        window.UpdateLayout();
        string savedPlan = PlanStore.Serialize(viewModel.Plan, includeSecrets: true);
        var pane = (Border)pages.Template.FindName("NavigationPane", pages);
        var toggle = (Button)pages.Template.FindName("SidebarToggleButton", pages);
        var edge = (Button)pages.Template.FindName("SidebarRevealEdge", pages);
        var scroll = (ScrollViewer)pages.Template.FindName("SidebarScroll", pages);
        var github = (Button)pages.Template.FindName("SidebarGitHubButton", pages);
        var githubIcon = (Viewbox)pages.Template.FindName("SidebarGitHubIcon", pages);
        var githubLabel = (TextBlock)pages.Template.FindName("SidebarGitHubLabel", pages);
        var githubArrow = (FrameworkElement)pages.Template.FindName("SidebarGitHubArrow", pages);
        var sidebarScrollBar = (ScrollBar)scroll.Template.FindName("PART_VerticalScrollBar", scroll);
        var content = (ContentPresenter)pages.Template.FindName("PART_SelectedContentHost", pages);
        var tabs = pages.Items.OfType<TabItem>().ToArray();
        if (tabs.Length != 15 || tabs.Select(tab => tab.Tag).OfType<Geometry>().Distinct().Count() != tabs.Length)
            throw new Exception("Each navigation page must have its own vector icon.");
        var icons = tabs.Select(tab =>
        {
            tab.ApplyTemplate();
            return (Viewbox)tab.Template.FindName("NavigationIcon", tab);
        }).ToArray();
        void CheckHeaders(bool compact)
        {
            if (sidebarScrollBar.IsVisible != (scroll.ScrollableHeight > 0) ||
                (window.ActualHeight >= 829 && sidebarScrollBar.IsVisible))
                throw new Exception($"The navigation scrollbar must appear only when the categories overflow, compact={compact}.");
            if (!sidebarScrollBar.IsVisible)
            {
                double lastCategoryBottom = tabs[^1].TranslatePoint(new Point(0, tabs[^1].ActualHeight), pane).Y;
                double footerTop = scroll.TranslatePoint(new Point(0, scroll.ActualHeight), pane).Y;
                if (footerTop - lastCategoryBottom > 8)
                    throw new Exception($"The GitHub footer must follow the last category without an empty row, compact={compact}.");
            }

            var textVisibility = compact ? Visibility.Collapsed : Visibility.Visible;
            if (!github.IsVisible || !github.Focusable || !github.IsDescendantOf(pane) || github.IsDescendantOf(scroll) ||
                githubIcon.ActualWidth != 22 || githubIcon.ActualHeight != 22 ||
                Math.Abs(githubIcon.TranslatePoint(new Point(), pane).X - icons[0].TranslatePoint(new Point(), pane).X) > 1 ||
                githubLabel.Text != "GitHub" || githubLabel.Visibility != textVisibility || githubArrow.Visibility != textVisibility ||
                ToolTipService.GetIsEnabled(github) != compact || (github.ToolTip as ToolTip)?.Content as string != "GitHub" ||
                AutomationProperties.GetName(github) != UiText.Get("navigation.openGitHub"))
                throw new Exception($"The GitHub link must stay in the sidebar footer and follow the icon column, compact={compact}.");

            for (int i = 0; i < tabs.Length; i++)
            {
                var tab = tabs[i];
                var icon = (Viewbox)tab.Template.FindName("NavigationIcon", tab);
                var glyph = (System.Windows.Shapes.Path)tab.Template.FindName("NavigationGlyph", tab);
                var label = (ContentPresenter)tab.Template.FindName("HeaderPresenter", tab);
                var frame = (Border)tab.Template.FindName("TabBorder", tab);
                var tooltip = (ToolTip)frame.ToolTip;
                string expectedName = UiText.Translate((string)tab.Header);
                if (!ReferenceEquals(icon, icons[i]) || icon.ActualWidth != 22 || icon.ActualHeight != 22 ||
                    !ReferenceEquals(glyph.Data, tab.Tag) || label.Visibility != (compact ? Visibility.Collapsed : Visibility.Visible) ||
                    ToolTipService.GetIsEnabled(frame) != compact || AutomationProperties.GetName(tab) != expectedName)
                    throw new Exception($"Unexpected navigation header at index {i}, compact={compact}.");
                if (compact)
                {
                    tooltip.PlacementTarget = frame;
                    DrainDispatcher();
                    if (!Equals(tooltip.Content, expectedName))
                        throw new Exception($"The compact icon at index {i} must show its localized page name.");
                    tooltip.ClearValue(ToolTip.PlacementTargetProperty);
                }
            }
        }
        foreach (var theme in new[] { "Light", "Dark" })
        {
            UiTheme.Apply(theme, save: false);
            DrainDispatcher();
            window.UpdateLayout();
            double expandedWidth = content.ActualWidth;
            if (!viewModel.IsSidebarPinned || !viewModel.IsSidebarVisible || !pane.IsVisible ||
                pane.ActualWidth <= 56 || !toggle.IsDescendantOf(pane))
                throw new Exception("The navigation sidebar must initially be expanded.");
            CheckHeaders(compact: false);

            toggle.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            DrainDispatcher();
            window.UpdateLayout();
            if (viewModel.IsSidebarPinned || viewModel.IsSidebarVisible || !pane.IsVisible || pane.ActualWidth != 56 ||
                content.ActualWidth <= expandedWidth + 50 || !toggle.IsVisible || !edge.IsVisible ||
                !ReferenceEquals(selectedPage, pages.SelectedItem))
                throw new Exception("Folding must leave a usable icon rail and give the selected page more space.");
            CheckHeaders(compact: true);
            var next = tabs.First(tab => !ReferenceEquals(tab, selectedPage));
            pages.SelectedItem = next;
            DrainDispatcher();
            var indicator = (Border)next.Template.FindName("Indicator", next);
            if (!next.IsSelected || indicator.Visibility != Visibility.Visible || !ReferenceEquals(content.Content, next.Content))
                throw new Exception("The icon rail must preserve the selected indicator and the page navigation.");
            pages.SelectedItem = selectedPage;

            double compactWidth = content.ActualWidth;
            edge.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            DrainDispatcher();
            window.UpdateLayout();
            if (viewModel.IsSidebarPinned || !viewModel.IsSidebarVisible || !pane.IsVisible || pane.ActualWidth <= 56 ||
                !toggle.IsVisible || edge.IsVisible || Math.Abs(content.ActualWidth - compactWidth) > 1 ||
                !ReferenceEquals(selectedPage, pages.SelectedItem))
                throw new Exception("A temporary sidebar must overlay the content without changing its width.");
            CheckHeaders(compact: false);

            viewModel.HideSidebarPreview();
            DrainDispatcher();
            window.UpdateLayout();
            if (!pane.IsVisible || pane.ActualWidth != 56 || !edge.IsVisible || Math.Abs(content.ActualWidth - compactWidth) > 1)
                throw new Exception("Dismissing the preview must restore the icon rail.");
            toggle.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            DrainDispatcher();
            window.UpdateLayout();
            if (!viewModel.IsSidebarPinned || !viewModel.IsSidebarVisible || !pane.IsVisible ||
                Math.Abs(content.ActualWidth - expandedWidth) > 1 ||
                !ReferenceEquals(selectedPage, pages.SelectedItem))
                throw new Exception("Expanding the sidebar must preserve the selected page and restore its width.");
            CheckHeaders(compact: false);
        }
        double originalHeight = window.Height;
        try
        {
            window.Height = window.MinHeight;
            foreach (bool compact in new[] { false, true })
            {
                if (compact)
                    toggle.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                DrainDispatcher();
                window.UpdateLayout();
                CheckHeaders(compact);
                if (!sidebarScrollBar.IsVisible || scroll.ScrollableHeight <= 0)
                    throw new Exception($"A shorter window must allow scrolling to the last navigation category, compact={compact}.");

                scroll.ScrollToTop();
                DrainDispatcher();
                var footerPosition = github.TranslatePoint(new Point(), pane);
                scroll.ScrollToBottom();
                DrainDispatcher();
                window.UpdateLayout();
                if (scroll.VerticalOffset <= 0 || github.TranslatePoint(new Point(), pane) != footerPosition)
                    throw new Exception($"Scrolling the categories must leave the GitHub link fixed, compact={compact}.");
            }
        }
        finally
        {
            if (!viewModel.IsSidebarPinned)
                toggle.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            window.Height = originalHeight;
            scroll.ScrollToTop();
            DrainDispatcher();
            window.UpdateLayout();
        }
        CheckHeaders(compact: false);

        if (window.ActualWidth >= 1179)
        {
            string language = UiText.Language;
            try
            {
                UiText.SetLanguage("zh-CN");
                pages.SelectedItem = tabs[0];
                DrainDispatcher();
                window.UpdateLayout();
                foreach (string name in new[] { "MinimalPresetDescription", "ConfigurationModeDescription" })
                {
                    var description = (TextBlock)window.FindName(name);
                    if (!description.IsVisible || description.ActualHeight > description.LineHeight + 1)
                        throw new Exception($"The Chinese description {name} must fit on one line at the default width.");
                }
                if (window.ActualHeight >= 849)
                {
                    var planScroll = (ScrollViewer)tabs[0].Content;
                    planScroll.ScrollToTop();
                    DrainDispatcher();
                    window.UpdateLayout();
                    foreach (string name in new[] { "SharedRecommendationDescription", "WindowsRecommendationDescription" })
                    {
                        var paragraph = (TextBlock)window.FindName(name);
                        double bottom = paragraph.TranslatePoint(new Point(0, paragraph.ActualHeight), planScroll).Y;
                        if (!paragraph.IsVisible || paragraph.ActualHeight <= 0 || paragraph.Opacity != 1 || bottom > planScroll.ViewportHeight)
                            throw new Exception($"The Chinese recommendation paragraph {name} must be fully visible at the default size.");
                    }

                    var windowsRecommendation = (TextBlock)window.FindName("WindowsRecommendationDescription");
                    var middle = new Point(0, windowsRecommendation.ActualHeight / 2);
                    window.Height -= planScroll.ViewportHeight - windowsRecommendation.TranslatePoint(middle, planScroll).Y;
                    try
                    {
                        DrainDispatcher();
                        window.UpdateLayout();
                        if (windowsRecommendation.Opacity != 0)
                            throw new Exception("Resizing the opening view must hide a partial recommendation paragraph.");
                        planScroll.ScrollToVerticalOffset(24);
                        DrainDispatcher();
                        window.UpdateLayout();
                        if (planScroll.VerticalOffset <= 0 || windowsRecommendation.Opacity != 1)
                            throw new Exception("Recommendation text must remain available during normal scrolling.");
                    }
                    finally
                    {
                        window.Height = originalHeight;
                        planScroll.ScrollToTop();
                        DrainDispatcher();
                        window.UpdateLayout();
                    }
                }
            }
            finally
            {
                UiText.SetLanguage(language);
                pages.SelectedItem = selectedPage;
            }
        }
        if (PlanStore.Serialize(viewModel.Plan, includeSecrets: true) != savedPlan)
            throw new Exception("Changing sidebar visibility must preserve the installation plan.");
        Console.WriteLine("PASS sidebar overflow, fixed GitHub link, default page visibility, and navigation in both themes.");
    }
}
