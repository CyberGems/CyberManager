using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;

namespace CyberManager.UI.Services;

public interface IModalAttentionWindow { void TriggerAttention(); }

/// <summary>Highlights the modal that must be answered before its owner can be used.</summary>
public static class ModalAttentionHelper
{
    private static readonly DependencyProperty FeedbackProperty = DependencyProperty.RegisterAttached(
        "Feedback", typeof(AttentionAdorner), typeof(ModalAttentionHelper));

    public static void Trigger(Window window)
    {
        window.Dispatcher.VerifyAccess();
        if (!window.IsVisible) return;
        if (window.GetValue(FeedbackProperty) is AttentionAdorner current)
        {
            current.Restart();
            return;
        }
        if (window.Content is not UIElement content || AdornerLayer.GetAdornerLayer(content) is not { } layer) return;
        var feedback = new AttentionAdorner(window, content, layer);
        window.SetValue(FeedbackProperty, feedback);
        layer.Add(feedback);
        feedback.Restart();
    }

    private sealed class AttentionAdorner : Adorner
    {
        private readonly Window _window;
        private readonly AdornerLayer _layer;
        private readonly DispatcherTimer _timer;
        private static readonly DependencyProperty AccentProperty = DependencyProperty.Register(
            "Accent", typeof(Brush), typeof(AttentionAdorner), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

        public AttentionAdorner(Window window, UIElement content, AdornerLayer layer) : base(content)
        {
            _window = window;
            _layer = layer;
            IsHitTestVisible = false;
            IsEnabled = false;
            Focusable = false;
            SetResourceReference(AccentProperty, "AccentBrush");
            _timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(900) };
            _timer.Tick += OnTimer;
            _window.Closed += OnClosed;
        }

        public void Restart()
        {
            _timer.Stop();
            BeginAnimation(OpacityProperty, null);
            Opacity = 1;
            if (SystemParameters.ClientAreaAnimation)
            {
                var pulse = new DoubleAnimationUsingKeyFrames { Duration = TimeSpan.FromMilliseconds(900) };
                pulse.KeyFrames.Add(new LinearDoubleKeyFrame(1, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(240))));
                pulse.KeyFrames.Add(new LinearDoubleKeyFrame(0, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(900))));
                BeginAnimation(OpacityProperty, pulse);
            }
            // With reduced motion the accent ring stays still, then disappears.
            _timer.Start();
        }

        protected override void OnRender(DrawingContext drawingContext)
        {
            if (GetValue(AccentProperty) is not Brush accent) return;
            var size = AdornedElement.RenderSize;
            if (size.Width <= 4 || size.Height <= 4) return;
            var radius = AdornedElement is Border border ? Math.Max(0, border.CornerRadius.TopLeft - 2) : 10;
            drawingContext.DrawRoundedRectangle(null, new Pen(accent, 3),
                new Rect(2, 2, size.Width - 4, size.Height - 4), radius, radius);
        }

        private void OnTimer(object? sender, EventArgs e) => Remove();
        private void OnClosed(object? sender, EventArgs e) => Remove();

        private void Remove()
        {
            _timer.Stop();
            _timer.Tick -= OnTimer;
            _window.Closed -= OnClosed;
            BeginAnimation(OpacityProperty, null);
            _layer.Remove(this);
            _window.ClearValue(FeedbackProperty);
        }
    }
}
