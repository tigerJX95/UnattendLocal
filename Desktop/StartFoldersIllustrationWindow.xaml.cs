using System.Windows;
using System.Windows.Input;
namespace UnattendLocal.Desktop;
public partial class StartFoldersIllustrationWindow : Window
{
    public StartFoldersIllustrationWindow() { InitializeComponent();SourceInitialized+=(_,_)=>UiTheme.UpdateTitleBar(this); }

    private void CloseExecuted(object sender, ExecutedRoutedEventArgs e) => Close();
}
