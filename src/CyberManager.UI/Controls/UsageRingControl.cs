using System.Windows;
using System.Windows.Media;

namespace CyberManager.UI.Controls;

/// <summary>
/// Circular usage gauge for the floating widget's compact layout: a track ring with a progress
/// arc that starts at twelve o'clock and sweeps clockwise. The percentage is not drawn here;
/// the host lays its own text over the ring so it keeps sharp text rendering and the same heat
/// colour the expanded layout uses.
/// </summary>
public sealed class UsageRingControl : FrameworkElement
{
    /// <summary>Sweep from which an arc is drawn as a full ellipse instead of a degenerate one.</summary>
    internal const double FullCircleFromDegrees = 359.999;

    public static readonly DependencyProperty PercentProperty =
        DependencyProperty.Register(
            nameof(Percent),
            typeof(double),
            typeof(UsageRingControl),
            new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty AccentBrushProperty =
        DependencyProperty.Register(
            nameof(AccentBrush),
            typeof(Brush),
            typeof(UsageRingControl),
            new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty TrackBrushProperty =
        DependencyProperty.Register(
            nameof(TrackBrush),
            typeof(Brush),
            typeof(UsageRingControl),
            new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty ThicknessProperty =
        DependencyProperty.Register(
            nameof(Thickness),
            typeof(double),
            typeof(UsageRingControl),
            new FrameworkPropertyMetadata(7.0, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Usage in percent. Values outside 0-100 and NaN render as an empty ring.</summary>
    public double Percent
    {
        get => (double)GetValue(PercentProperty);
        set => SetValue(PercentProperty, value);
    }

    /// <summary>Colour of the progress arc; the host switches it to the metric's heat colour.</summary>
    public Brush? AccentBrush
    {
        get => (Brush?)GetValue(AccentBrushProperty);
        set => SetValue(AccentBrushProperty, value);
    }

    /// <summary>Colour of the full circle behind the progress arc.</summary>
    public Brush? TrackBrush
    {
        get => (Brush?)GetValue(TrackBrushProperty);
        set => SetValue(TrackBrushProperty, value);
    }

    public double Thickness
    {
        get => (double)GetValue(ThicknessProperty);
        set => SetValue(ThicknessProperty, value);
    }

    /// <summary>
    /// Clockwise sweep in degrees for a percentage. Clamped so a bad sample cannot draw
    /// outside the ring, and NaN collapses to zero because Math.Clamp passes it through.
    /// </summary>
    internal static double SweepDegrees(double percent)
    {
        if (double.IsNaN(percent)) return 0;

        return Math.Clamp(percent, 0, 100) / 100.0 * 360.0;
    }

    internal static bool IsFullCircle(double sweepDegrees) =>
        sweepDegrees >= FullCircleFromDegrees;

    protected override void OnRender(DrawingContext drawingContext)
    {
        base.OnRender(drawingContext);

        var size = Math.Min(ActualWidth, ActualHeight);
        if (size <= 0) return;

        var thickness = Math.Clamp(Thickness, 1.0, size / 3.0);
        var radius = (size - thickness) / 2.0;
        if (radius <= 0) return;

        var center = new Point(ActualWidth / 2.0, ActualHeight / 2.0);

        if (TrackBrush is { } track)
        {
            var trackPen = new Pen(track, thickness);
            trackPen.Freeze();
            drawingContext.DrawEllipse(null, trackPen, center, radius, radius);
        }

        var sweep = SweepDegrees(Percent);
        if (sweep <= 0 || AccentBrush is not { } accent) return;

        var arcPen = new Pen(accent, thickness)
        {
            StartLineCap = PenLineCap.Round,
            EndLineCap = PenLineCap.Round
        };
        arcPen.Freeze();

        if (IsFullCircle(sweep))
        {
            // An ArcTo whose start and end coincide is dropped, so a full ring is an ellipse.
            drawingContext.DrawEllipse(null, arcPen, center, radius, radius);
            return;
        }

        var geometry = BuildArc(center, radius, sweep);
        geometry.Freeze();
        drawingContext.DrawGeometry(null, arcPen, geometry);
    }

    /// <summary>Arc from twelve o'clock, clockwise, for the given sweep.</summary>
    private static StreamGeometry BuildArc(Point center, double radius, double sweepDegrees)
    {
        var start = PointOnCircle(center, radius, 0);
        var end = PointOnCircle(center, radius, sweepDegrees);

        var geometry = new StreamGeometry();
        using (var context = geometry.Open())
        {
            context.BeginFigure(start, isFilled: false, isClosed: false);
            context.ArcTo(
                end,
                new Size(radius, radius),
                rotationAngle: 0,
                isLargeArc: sweepDegrees > 180,
                SweepDirection.Clockwise,
                isStroked: true,
                isSmoothJoin: false);
        }

        return geometry;
    }

    /// <summary>Point on the ring for a clockwise angle measured from twelve o'clock.</summary>
    private static Point PointOnCircle(Point center, double radius, double degreesFromTop)
    {
        var radians = (degreesFromTop - 90) * Math.PI / 180.0;
        return new Point(
            center.X + radius * Math.Cos(radians),
            center.Y + radius * Math.Sin(radians));
    }
}
