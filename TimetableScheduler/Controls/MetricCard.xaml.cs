using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace TimetableScheduler.Controls;

public sealed partial class MetricCard : UserControl
{
    public static readonly DependencyProperty VariantProperty = DependencyProperty.Register(nameof(Variant), typeof(string), typeof(MetricCard), new PropertyMetadata("Default", OnVariantChanged));

    public string Eyebrow { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string Label { get; set; } = string.Empty;
    public string Value { get; set; } = string.Empty;
    public string Detail { get; set; } = string.Empty;
    public string Variant { get => (string)GetValue(VariantProperty); set => SetValue(VariantProperty, value); }

    public MetricCard() { InitializeComponent(); ApplyVariant(); }

    private static void OnVariantChanged(DependencyObject sender, DependencyPropertyChangedEventArgs args) => ((MetricCard)sender).ApplyVariant();

    private void ApplyVariant()
    {
        if (MetricValueText is null) return;
        var key = Variant switch { "Progress" or "Accent" => "AccentLimeBrush", "Success" => "SuccessBrush", "Warning" => "WarningBrush", "Error" => "ErrorBrush", _ => "InkBrush" };
        MetricValueText.Foreground = (Brush)Application.Current.Resources[key];
    }
}
