using System.Windows;
using System.Windows.Input;
using CyberManager.Common.I18n;

namespace CyberManager.UI.Dialogs;

public partial class AboutWindow : Window
{
    public AboutWindow()
    {
        InitializeComponent();
        RefreshLocalization();
        Loaded += (_, _) => AboutContent.Activate();
        Closed += (_, _) => AboutContent.Deactivate();
    }

    public void RefreshLocalization()
    {
        Title = Strings.T("AboutCyberManager");
        AboutContent.RefreshLocalization();
    }

    private void AboutContent_CloseRequested(object sender, RoutedEventArgs e) => Close();

    private void Window_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key is not (Key.Escape or Key.F1)) return;
        e.Handled = true;
        Close();
    }
}
