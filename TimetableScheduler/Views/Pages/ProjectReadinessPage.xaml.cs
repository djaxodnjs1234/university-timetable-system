using Microsoft.UI.Xaml.Controls;

namespace TimetableScheduler.Views.Pages;

public sealed partial class ProjectReadinessPage : Page
{
    public ProjectReadinessPage()
    {
        InitializeComponent();
        NavigationIntent.Attach(this);
    }
}
