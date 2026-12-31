using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace TimetableScheduler.Controls;

public sealed partial class EmptyState : UserControl
{
    public static readonly DependencyProperty ActionContentProperty = DependencyProperty.Register(
        nameof(ActionContent), typeof(object), typeof(EmptyState), new PropertyMetadata(null));
    public static readonly DependencyProperty TitleProperty = DependencyProperty.Register(
        nameof(Title), typeof(string), typeof(EmptyState), new PropertyMetadata("아직 데이터가 없습니다"));
    public static readonly DependencyProperty DescriptionProperty = DependencyProperty.Register(
        nameof(Description), typeof(string), typeof(EmptyState), new PropertyMetadata("새 프로젝트를 만들거나 데이터를 가져와 시작하세요."));

    public string Eyebrow { get; set; } = string.Empty;
    public string Title { get => (string)GetValue(TitleProperty); set => SetValue(TitleProperty, value); }
    public string Description { get => (string)GetValue(DescriptionProperty); set => SetValue(DescriptionProperty, value); }
    public string Label { get; set; } = string.Empty;
    public string Value { get; set; } = string.Empty;
    public string Detail { get; set; } = string.Empty;

    /// <summary>Segoe icon shown in the badge; pages override it to match their content.</summary>
    public string Glyph { get; set; } = "\uE8A5";

    /// <summary>Optional buttons shown under the message.</summary>
    public object? ActionContent { get => GetValue(ActionContentProperty); set => SetValue(ActionContentProperty, value); }

    public EmptyState()
    {
        InitializeComponent();
    }
}
