using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using TimetableScheduler.Navigation;
using TimetableScheduler.Services;

namespace TimetableScheduler.Views.Pages;

public sealed partial class AutoScheduleFailurePage : Page
{
    private readonly SchedulerAppContext _context;

    public AutoScheduleFailurePage()
    {
        InitializeComponent();
        _context = App.GetRequiredService<SchedulerAppContext>();
        RetryAutoScheduleButton.Click += RetryAutoScheduleButton_Click;
        BackToAutoScheduleSettingsButton.Click += BackToAutoScheduleSettingsButton_Click;
        EditSchedulingDataButton.Click += EditSchedulingDataButton_Click;
        Refresh();
    }

    private void Refresh()
    {
        FailureIssueListView.Items.Clear();
        var issues = SchedulerDisplayText.BuildReadinessIssues(_context);
        foreach (var issue in issues)
            FailureIssueListView.Items.Add(new ListViewItem { Content = $"{issue.RuleCode} · {issue.Description}" });

        if (FailureIssueListView.Items.Count == 0 && !string.IsNullOrWhiteSpace(_context.Input.StatusMessage))
            FailureIssueListView.Items.Add(new ListViewItem { Content = _context.Input.StatusMessage });
    }

    private void RetryAutoScheduleButton_Click(object sender, RoutedEventArgs args) => NavigationService.Instance.Navigate(AppRoute.AutoScheduleSettings);
    private void BackToAutoScheduleSettingsButton_Click(object sender, RoutedEventArgs args) => NavigationService.Instance.Navigate(AppRoute.AutoScheduleSettings);
    private void EditSchedulingDataButton_Click(object sender, RoutedEventArgs args) => NavigationService.Instance.Navigate(AppRoute.ReadinessIssues);

    protected override void OnNavigatedTo(NavigationEventArgs args)
    {
        base.OnNavigatedTo(args);
        Refresh();
    }
}
