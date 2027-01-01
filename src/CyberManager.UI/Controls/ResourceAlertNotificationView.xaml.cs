using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using CyberManager.Common.I18n;
using CyberManager.UI.Services;

namespace CyberManager.UI.Controls;

/// <summary>
/// Surface of the floating resource notification toast: CyberManager branding (app icon and
/// name), a localized subtitle, the close control and the scrollable stack of alert cards.
/// MainWindow owns the transient popup window around this view.
/// </summary>
public partial class ResourceAlertNotificationView : UserControl
{
    /// <summary>Transparent breathing room kept for the frame shadow on every side.</summary>
    internal const double ShadowMargin = 12;

    public ResourceAlertNotificationView()
    {
        InitializeComponent();
        BrandIcon.Source = AppIconHelper.CreateManagerImageSource(64);
        RefreshLocalization();
    }

    public event EventHandler? DismissRequested;

    internal Image BrandIconElement => BrandIcon;
    internal string BrandNameValue => BrandName.Text;
    internal string Subtitle => SubtitleText.Text;
    internal Button CloseButtonControl => CloseButton;
    internal StackPanel CardsPanel => AlertCards;
    internal Border FrameElement => Frame;

    internal double MaxListHeight
    {
        get => CardsScroller.MaxHeight;
        set => CardsScroller.MaxHeight = Math.Max(100, value);
    }

    internal void RefreshLocalization()
    {
        SubtitleText.Text = Strings.T("ResourceAlerts");
        var close = Strings.T("Close");
        AutomationProperties.SetName(CloseButton, close);
        CloseButton.ToolTip = close;
    }

    internal ResourceAlertCard AddAlert(ResourceAlertMessage message)
    {
        var card = new ResourceAlertCard();
        card.Bind(message);
        AlertCards.Children.Add(card);
        return card;
    }

    private void CloseButton_Click(object sender, RoutedEventArgs e) => DismissRequested?.Invoke(this, EventArgs.Empty);
}
