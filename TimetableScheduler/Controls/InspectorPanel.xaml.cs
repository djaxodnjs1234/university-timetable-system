using Microsoft.UI.Xaml.Controls;

namespace TimetableScheduler.Controls;

public sealed partial class InspectorPanel : UserControl
{
    public string Eyebrow { get; set; } = string.Empty;
    public string Title { get; set; } = "선택 수업 요약";
    public string Description { get; set; } = "자료구조 · CS201";
    public string Label { get; set; } = string.Empty;
    public string Value { get; set; } = string.Empty;
    public string Detail { get; set; } = "선택한 항목의 상세 정보를 확인하세요.";

    public InspectorPanel()
    {
        InitializeComponent();
    }
}
