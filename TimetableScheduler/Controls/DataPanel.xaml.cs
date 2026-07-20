using Microsoft.UI.Xaml.Controls;

namespace TimetableScheduler.Controls;

public sealed partial class DataPanel : UserControl
{
    public string Eyebrow { get; set; } = string.Empty;
    public string Title { get; set; } = "데이터 패널";
    public string Description { get; set; } = "업무 데이터를 확인하는 공통 패널입니다.";
    public string Label { get; set; } = string.Empty;
    public string Value { get; set; } = string.Empty;
    public string Detail { get; set; } = string.Empty;

    public DataPanel()
    {
        InitializeComponent();
    }
}
