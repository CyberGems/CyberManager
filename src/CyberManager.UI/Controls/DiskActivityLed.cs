using System.Windows;
using System.Windows.Media;
using CyberManager.Core.Engine;

namespace CyberManager.UI.Controls;

public enum DiskActivityState { Unavailable, Idle, Reading, Writing, ReadingAndWriting }

/// <summary>
/// Disk activity lamp shared by the compact Disk header, the full disk card and the widget. The
/// lens and its halo are gradient brushes, not a DropShadowEffect, so the lamp needs no render
/// surface of its own. A burst stays lit for a minimum time: probes arrive every 100 ms and a lone tick would
/// be a blink too short to see.
/// </summary>
public sealed class DiskActivityLed : FrameworkElement
{
    public static readonly DependencyProperty LensSizeProperty = DependencyProperty.Register(
        nameof(LensSize), typeof(double), typeof(DiskActivityLed), new FrameworkPropertyMetadata(8.0,
            FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Halo painted around the lens while active; the control reserves it on every side.</summary>
    private const double Halo = 3;
    internal const int MinLitMilliseconds = 260;

    // Fallbacks for the theme colours: only used if the resource is missing (design time, tests).
    private static readonly Color IdleFallback = Color.FromRgb(65, 77, 94);
    private static readonly Color AmberFallback = Color.FromRgb(245, 158, 11);
    private static readonly Color RedFallback = Color.FromRgb(239, 68, 68);
    private static readonly Color GreenFallback = Color.FromRgb(16, 185, 129);
    private static readonly Brush Highlight = Frozen(Color.FromArgb(90, 255, 255, 255));

    private readonly Func<long> _clock;
    private DiskActivityState _state = DiskActivityState.Unavailable;
    private long _litUntil;
    private Color? _color;
    private Color? _ring;

    public DiskActivityLed() : this(() => Environment.TickCount64) { }

    internal DiskActivityLed(Func<long> clock)
    {
        _clock = clock;
        IsHitTestVisible = false;
        Focusable = false;
    }

    /// <summary>Lens diameter in DIP; the halo adds 3 DIP around it.</summary>
    public double LensSize { get => (double)GetValue(LensSizeProperty); set => SetValue(LensSizeProperty, value); }

    public DiskActivityState State => _state;

    /// <summary>Catalog key of the state label, shared by the tooltips that describe the lamp.</summary>
    internal static string StateLabelKey(DiskActivityState state) => state switch
    {
        DiskActivityState.ReadingAndWriting => "DiskReadingWriting",
        DiskActivityState.Reading => "DiskReading",
        DiskActivityState.Writing => "DiskWriting",
        _ => "DiskIdle"
    };

    /// <summary>Lens colour of the current state, resolved from the theme each time it changes.</summary>
    internal Color CurrentColor => _color ?? ResolveColor();

    public event EventHandler? StateChanged;

    /// <summary>
    /// Feeds one probe reading. Activity lights the lamp in its direction colour at once; silence
    /// only dims it once the minimum lit time has passed, so short bursts stay visible.
    /// </summary>
    public void SetActivity(DiskActivityReading reading)
    {
        if (!reading.Available)
        {
            _litUntil = 0;
            Apply(DiskActivityState.Unavailable);
            return;
        }

        var now = _clock();
        var target = reading.Reading && reading.Writing ? DiskActivityState.ReadingAndWriting
            : reading.Reading ? DiskActivityState.Reading
            : reading.Writing ? DiskActivityState.Writing
            : DiskActivityState.Idle;
        if (target != DiskActivityState.Idle) _litUntil = now + MinLitMilliseconds;
        else if (now < _litUntil && _state is not (DiskActivityState.Idle or DiskActivityState.Unavailable)) return;
        Apply(target);
    }

    /// <summary>Forgets the last reading: used when probing stops because no lamp is on screen.</summary>
    public void Reset()
    {
        _litUntil = 0;
        Apply(DiskActivityState.Unavailable);
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        var size = LensSize + 2 * Halo;
        return new Size(size, size);
    }

    protected override void OnRender(DrawingContext drawingContext)
    {
        var lens = LensSize;
        var center = new Point(RenderSize.Width / 2, RenderSize.Height / 2);
        var color = CurrentColor;

        if (_state is DiskActivityState.Reading or DiskActivityState.Writing or DiskActivityState.ReadingAndWriting)
        {
            var halo = new RadialGradientBrush(
                Color.FromArgb(150, color.R, color.G, color.B), Color.FromArgb(0, color.R, color.G, color.B))
            { GradientOrigin = new Point(0.5, 0.5), Center = new Point(0.5, 0.5), RadiusX = 0.5, RadiusY = 0.5 };
            var radius = lens / 2 + Halo;
            drawingContext.DrawEllipse(halo, null, center, radius, radius);
        }

        var body = new RadialGradientBrush(Lighten(color, 50), Darken(color))
        { GradientOrigin = new Point(0.3, 0.25), Center = new Point(0.35, 0.35), RadiusX = 0.75, RadiusY = 0.75 };
        var ring = _ring ??= ResolveRing();
        drawingContext.DrawEllipse(body, new Pen(Frozen(ring), 0.7), center, lens / 2, lens / 2);
        drawingContext.DrawEllipse(Highlight, null, new Point(center.X - lens * 0.1, center.Y - lens * 0.25), lens * 0.22, lens * 0.14);
    }

    private void Apply(DiskActivityState state)
    {
        if (_state != state)
        {
            _state = state;
            StateChanged?.Invoke(this, EventArgs.Empty);
        }

        // Resolve on every probe: a theme switch changes the inks without changing the state.
        var color = ResolveColor();
        var ring = ResolveRing();
        if (color == _color && ring == _ring) return;
        _color = color;
        _ring = ring;
        InvalidateVisual();
    }

    // The semantic lamps follow the theme inks (the Light face darkens them). The idle lens takes
    // the theme's secondary ink so it reads as "off" on both faces.
    private Color ResolveColor() => _state switch
    {
        DiskActivityState.ReadingAndWriting => Semantic("WarningBrush", AmberFallback),
        DiskActivityState.Writing => Semantic("DangerBrush", RedFallback),
        DiskActivityState.Reading => Semantic("SuccessBrush", GreenFallback),
        _ => Semantic("SubTextBrush", IdleFallback)
    };

    private Color ResolveRing() => Semantic("BorderLightBrush", Color.FromRgb(0x3A, 0x42, 0x50));

    private Color Semantic(string key, Color fallback) =>
        TryFindResource(key) is SolidColorBrush brush ? brush.Color : fallback;

    private static Color Lighten(Color color, int amount) => Color.FromRgb(
        (byte)Math.Min(255, color.R + amount), (byte)Math.Min(255, color.G + amount), (byte)Math.Min(255, color.B + amount));

    private static Color Darken(Color color) => Color.FromRgb((byte)(color.R / 2), (byte)(color.G / 2), (byte)(color.B / 2));

    private static SolidColorBrush Frozen(Color color)
    {
        var brush = new SolidColorBrush(color);
        brush.Freeze();
        return brush;
    }
}
