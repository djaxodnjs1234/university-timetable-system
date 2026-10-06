using System.Runtime.CompilerServices;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace TimetableScheduler.Services;

internal static class ResponsiveTypography
{
    private sealed class FontSizeBaseline(double value)
    {
        public double Value { get; } = value;
    }

    private static readonly ConditionalWeakTable<FrameworkElement, FontSizeBaseline> Baselines = new();
    private static double _lastScale = double.NaN;

    public static void Apply(UIElement root, double windowWidth, bool force = false)
    {
        var scale = 1 + Math.Clamp((windowWidth - 1600) * 0.00015, 0, 0.22);
        if (!force && double.IsFinite(_lastScale) && Math.Abs(scale - _lastScale) < 0.01)
            return;

        _lastScale = scale;
        var elements = new List<(FrameworkElement Element, DependencyProperty Property, double FontSize)>();
        Collect(root, elements);

        foreach (var (element, property, fontSize) in elements)
            element.SetValue(property, Math.Round(fontSize * scale, 1));
    }

    private static void Collect(
        UIElement element,
        ICollection<(FrameworkElement Element, DependencyProperty Property, double FontSize)> elements)
    {
        if (TryGetFontSizeProperty(element, out var frameworkElement, out var property))
        {
            var baseline = Baselines.GetValue(frameworkElement, key =>
                new FontSizeBaseline((double)key.GetValue(property)));
            elements.Add((frameworkElement, property, baseline.Value));
        }

        for (var index = 0; index < VisualTreeHelper.GetChildrenCount(element); index++)
        {
            if (VisualTreeHelper.GetChild(element, index) is UIElement child)
                Collect(child, elements);
        }
    }

    private static bool TryGetFontSizeProperty(
        UIElement element,
        out FrameworkElement frameworkElement,
        out DependencyProperty property)
    {
        switch (element)
        {
            case TextBlock textBlock:
                frameworkElement = textBlock;
                property = TextBlock.FontSizeProperty;
                return true;
            case Control control:
                frameworkElement = control;
                property = Control.FontSizeProperty;
                return true;
            case FontIcon fontIcon:
                frameworkElement = fontIcon;
                property = FontIcon.FontSizeProperty;
                return true;
            default:
                frameworkElement = null!;
                property = null!;
                return false;
        }
    }
}
