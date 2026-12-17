using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Threading;
using UnattendLocal.Localization;

namespace UnattendLocal.Desktop;

public partial class PowerTimeoutsView : UserControl
{
    public PowerTimeoutsView() => InitializeComponent();
}

// A preset and an optional free-form editor share one invariant plan value.
// A custom value matching a preset must not close the editor while typing.
public sealed class PowerTimeoutEditor : StackPanel
{
    private sealed record Option(string? Id, string Label);
    private readonly ComboBox presets = new() { Margin = new Thickness(0, 4, 0, 4) };
    private readonly TextBox custom = new() { Margin = new Thickness(0, 0, 0, 4), Visibility = Visibility.Collapsed };
    private bool syncing;

    public string RowLabel { get; set; } = "";
    public static readonly DependencyProperty MinutesProperty = DependencyProperty.Register(
        nameof(Minutes), typeof(string), typeof(PowerTimeoutEditor),
        new FrameworkPropertyMetadata("", FrameworkPropertyMetadataOptions.BindsTwoWayByDefault,
            (d, _) => ((PowerTimeoutEditor)d).Refresh()));
    public string Minutes { get => (string)GetValue(MinutesProperty); set => SetValue(MinutesProperty, value); }

    protected override void OnInitialized(EventArgs e)
    {
        base.OnInitialized(e);
        presets.Items.Add(new Option("", UiText.Source("power.timeout.keep")));
        presets.Items.Add(new Option("0", UiText.Source(RowLabel == "Hibernate" ? "power.timeout.adaptive" : "power.timeout.never")));
        foreach (string minutes in new[] { "1", "2", "3", "5", "10", "15", "20", "30", "45", "60", "120", "180", "240", "360" })
            presets.Items.Add(new Option(minutes, UiText.Format("power.timeout.minutes", minutes)));
        presets.Items.Add(new Option(null, UiText.Source("power.timeout.custom")));
        foreach (var control in new Control[] { presets, custom })
        {
            var name = new MultiBinding { StringFormat = "{0} ({1})" };
            name.Bindings.Add(new Binding("Text") { ElementName = RowLabel });
            name.Bindings.Add(new Binding("Text") { ElementName = Grid.GetColumn(this) == 1 ? "Ac" : "Dc" });
            control.SetBinding(AutomationProperties.NameProperty, name);
            Children.Add(control);
        }
        Refresh();
        presets.SelectionChanged += (_, args) =>
        {
            if (syncing || args.OriginalSource != presets || presets.SelectedItem is not Option option) return;
            if (option.Id is string id)
            {
                SetCurrentValue(MinutesProperty, id);
                Refresh();
                return;
            }
            custom.Visibility = Visibility.Visible;
            // ComboSearch returns focus to its input while committing a choice.
            Dispatcher.BeginInvoke(DispatcherPriority.Input, () =>
            {
                if (!custom.IsVisible || !presets.IsKeyboardFocusWithin) return;
                custom.Focus();
                custom.SelectAll();
            });
        };
        custom.TextChanged += (_, _) =>
        {
            if (syncing) return;
            syncing = true;
            try { SetCurrentValue(MinutesProperty, custom.Text); }
            finally { syncing = false; }
        };
        custom.LostKeyboardFocus += (_, _) => Refresh();
    }

    private void Refresh()
    {
        if (syncing || presets.Items.Count == 0) return;
        syncing = true;
        try
        {
            var options = presets.Items.Cast<Option>();
            var selected = options.FirstOrDefault(o => o.Id == Minutes) ?? options.Last();
            presets.SelectedItem = selected;
            custom.Visibility = selected.Id == null ? Visibility.Visible : Visibility.Collapsed;
            custom.Text = Minutes;
        }
        finally { syncing = false; }
    }
}
