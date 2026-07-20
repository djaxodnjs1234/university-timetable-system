using Microsoft.UI.Xaml.Controls;

namespace TimetableScheduler.Controls;

public sealed partial class EmptyState : UserControl
{
    public string Eyebrow { get; set; } = string.Empty;
    public string Title { get; set; } = "아직 데이터가 없습니다";
    public string Description { get; set; } = "새 프로젝트를 만들거나 데이터를 가져와 시작하세요.";
    public string Label { get; set; } = string.Empty;
    public string Value { get; set; } = string.Empty;
    public string Detail { get; set; } = string.Empty;

    public EmptyState()
    {
        InitializeComponent();
    }
}
