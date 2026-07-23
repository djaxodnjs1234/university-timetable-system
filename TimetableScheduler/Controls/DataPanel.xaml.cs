using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Markup;

namespace TimetableScheduler.Controls;

[ContentProperty(Name = nameof(PanelContent))]
public sealed partial class DataPanel : UserControl
{
    public static readonly DependencyProperty PanelContentProperty =
        DependencyProperty.Register(
            nameof(PanelContent),
            typeof(object),
            typeof(DataPanel),
            new PropertyMetadata(null));

    public string Eyebrow { get; set; } = string.Empty;
    public string Title { get; set; } = "데이터 패널";
    public string Description { get; set; } = "업무 데이터를 확인하는 공통 패널입니다.";
    public string Label { get; set; } = string.Empty;
    public string Value { get; set; } = string.Empty;
    public string Detail { get; set; } = string.Empty;

    public object? PanelContent
    {
        get => GetValue(PanelContentProperty);
        set => SetValue(PanelContentProperty, value);
    }

    public DataPanel()
    {
        InitializeComponent();
    }
}
