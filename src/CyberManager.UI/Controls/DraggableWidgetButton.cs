using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace CyberManager.UI.Controls;

/// <summary>Keeps ordinary button clicks and starts a widget drag only after real pointer movement.</summary>
public sealed class DraggableWidgetButton : Button
{
    private static readonly DependencyPropertyKey IsGesturePressedPropertyKey = DependencyProperty.RegisterReadOnly(
        nameof(IsGesturePressed), typeof(bool), typeof(DraggableWidgetButton), new PropertyMetadata(false));
    public static readonly DependencyProperty IsGesturePressedProperty = IsGesturePressedPropertyKey.DependencyProperty;
    public bool IsGesturePressed => (bool)GetValue(IsGesturePressedProperty);
    private Action? _beforeDrag;
    private Action? _afterDrag;
    private Point? _pressOrigin;
    private bool _dragged;
    internal bool IsWindowDragEnabled => _beforeDrag != null;

    internal void EnableWindowDrag(Action beforeDrag, Action afterDrag)
    {
        _beforeDrag = beforeDrag;
        _afterDrag = afterDrag;
    }

    protected override void OnPreviewMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        _dragged = false;
        _pressOrigin = IsWindowDragEnabled ? e.GetPosition(this) : null;
        base.OnPreviewMouseLeftButtonDown(e);
    }

    protected override void OnPreviewMouseMove(MouseEventArgs e)
    {
        if (_pressOrigin is not { } origin || e.LeftButton != MouseButtonState.Pressed || !IsMouseCaptured)
        {
            base.OnPreviewMouseMove(e);
            return;
        }
        var point = e.GetPosition(this);
        if (Math.Abs(point.X - origin.X) < SystemParameters.MinimumHorizontalDragDistance &&
            Math.Abs(point.Y - origin.Y) < SystemParameters.MinimumVerticalDragDistance)
        {
            base.OnPreviewMouseMove(e);
            return;
        }
        if (Window.GetWindow(this) is not { } owner) return;
        _dragged = true;
        _pressOrigin = null;
        e.Handled = true;
        ReleaseMouseCapture();
        _beforeDrag?.Invoke();
        SetValue(IsGesturePressedPropertyKey, true);
        // Preserve the original grab point when the first move crosses the drag threshold.
        // The native loop starts at the current pointer, so it cannot apply this initial delta.
        owner.Left += point.X - origin.X;
        owner.Top += point.Y - origin.Y;
        try { owner.DragMove(); }
        catch (InvalidOperationException) { /* The release can arrive before the native drag loop starts. */ }
        finally { SetValue(IsGesturePressedPropertyKey, false); }
        _afterDrag?.Invoke();
    }

    protected override void OnPreviewMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        _pressOrigin = null;
        if (_dragged) { e.Handled = true; return; }
        base.OnPreviewMouseLeftButtonUp(e);
    }

    protected override void OnLostMouseCapture(MouseEventArgs e)
    {
        _pressOrigin = null;
        base.OnLostMouseCapture(e);
    }
}
