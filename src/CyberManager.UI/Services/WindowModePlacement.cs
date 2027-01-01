using System.Windows;

namespace CyberManager.UI.Services;

/// <summary>Resizes a mode on the current monitor around the current window centre.</summary>
internal static class WindowModePlacement
{
    internal static Rect Resolve(Rect current, Size requested, Rect workArea, Size minimum)
    {
        if (workArea.IsEmpty || workArea.Width <= 0 || workArea.Height <= 0) return current;
        static double Dimension(double value, double minimum, double available) =>
            Math.Clamp(double.IsFinite(value) && value > 0 ? value : minimum, Math.Min(minimum, available), available);
        var width = Dimension(requested.Width, minimum.Width, workArea.Width);
        var height = Dimension(requested.Height, minimum.Height, workArea.Height);

        var currentWidth = double.IsFinite(current.Width) && current.Width > 0 ? current.Width : width;
        var currentHeight = double.IsFinite(current.Height) && current.Height > 0 ? current.Height : height;
        var currentLeft = double.IsFinite(current.Left) ? current.Left : workArea.Left;
        var currentTop = double.IsFinite(current.Top) ? current.Top : workArea.Top;
        var centerX = currentLeft + currentWidth / 2;
        var centerY = currentTop + currentHeight / 2;

        return new Rect(
            Math.Clamp(centerX - width / 2, workArea.Left, workArea.Right - width),
            Math.Clamp(centerY - height / 2, workArea.Top, workArea.Bottom - height),
            width,
            height);
    }
}
