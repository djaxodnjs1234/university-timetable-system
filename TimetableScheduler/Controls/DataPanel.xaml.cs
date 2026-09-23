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

    public static readonly DependencyProperty HeaderContentProperty =
        DependencyProperty.Register(
            nameof(HeaderContent),
            typeof(object),
            typeof(DataPanel),
            new PropertyMetadata(null, OnHeaderContentChanged));

    public static readonly DependencyProperty HeaderTextVerticalAlignmentProperty =
        DependencyProperty.Register(
            nameof(HeaderTextVerticalAlignment),
            typeof(VerticalAlignment),
            typeof(DataPanel),
            new PropertyMetadata(VerticalAlignment.Top));

    public string Eyebrow { get; set; } = string.Empty;
    public string Title { get; set; } = "데이터 패널";
    public string Description { get; set; } = string.Empty;
    public string Label { get; set; } = string.Empty;
    public string Value { get; set; } = string.Empty;
    public string Detail { get; set; } = string.Empty;

    public object? PanelContent
    {
        get => GetValue(PanelContentProperty);
        set => SetValue(PanelContentProperty, value);
    }

    public object? HeaderContent
    {
        get => GetValue(HeaderContentProperty);
        set => SetValue(HeaderContentProperty, value);
    }

    public VerticalAlignment HeaderTextVerticalAlignment
    {
        get => (VerticalAlignment)GetValue(HeaderTextVerticalAlignmentProperty);
        set => SetValue(HeaderTextVerticalAlignmentProperty, value);
    }

    public DataPanel()
    {
        InitializeComponent();
        UpdateHeaderContentVisibility();
    }

    private static void OnHeaderContentChanged(DependencyObject dependencyObject, DependencyPropertyChangedEventArgs args) =>
        ((DataPanel)dependencyObject).UpdateHeaderContentVisibility();

    private void UpdateHeaderContentVisibility()
    {
        var hasCustomHeaderContent = HeaderContent is not null;
        HeaderValuePanel.Visibility = hasCustomHeaderContent ? Visibility.Collapsed : Visibility.Visible;
        HeaderContentPresenter.Visibility = hasCustomHeaderContent ? Visibility.Visible : Visibility.Collapsed;
    }
}
