using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace TimetableScheduler.Controls;

public sealed partial class StatusBadge : UserControl
{
    public static readonly DependencyProperty ValueProperty = DependencyProperty.Register(nameof(Value), typeof(object), typeof(StatusBadge), new PropertyMetadata("성공"));
    public static readonly DependencyProperty VariantProperty = DependencyProperty.Register(nameof(Variant), typeof(string), typeof(StatusBadge), new PropertyMetadata("Neutral", OnVariantChanged));

    public string Eyebrow { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string Label { get; set; } = string.Empty;
    public object? Value { get => GetValue(ValueProperty); set => SetValue(ValueProperty, value); }
    public string Detail { get; set; } = string.Empty;
    public string Variant { get => (string)GetValue(VariantProperty); set => SetValue(VariantProperty, value); }

    public StatusBadge() { InitializeComponent(); ApplyVariant(); }

    private static void OnVariantChanged(DependencyObject sender, DependencyPropertyChangedEventArgs args) => ((StatusBadge)sender).ApplyVariant();

    private void ApplyVariant()
    {
        if (BadgeBorder is null || BadgeMarker is null) return;
        var markerKey = Variant switch { "Info" => "InfoBrush", "Success" => "SuccessBrush", "Warning" => "WarningBrush", "Error" => "ErrorBrush", "Accent" => "AccentLimeBrush", _ => "InkSecondaryBrush" };
        BadgeMarker.Foreground = (Brush)Application.Current.Resources[markerKey];
        BadgeBorder.Background = Variant == "Accent" ? (Brush)Application.Current.Resources["AccentLimeSoftBrush"] : (Brush)Application.Current.Resources["SurfaceSubtleBrush"];
    }
}
