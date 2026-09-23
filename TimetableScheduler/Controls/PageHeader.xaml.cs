using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace TimetableScheduler.Controls;

public sealed partial class PageHeader : UserControl
{
    public static readonly DependencyProperty ActionContentProperty = DependencyProperty.Register(
        nameof(ActionContent), typeof(object), typeof(PageHeader), new PropertyMetadata(null));

    public string Eyebrow { get; set; } = "";
    public string Title { get; set; } = "";
    public string Label { get; set; } = "";
    public string Value { get; set; } = "";

    /// <summary>Buttons shown on the right of the title row.</summary>
    public object? ActionContent { get => GetValue(ActionContentProperty); set => SetValue(ActionContentProperty, value); }

    public PageHeader()
    {
        InitializeComponent();
        // These are plain CLR properties, so the host page assigns them after this constructor
        // runs — reading them on Loaded is what actually gets the text on screen.
        Loaded += (_, _) => ApplyText();
    }

    private void ApplyText()
    {
        Apply(TitleText, Title);
        Apply(LabelText, Label);
        Apply(ValueText, Value);
    }

    private static void Apply(TextBlock target, string text)
    {
        target.Text = text;
        target.Visibility = string.IsNullOrWhiteSpace(text) ? Visibility.Collapsed : Visibility.Visible;
    }
}
