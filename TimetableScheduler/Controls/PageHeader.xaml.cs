using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace TimetableScheduler.Controls;

public sealed partial class PageHeader : UserControl
{
    public static readonly DependencyProperty ActionContentProperty = DependencyProperty.Register(
        nameof(ActionContent), typeof(object), typeof(PageHeader), new PropertyMetadata(null));
    public static readonly DependencyProperty TitleProperty = DependencyProperty.Register(
        nameof(Title), typeof(string), typeof(PageHeader), new PropertyMetadata("", OnTextPropertyChanged));
    public static readonly DependencyProperty LabelProperty = DependencyProperty.Register(
        nameof(Label), typeof(string), typeof(PageHeader), new PropertyMetadata("", OnTextPropertyChanged));
    public static readonly DependencyProperty ValueProperty = DependencyProperty.Register(
        nameof(Value), typeof(string), typeof(PageHeader), new PropertyMetadata("", OnTextPropertyChanged));

    public string Eyebrow { get; set; } = "";
    public string Title { get => (string)GetValue(TitleProperty); set => SetValue(TitleProperty, value); }
    public string Label { get => (string)GetValue(LabelProperty); set => SetValue(LabelProperty, value); }
    public string Value { get => (string)GetValue(ValueProperty); set => SetValue(ValueProperty, value); }

    /// <summary>Buttons shown on the right of the title row.</summary>
    public object? ActionContent { get => GetValue(ActionContentProperty); set => SetValue(ActionContentProperty, value); }

    public PageHeader()
    {
        InitializeComponent();
        // Apply values set by XAML before the generated text elements were initialized.
        Loaded += (_, _) => ApplyText();
    }

    private void ApplyText()
    {
        Apply(TitleText, Title);
        Apply(LabelText, Label);
        Apply(ValueText, Value);
    }

    private static void OnTextPropertyChanged(DependencyObject sender, DependencyPropertyChangedEventArgs args)
    {
        if (sender is PageHeader header && header.TitleText != null)
            header.ApplyText();
    }

    private static void Apply(TextBlock target, string text)
    {
        target.Text = text;
        target.Visibility = string.IsNullOrWhiteSpace(text) ? Visibility.Collapsed : Visibility.Visible;
    }
}
