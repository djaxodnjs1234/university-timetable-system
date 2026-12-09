using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using TimetableScheduler.Navigation;
using TimetableScheduler.Services;

namespace TimetableScheduler.Views.Pages;

// Preserve the old route for navigation history without exposing workspace replacement.
public sealed partial class BackupRestorePage : Page
{
    public BackupRestorePage() => InitializeComponent();

    protected override void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        DispatcherQueue.TryEnqueue(() => NavigationService.Instance.NavigateReplacingCurrent(AppRoute.ProjectList));
    }
}
