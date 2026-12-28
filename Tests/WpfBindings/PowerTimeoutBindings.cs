using System.Windows;
using System.Windows.Controls;
using UnattendLocal.Core;
using UnattendLocal.Desktop;
using UnattendLocal.Localization;

internal static class PowerTimeoutBindings
{
    public static void Run(Action drain)
    {
        var oldLanguage = UiText.Language;
        var plan = InstallPlan.New();
        plan.PowerDisplayAcMinutes = "17";
        plan.PowerSleepDcMinutes = "0";
        plan.PowerHibernateDcMinutes = "0";
        plan.PowerDiskAcMinutes = "30";
        string? expected = PowerTimeouts.BuildScript(plan);
        var vm = new MainViewModel { Plan = plan };
        var view = new PowerTimeoutsView { DataContext = vm };
        var host = new Window { Content = view, Width = 670, Height = 650, ShowActivated = false, ShowInTaskbar = false };
        try
        {
            var grid = (Grid)((TextBlock)view.FindName("Display")).Parent;
            var editors = grid.Children.OfType<PowerTimeoutEditor>().ToArray();
            PowerTimeoutEditor Cell(string property) => editors.Single(e =>
                e.GetBindingExpression(PowerTimeoutEditor.MinutesProperty)?.ParentBinding.Path.Path == "Plan." + property);
            ComboBox Presets(PowerTimeoutEditor e) => e.Children.OfType<ComboBox>().Single();
            TextBox Custom(PowerTimeoutEditor e) => e.Children.OfType<TextBox>().Single();
            string Label(PowerTimeoutEditor e)
            {
                var combo = Presets(e);
                return ((TextBox)combo.Template.FindName("SearchInput", combo)).Text;
            }
            void Select(PowerTimeoutEditor editor, string source)
            {
                var combo = Presets(editor);
                combo.SelectedItem = ComboSearch.GetResults(combo).Single(o => o.Label == source).Item;
                drain();
            }
            host.Show();
            drain();
            var display = Cell(nameof(plan.PowerDisplayAcMinutes));
            var battery = Cell(nameof(plan.PowerDisplayDcMinutes));
            var sleep = Cell(nameof(plan.PowerSleepDcMinutes));
            var hibernate = Cell(nameof(plan.PowerHibernateDcMinutes));
            var disk = Cell(nameof(plan.PowerDiskAcMinutes));
            if (editors.Length != 8 || PowerTimeouts.BuildScript(plan) != expected ||
                !Custom(display).IsVisible || Custom(display).Text != "17" || Custom(battery).IsVisible)
                throw new Exception("Loading the timeout editors must preserve existing values and leave omitted settings alone.");

            var lidAc = (ComboBox)view.FindName("LidAc");
            var lidDc = (ComboBox)view.FindName("LidDc");
            if (!Equals(lidAc.SelectedValue, LidActions.Keep) || !Equals(lidDc.SelectedValue, LidActions.Keep))
                throw new Exception("Loading the lid action controls must not change either supply.");
            lidAc.SetCurrentValue(ComboBox.SelectedValueProperty, "0");
            lidDc.SetCurrentValue(ComboBox.SelectedValueProperty, "1");
            drain();
            foreach (string language in UiText.BuiltInCodes.Where(code => code != "zh-CN").Append("zh-CN"))
            {
                UiText.SetLanguage(language);
                drain();
                if (plan.LidAc != "0" || plan.LidDc != "1" ||
                    ((TextBlock)view.FindName("Lid")).Text != UiText.Get("v167.lid"))
                    throw new Exception($"{language}: lid options changed after switching languages.");
                foreach (var (name, column) in new[] { ("Ac", 1), ("Dc", 3) })
                {
                    var heading = (TextBlock)view.FindName(name);
                    if (Grid.GetColumn(heading) != column || heading.TextAlignment != TextAlignment.Center)
                        throw new Exception($"{language}: {name} must be centered above its own power column.");
                }
                if (Label(display) != UiText.Get("power.timeout.custom") || Label(battery) != UiText.Get("power.timeout.keep") ||
                    Label(sleep) != UiText.Get("power.timeout.never") || Label(hibernate) != UiText.Get("power.timeout.adaptive") ||
                    Label(disk) != string.Format(UiText.Get("power.timeout.minutes"), "30") ||
                    PowerTimeouts.BuildScript(plan) != expected)
                    throw new Exception($"{language}: timeout labels must switch language without writing to the plan.");
            }

            Select(battery, UiText.Source("power.timeout.custom"));
            if (!Custom(battery).IsVisible) throw new Exception("Custom minutes editor is hidden.");
            foreach (string input in new[] { "1", "14", "144", "1440" })
            {
                Custom(battery).Text = input;
                drain();
                if (!Custom(battery).IsVisible || plan.PowerDisplayDcMinutes != input || plan.PowerDisplayAcMinutes != "17")
                    throw new Exception("A preset matching a partial entry must not interrupt custom input or change AC.");
            }
            Select(battery, UiText.Format("power.timeout.minutes", "15"));
            if (plan.PowerDisplayDcMinutes != "15" || Custom(battery).IsVisible)
                throw new Exception("Choosing a preset must replace the custom minutes.");
            Select(battery, UiText.Source("power.timeout.never"));
            if (plan.PowerDisplayDcMinutes != "0") throw new Exception("Never must explicitly write zero.");
            Select(battery, UiText.Source("power.timeout.keep"));
            if (plan.PowerDisplayDcMinutes != "" || PowerTimeouts.BuildScript(plan) != expected)
                throw new Exception("No change must clear the timeout.");
            vm.Plan = InstallPlan.New();
            drain();
            if (editors.Any(e => Custom(e).IsVisible || Label(e) != UiText.Get("power.timeout.keep")) ||
                PowerTimeouts.BuildScript(vm.Plan) != null || PowerTimeouts.BuildScript(plan) != expected)
                throw new Exception("Replacing the plan must not copy timeout settings from the previous plan.");
            Console.WriteLine("PASS power timeout selectors, custom input, plan switching and all three UI languages.");
        }
        finally
        {
            host.Close();
            UiText.SetLanguage(oldLanguage);
            drain();
        }
    }
}
