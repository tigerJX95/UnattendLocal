using System.Windows;

namespace UnattendLocal.Desktop;

public partial class MainWindow
{
    private void ConfigurationSetReviewClick(object sender, RoutedEventArgs e) =>
        Run(() =>
        {
            var plan = vm.Plan;
            var review = new DeploymentReviewWindow(DeploymentReviewKind.ConfigurationSet, plan) { Owner = this };
            if (review.ShowDialog() == true && ReferenceEquals(plan, vm.Plan) && review.RequestedConfigurationSet is bool enabled)
                plan.UseConfigurationSet = enabled;
        });

    private void OfflinePackagesReviewClick(object sender, RoutedEventArgs e) =>
        Run(() => new DeploymentReviewWindow(DeploymentReviewKind.OfflinePackages, vm.Plan) { Owner = this }.ShowDialog());

    private void AppLockerEventsClick(object sender, RoutedEventArgs e) =>
        Run(() => new DeploymentReviewWindow(DeploymentReviewKind.AppLockerEvents) { Owner = this }.ShowDialog());
}
