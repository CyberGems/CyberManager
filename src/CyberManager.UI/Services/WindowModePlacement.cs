using System.Windows;

namespace CyberManager.UI.Services;

/// <summary>Resizes a mode on the current monitor without importing another mode's saved position.</summary>
internal static class WindowModePlacement
{
    internal static Rect Resolve(Rect current, Size requested, Rect workArea, Size minimum)
    {
        if (workArea.IsEmpty || workArea.Width <= 0 || workArea.Height <= 0) return current;
        static double Dimension(double value, double minimum, double available) =>
            Math.Clamp(double.IsFinite(value) && value > 0 ? value : minimum, Math.Min(minimum, available), available);
        var width = Dimension(requested.Width, minimum.Width, workArea.Width);
        var height = Dimension(requested.Height, minimum.Height, workArea.Height);
        var left = double.IsFinite(current.Left) ? current.Left : workArea.Left;
        var top = double.IsFinite(current.Top) ? current.Top : workArea.Top;
        return new Rect(Math.Clamp(left, workArea.Left, workArea.Right - width),
            Math.Clamp(top, workArea.Top, workArea.Bottom - height), width, height);
    }
}
