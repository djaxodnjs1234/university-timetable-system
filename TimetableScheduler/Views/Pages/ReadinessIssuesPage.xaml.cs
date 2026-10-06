using System.Collections.ObjectModel;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using TimetableScheduler.Services;

namespace TimetableScheduler.Views.Pages;

public sealed partial class ReadinessIssuesPage : Page
{
    private readonly SchedulerAppContext _context = App.GetRequiredService<SchedulerAppContext>();
    private bool _isInitialized;
    private bool _isApplyingFilters;
    private bool _isRestoringSelection;

    public ObservableCollection<ReadinessIssueDisplayRow> FilteredReadinessIssues { get; } = new();
    public ReadinessIssueDisplayRow? SelectedReadinessIssue { get; private set; }

    public ReadinessIssuesPage()
    {
        InitializeComponent();
        NavigationIntent.Attach(this);
        _isInitialized = true;
        Apply();
    }

    protected override void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        ReturnToProjectReadinessButton.Visibility = _context.IsTimetableCreationWorkflowActive
            ? Microsoft.UI.Xaml.Visibility.Visible
            : Microsoft.UI.Xaml.Visibility.Collapsed;
        _context.RefreshWorkspace(force: true);
        _context.GetReadinessIssues(force: true);
        Apply();
    }

    private void Apply()
    {
        if (!_isInitialized || _isApplyingFilters)
            return;

        try
        {
            _isApplyingFilters = true;
            var previous = SelectedReadinessIssue?.Id;
            var rows = _context.GetReadinessIssues();
            var query = rows.Where(row => Contains(row.SearchText, ReadinessIssueSearchBox.Text));

            FilteredReadinessIssues.Clear();
            foreach (var row in query)
                FilteredReadinessIssues.Add(row);

            ReadinessIssueResultCountText.Text = $"전체 {rows.Count}개 중 {FilteredReadinessIssues.Count}개 표시";
            // The lead number counts every blocking issue, not just the filtered ones:
            // filtering them out of view does not make saving possible.
            var blockingCount = rows.Count(row => row.BlocksSave);
            BlockingIssueBadge.Value = $"저장 차단 {blockingCount}건";
            BlockingIssueBadge.Visibility = blockingCount > 0
                ? Microsoft.UI.Xaml.Visibility.Visible
                : Microsoft.UI.Xaml.Visibility.Collapsed;

            var selected = FilteredReadinessIssues.FirstOrDefault(row => row.Id == previous)
                ?? FilteredReadinessIssues.FirstOrDefault();
            _isRestoringSelection = true;
            SelectedReadinessIssue = selected;
            ReadinessIssueListView.SelectedItem = selected;
            _isRestoringSelection = false;

            ReadinessIssueListView.Visibility = FilteredReadinessIssues.Count == 0
                ? Microsoft.UI.Xaml.Visibility.Collapsed
                : Microsoft.UI.Xaml.Visibility.Visible;
            ReadinessIssueEmptyState.Visibility = FilteredReadinessIssues.Count == 0
                ? Microsoft.UI.Xaml.Visibility.Visible
                : Microsoft.UI.Xaml.Visibility.Collapsed;
            Detail();
        }
        finally
        {
            _isApplyingFilters = false;
        }
    }

    private void Detail()
    {
        var row = SelectedReadinessIssue;
        ReadinessIssueDetailSelectionEmptyState.Visibility = row is null
            ? Microsoft.UI.Xaml.Visibility.Visible
            : Microsoft.UI.Xaml.Visibility.Collapsed;
        ReadinessIssueDetailContentPanel.Visibility = row is null
            ? Microsoft.UI.Xaml.Visibility.Collapsed
            : Microsoft.UI.Xaml.Visibility.Visible;

        if (row is null)
            return;

        ReadinessIssueDetailSeverityBadge.Value = row.Severity;
        ReadinessIssueDetailSeverityBadge.Variant = row.Severity switch
        {
            "오류" => "Error",
            "경고" => "Warning",
            _ => "Info",
        };
        ReadinessIssueDetailName.Text = row.TitleDisplay;
        ReadinessIssueDetailDescription.Text = row.DescriptionDisplay;
        ReadinessIssueDetailTargetText.Text = $"{row.TargetTypeLabel}: {row.TargetDisplay}";
        ReadinessIssueDetailLocationText.Text = row.LocationDisplay;
        ReadinessIssueDetailResolutionText.Text = row.ResolutionHintDisplay;
        ReadinessIssueDetailStateText.Text =
            $"{(row.BlocksSave ? "저장 차단" : "저장 가능")} · {row.Status} · {row.RuleCodeDisplay}";
        MoveToIssueTargetButton.IsEnabled = row.CanNavigate;
        MoveToIssueTargetButton.Visibility = row.CanNavigate
            ? Microsoft.UI.Xaml.Visibility.Visible
            : Microsoft.UI.Xaml.Visibility.Collapsed;
    }

    private static bool Contains(string? source, string? query) =>
        string.IsNullOrWhiteSpace(query)
        || source?.Contains(query.Trim(), StringComparison.CurrentCultureIgnoreCase) == true;

    private void Search_TextChanged(AutoSuggestBox sender, AutoSuggestBoxTextChangedEventArgs args) =>
        Apply();

    private void List_SelectionChanged(object sender, SelectionChangedEventArgs args)
    {
        if (_isApplyingFilters || _isRestoringSelection)
            return;

        SelectedReadinessIssue = ReadinessIssueListView.SelectedItem as ReadinessIssueDisplayRow;
        Detail();
    }

    private void MoveToIssueTargetButton_Click(object sender, Microsoft.UI.Xaml.RoutedEventArgs e)
    {
        var row = SelectedReadinessIssue;
        if (row?.CanNavigate != true)
            return;
        NavigationService.Instance.Navigate(
            row.RouteKey!,
            new InputEntityNavigationIntent(row.TargetType, row.EntityId!));
    }

    private void IssueRowMoveButton_Click(object sender, Microsoft.UI.Xaml.RoutedEventArgs e)
    {
        if ((sender as Microsoft.UI.Xaml.FrameworkElement)?.Tag is not ReadinessIssueDisplayRow { CanNavigate: true } row)
            return;
        NavigationService.Instance.Navigate(
            row.RouteKey!,
            new InputEntityNavigationIntent(row.TargetType, row.EntityId!));
    }
}
