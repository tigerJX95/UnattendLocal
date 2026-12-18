using System.Windows.Controls;
using UnattendLocal.Core;
using UnattendLocal.Desktop;

internal static class StorageRegionalBindings
{
    public static void Run(MainWindow window, Action drain)
    {
        var vm = (MainViewModel)window.DataContext;
        var tabs = (TabControl)window.FindName("Pages");
        var original = (vm.Plan, tabs.SelectedIndex);
        ComboBox Picker(string name) => (ComboBox)window.FindName(name);
        void Select(string name, string id)
        {
            var picker = Picker(name);
            if (!picker.IsVisible || !picker.IsEnabled) throw new Exception("Inactive selector " + name);
            picker.SetCurrentValue(ComboBox.SelectedValueProperty,id);
            drain();
            if (picker.SelectedValue as string != id || Validation.GetHasError(picker))
                throw new Exception("Unbound selector " + name);
        }
        try
        {
            var plan = InstallPlan.New();
            vm.Plan = plan;
            tabs.SelectedIndex = 1;
            drain();
            Select(nameof(plan.ShortDateFormat),"ISO");
            Select(nameof(plan.ClockFormat),"Hour24");
            tabs.SelectedIndex = 6;
            drain();
            Select(nameof(plan.StorageSensePolicy),"Enable");
            Select(nameof(plan.StorageSenseDownloads),"Never");
            Select(nameof(plan.StorageSenseRecycleBin),"Days30");
            Select(nameof(plan.StorageSenseTemporaryFiles),"Disable");
            Select(nameof(plan.StorageSenseCadence),"Weekly");
            if (StorageSense.Policies.Any(p => p.Read(plan) == StorageSense.Default)
                || plan.ShortDateFormat != "ISO" || plan.ClockFormat != "Hour24")
                throw new Exception("New preferences did not reach the plan.");
            Select(nameof(plan.StorageSensePolicy),"Disable");
            if (Picker(nameof(plan.StorageSenseDownloads)).IsEnabled || StorageSense.BuildScript(plan)!.Contains("Downloads"))
                throw new Exception("Disabled storage subsettings remained active.");
            Select(nameof(plan.StorageSensePolicy),"Default");
            if (!Picker(nameof(plan.StorageSenseDownloads)).IsEnabled || plan.StorageSenseDownloads != "Never")
                throw new Exception("Re-enabling controls lost the Downloads choice.");
            Console.WriteLine("PASS storage policy pickers, draft retention and regional format bindings.");
        }
        finally
        {
            (vm.Plan,tabs.SelectedIndex) = original;
            drain();
        }
    }
}
