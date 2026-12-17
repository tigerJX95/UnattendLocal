using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using UnattendLocal.Core;
using UnattendLocal.Desktop;
using UnattendLocal.Localization;

internal static class ExampleEditorBindings
{
    public static void Run(MainWindow window, Action drain, Action<MainWindow> checkScript)
    {
        var vm = (MainViewModel)window.DataContext;
        var pages = (TabControl)window.FindName("Pages");
        var tabs = (TabControl)window.FindName("IPProtocolTabs");
        var original = (vm.Plan, pages.SelectedItem, tabs.SelectedIndex);
        var plan = InstallPlan.New();
        // Exercise the actual clipboard on disposable Windows runners only.
        // Normal local verification must leave the user's clipboard intact.
        bool clipboard = Environment.GetEnvironmentVariable("GITHUB_ACTIONS") == "true"
            && Environment.GetEnvironmentVariable("RUNNER_ENVIRONMENT") == "github-hosted";
        static string Normalize(string text) => text.ReplaceLineEndings("\n");
        void Show(string header)
        {
            pages.SelectedItem = pages.Items.OfType<TabItem>().Single(t => Equals(t.Header, UiText.Source(header)));
            drain();
            window.UpdateLayout();
        }
        TextBox Find(string name) => (TextBox)window.FindName(name);
        void Test(string name, string expected, Func<string> value)
        {
            var editor = Find(name);
            editor.ApplyTemplate();
            editor.BringIntoView();
            drain();
            var binding = editor.GetBindingExpression(TextBox.TextProperty);
            if (!editor.IsVisible || !editor.IsEnabled || editor.IsReadOnly || !editor.Focusable || !editor.IsHitTestVisible
                || binding?.Status != BindingStatus.Active || editor.Template.FindName("PART_ContentHost", editor) is not ScrollViewer)
                throw new Exception(name + ": expected an editable input host and active binding.");
            editor.SelectAll();
            editor.SelectedText = "";
            drain();
            var hint = (TextBlock)editor.Template.FindName("CopyExampleHint", editor);
            if (!hint.IsVisible || !ExampleText.CopyCommand.CanExecute(editor) || ExampleText.ExampleForCopy(editor) != expected)
                throw new Exception(name + ": the visible hint and example command disagree.");
            string before = value();
            var menu = editor.ContextMenu ?? throw new Exception(name + ": missing menu.");
            try
            {
                menu.PlacementTarget = editor;
                menu.IsOpen = true;
                CommandManager.InvalidateRequerySuggested();
                drain();
                var item = menu.Items.OfType<MenuItem>().Single(i => i.Command == ExampleText.CopyCommand);
                if (!item.IsVisible || !item.IsEnabled || item.CommandParameter != editor || !item.Command.CanExecute(editor))
                    throw new Exception(name + ": menu must target the current editor.");
                if (clipboard)
                {
                    item.Command.Execute(item.CommandParameter);
                    if (ExampleText.GetHasCopyError(editor) || Normalize(Clipboard.GetText()) != Normalize(expected))
                        throw new Exception(name + ": clipboard did not receive the displayed example's input value.");
                }
            }
            finally
            {
                menu.IsOpen = false;
                menu.ClearValue(ContextMenu.PlacementTargetProperty);
                drain();
            }
            if (value() != before || editor.Text != "") throw new Exception(name + ": copying must never insert or apply content.");
            if (clipboard) editor.Paste();
            else editor.SelectedText = expected;
            drain();
            if (Normalize(value()) != Normalize(expected) || Normalize(editor.Text) != Normalize(expected)
                || Validation.GetHasError(editor) || binding != editor.GetBindingExpression(TextBox.TextProperty)
                || hint.IsVisible || !ExampleText.CopyCommand.CanExecute(editor))
                throw new Exception(name + ": example did not reach its intended property.");
            editor.SelectAll();
            editor.SelectedText = "draft";
            drain();
            if (value() != "draft" || ExampleText.ExampleForCopy(editor) != expected)
                throw new Exception(name + ": edits must not change the built-in example.");
            editor.SelectAll();
            editor.SelectedText = expected;
            drain();
        }
        try
        {
            vm.Plan = plan;
            Show("text.97b31b5d63f5");
            tabs.SelectedIndex = 0;
            drain();
            Test("StaticIPv4MacEditor", "02-00-00-00-00-10", () => plan.StaticIPv4Mac);
            Test("StaticIPv4AddressEditor", "192.168.10.20", () => plan.StaticIPv4Address);
            Test("StaticIPv4SubnetEditor", "255.255.255.0", () => vm.StaticIPv4SubnetInput);
            Test("StaticIPv4GatewayEditor", "192.168.10.1", () => plan.StaticIPv4Gateway);
            Test("StaticIPv4DnsEditor", "192.168.10.1, 192.168.10.2", () => plan.StaticIPv4Dns);
            tabs.SelectedIndex = 1;
            drain();
            Test("StaticIPv6AddressEditor", "2001:db8:10::20", () => plan.StaticIPv6Address);
            Test("StaticIPv6GatewayEditor", "fe80::1", () => plan.StaticIPv6Gateway);
            Test("StaticIPv6DnsEditor", "2001:db8:10::53, 2001:db8:10::54", () => plan.StaticIPv6Dns);
            var prefix = Find("StaticIPv6PrefixEditor");
            prefix.SelectAll();
            prefix.SelectedText = "60";
            drain();
            if (plan.StaticIPv6Prefix != 60 || ExampleText.CopyCommand.CanExecute(prefix) || plan.UseStaticIPv4 || plan.UseStaticIPv6
                || plan.StaticIPv4Mac != "02-00-00-00-00-10" || vm.StaticIPv4SubnetInput != "255.255.255.0")
                throw new Exception("Switching protocols must keep drafts without selecting a protocol.");
            plan.UseStaticIPv6 = true;
            plan.UseStaticIPv4 = true;
            tabs.SelectedIndex = 0;
            drain();
            if (!ExampleText.CopyCommand.CanExecute(Find("StaticIPv4MacEditor")) || Find("StaticIPv4SubnetEditor").Text != "255.255.255.0")
                throw new Exception("Enabling both protocols must retain the MAC and mask.");
            Show("text.32a2f4068ea1");
            Test("PeLogEditor", @"D:\SetupLogs", () => plan.PeLogPath);
            if (plan.UsePeLogPath) throw new Exception("Editing a log path enabled deployment.");
            plan.DiskMode = DiskScriptSettings.Mode;
            drain();
            Test("DiskPartExampleEditor", DiskScriptSettings.Example, () => plan.DiskPartScript);
            Show("text.c004454831c1");
            Test("TaskbarExampleEditor", ShellSettings.TaskbarExample, () => plan.TaskbarIconsXml);
            Test("TilesExampleEditor", ShellSettings.TilesExample, () => plan.StartTilesXml);
            Test("PinsExampleEditor", ShellSettings.PinsExample, () => plan.StartPinsJson);
            if (vm.IsCustomTaskbar || vm.IsCustomTiles || vm.IsCustomPins) throw new Exception("Editing a layout changed its mode.");
            plan.ComputerNameMode = ComputerNamingSettings.Script;
            Show("text.692873ddd8f4");
            Test("ComputerNameScriptEditor", ComputerNamingSettings.Example, () => plan.ComputerNameScript);
            plan.WallpaperMode = WallpaperSettings.Script;
            plan.LockScreenMode = ImageBackgroundSettings.LockScript;
            Show("text.3d42fd8cced1");
            Test("WallpaperImageEditor", ImageBackgroundSettings.DesktopExample, () => plan.WallpaperImageScript);
            Test("LockScreenImageEditor", ImageBackgroundSettings.LockExample, () => plan.LockScreenImageScript);
            Show("text.2f8dd7280e0a");
            plan.Scripts.Clear();
            drain();
            var script = Find("ScriptExampleEditor");
            if (script.IsEnabled || ExampleText.CopyCommand.CanExecute(script)) throw new Exception("Missing script selection must not accept lost edits.");
            checkScript(window);
            var row = new ScriptEntry { Type = "Cmd" };
            plan.Scripts.Add(row);
            vm.SelectedScript = row;
            drain();
            Test("ScriptExampleEditor", CustomScripts.DirectoryExample, () => row.Content);
            row.Type = "Ps1";
            row.Phase = "FirstLogon";
            drain();
            Test("ScriptExampleEditor", CustomScripts.NetworkExample, () => row.Content);
            var locked = InstallPlan.New();
            locked.ImportedXml = new ImportedXml { StaticIPv4ReadOnly = true, PeLogReadOnly = true };
            vm.Plan = locked;
            void ReadOnly(string name)
            {
                var field = Find(name);
                field.ApplyTemplate();
                if (field.IsEnabled || ExampleText.CopyCommand.CanExecute(field)
                    || ((TextBlock)field.Template.FindName("CopyExampleHint", field)).IsVisible)
                    throw new Exception(name + ": read-only imports must suppress the copy hint and reject edits.");
            }
            Show("text.97b31b5d63f5");
            ReadOnly("StaticIPv4MacEditor");
            ReadOnly("StaticIPv4AddressEditor");
            tabs.SelectedIndex = 1;
            drain();
            ReadOnly("StaticIPv6AddressEditor");
            Show("text.32a2f4068ea1");
            ReadOnly("PeLogEditor");
            Console.WriteLine("PASS 17 example editors, both script samples, read-only imports. Clipboard round trip: " + (clipboard ? "PASS" : "not run locally"));
        }
        finally
        {
            (vm.Plan, pages.SelectedItem, tabs.SelectedIndex) = original;
            drain();
        }
    }
}
