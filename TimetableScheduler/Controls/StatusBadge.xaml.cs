using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using TimetableScheduler.Services;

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

    public StatusBadge()
    {
        InitializeComponent();
        ActualThemeChanged += (_, _) => ApplyVariant();
        ApplyVariant();
    }

    private static void OnVariantChanged(DependencyObject sender, DependencyPropertyChangedEventArgs args) => ((StatusBadge)sender).ApplyVariant();

    private void ApplyVariant()
    {
        if (BadgeBorder is null || BadgeMarker is null) return;
        var (textKey, fillKey) = Variant switch
        {
            "Info" => ("InfoBrush", "InfoSurfaceBrush"),
            "Success" => ("SuccessBrush", "SuccessSurfaceBrush"),
            "Warning" => ("WarningBrush", "WarningSurfaceBrush"),
            "Error" => ("ErrorBrush", "ErrorSurfaceBrush"),
            "Accent" => ("InkOnAccentBrush", "AccentLimeBrush"),
            _ => ("InkSecondaryBrush", "SurfaceSubtleBrush"),
        };
        BadgeMarker.Foreground = ThemeBrushes.Get(this, textKey);
        BadgeBorder.Background = ThemeBrushes.Get(this, fillKey);
    }
}
