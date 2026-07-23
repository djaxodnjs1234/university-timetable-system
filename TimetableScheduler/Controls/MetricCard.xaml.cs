using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace TimetableScheduler.Controls;

public sealed partial class MetricCard : UserControl, INotifyPropertyChanged
{
    public static readonly DependencyProperty VariantProperty = DependencyProperty.Register(nameof(Variant), typeof(string), typeof(MetricCard), new PropertyMetadata("Default", OnVariantChanged));

    private string _eyebrow = string.Empty;
    private string _title = string.Empty;
    private string _description = string.Empty;
    private string _label = string.Empty;
    private string _value = string.Empty;
    private string _detail = string.Empty;

    public string Eyebrow { get => _eyebrow; set => SetField(ref _eyebrow, value); }
    public string Title { get => _title; set => SetField(ref _title, value); }
    public string Description { get => _description; set => SetField(ref _description, value); }
    public string Label { get => _label; set => SetField(ref _label, value); }
    public string Value { get => _value; set => SetField(ref _value, value); }
    public string Detail { get => _detail; set => SetField(ref _detail, value); }
    public string Variant { get => (string)GetValue(VariantProperty); set => SetValue(VariantProperty, value); }

    public event PropertyChangedEventHandler? PropertyChanged;

    public MetricCard() { InitializeComponent(); ApplyVariant(); }

    private static void OnVariantChanged(DependencyObject sender, DependencyPropertyChangedEventArgs args) => ((MetricCard)sender).ApplyVariant();

    private void ApplyVariant()
    {
        if (MetricValueText is null) return;
        var key = Variant switch { "Progress" or "Accent" => "AccentLimeBrush", "Success" => "SuccessBrush", "Warning" => "WarningBrush", "Error" => "ErrorBrush", _ => "InkBrush" };
        MetricValueText.Foreground = (Brush)Application.Current.Resources[key];
    }

    private void SetField<T>(ref T field, T value, [CallerMemberName] string? propertyName = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value))
            return;

        field = value;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }
}
