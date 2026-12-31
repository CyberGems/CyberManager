using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using CyberManager.Common.Settings;
using CyberManager.UI.Services;
using RadioButton = System.Windows.Controls.RadioButton;
using WpfColor = System.Windows.Media.Color;

namespace CyberManager.UI.Controls;

/// <summary>
/// One round accent swatch, styled as a radio button so grouping, IsChecked and
/// keyboard focus keep working. It paints the value the <em>current</em> face
/// would use, so the row never advertises a bright accent while the pale face
/// would paint the darkened one.
/// </summary>
public sealed class TintSwatchControl : RadioButton
{
    private const double Diameter = 22;
    private const double RingGap = 7;

    private readonly Ellipse _fill = new() { Width = Diameter, Height = Diameter };
    private readonly Ellipse _ring = new()
    {
        Width = Diameter + RingGap,
        Height = Diameter + RingGap,
        StrokeThickness = 2,
        Fill = Brushes.Transparent,
        Visibility = Visibility.Collapsed,
    };
    private readonly Path _check = new()
    {
        Width = 11,
        Height = 9,
        Data = Geometry.Parse("M 1,4.5 L 4,7.5 L 10,1"),
        Stretch = Stretch.Uniform,
        StrokeThickness = 2,
        StrokeStartLineCap = PenLineCap.Round,
        StrokeEndLineCap = PenLineCap.Round,
        StrokeLineJoin = PenLineJoin.Round,
        HorizontalAlignment = HorizontalAlignment.Center,
        VerticalAlignment = VerticalAlignment.Center,
        Visibility = Visibility.Collapsed,
        IsHitTestVisible = false,
    };

    public TintSwatchControl()
    {
        Focusable = true;
        Cursor = System.Windows.Input.Cursors.Hand;
        Background = Brushes.Transparent;
        BorderThickness = new Thickness(0);

        var host = new Grid { Width = Diameter + RingGap, Height = Diameter + RingGap };
        host.Children.Add(_ring);
        host.Children.Add(_fill);
        host.Children.Add(_check);
        Content = host;

        // A bare presenter: the swatch is the circle, not a themed button.
        var template = new ControlTemplate(typeof(TintSwatchControl));
        template.VisualTree = new FrameworkElementFactory(typeof(ContentPresenter));
        Template = template;

        // Both directions: without Unchecked the previous swatch keeps its ring
        // after another one is picked, so every swatch ends up looking selected.
        Checked += (_, _) => Refresh();
        Unchecked += (_, _) => Refresh();
        Loaded += (_, _) =>
        {
            if (FocusVisualStyle == null) FocusVisualStyle = TryFindResource("SuiteFocusVisual") as Style;
            Refresh();
        };
    }

    /// <summary>The tint id this swatch paints, carried in Tag.</summary>
    private string TintId => Tag as string ?? AccentTints.DefaultId;

    /// <summary>
    /// Whether the selection ring is painted. Exposed so a check can assert the
    /// ring clears when another swatch is picked, which is the regression this
    /// control had: it only listened to Checked.
    /// </summary>
    internal bool IsRingVisible => _ring.Visibility == Visibility.Visible;

    /// <summary>Whether the selected swatch shows its centered check mark.</summary>
    internal bool IsCheckVisible => _check.Visibility == Visibility.Visible;

    internal WpfColor? FillColor => (_fill.Fill as SolidColorBrush)?.Color;

    internal FrameworkElement CheckGlyph => _check;

    internal FrameworkElement FillGlyph => _fill;

    private static Brush RingBrush() =>
        Application.Current?.Resources["TextBrush"] as Brush ?? Brushes.White;

    private static SolidColorBrush Brush(string hex) =>
        new((WpfColor)ColorConverter.ConvertFromString(hex)!);

    /// <summary>Repaints the swatch for the live theme and selection state.</summary>
    internal void Refresh() => Refresh(ThemeManager.CurrentTheme, ThemeManager.AccentIntensity);

    /// <summary>
    /// Repaints the swatch for the active theme and intensity. The selected
    /// swatch keeps its ring and shows the centered check in the fill's ink.
    /// </summary>
    internal void Refresh(AppTheme theme, int intensity)
    {
        var (fill, ink) = AccentTints.ForFill(theme, TintId, intensity);
        _fill.Fill = Brush(fill);
        _check.Stroke = Brush(ink);

        var selected = IsChecked == true;
        // The ring colour comes from the live theme, but the control must also
        // work before the application (and its resources) exists.
        _ring.Stroke = selected ? RingBrush() : Brushes.Transparent;
        _ring.Visibility = selected ? Visibility.Visible : Visibility.Collapsed;
        _check.Visibility = selected ? Visibility.Visible : Visibility.Collapsed;
    }
}
