using Microsoft.UI.Xaml.Controls;

namespace TimetableScheduler.Controls;

public sealed partial class NotificationPanel : UserControl
{
    public string Eyebrow { get; set; } = "";
    public string Title { get; set; } = "";
    public string Description { get; set; } = "";
    public string Label { get; set; } = "";
    public string Value { get; set; } = "";
    public string Detail { get; set; } = "";

    public NotificationPanel()
    {
        InitializeComponent();
    }
}
