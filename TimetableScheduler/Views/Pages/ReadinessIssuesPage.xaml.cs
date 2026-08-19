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
        InitializeFilterOptions();
        _isInitialized = true;
        Apply();
    }

    protected override void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        _context.RefreshWorkspace();
        InitializeFilterOptions();
        Apply();
    }

    private void InitializeFilterOptions()
    {
        var rows = _context.GetReadinessIssues();
        SetOptions(ReadinessSeverityFilterComboBox, rows.Select(row => row.Severity).Distinct().OrderBy(text => text));
        SetOptions(ReadinessRuleFilterComboBox, rows.Select(row => row.RuleCode).Distinct().OrderBy(text => text));
        SetOptions(ReadinessTargetTypeFilterComboBox, rows.Select(row => row.TargetType).Distinct().OrderBy(text => text));
        SetOptions(ReadinessStatusFilterComboBox, rows.Select(row => row.Status).Distinct().OrderBy(text => text));
    }

    private static void SetOptions(ComboBox comboBox, IEnumerable<string> values)
    {
        var selected = (comboBox.SelectedItem as ComboBoxItem)?.Content?.ToString();
        comboBox.Items.Clear();
        comboBox.Items.Add(new ComboBoxItem { Content = "전체" });
        foreach (var value in values.Where(value => !string.IsNullOrWhiteSpace(value)))
            comboBox.Items.Add(new ComboBoxItem { Content = value });
        comboBox.SelectedIndex = 0;

        if (string.IsNullOrWhiteSpace(selected))
            return;

        foreach (var item in comboBox.Items.OfType<ComboBoxItem>())
        {
            if (string.Equals(item.Content?.ToString(), selected, StringComparison.Ordinal))
            {
                comboBox.SelectedItem = item;
                return;
            }
        }
    }

    private string V(ComboBox comboBox) =>
        (comboBox.SelectedItem as ComboBoxItem)?.Content?.ToString() ?? "전체";

    private void Apply()
    {
        if (!_isInitialized || _isApplyingFilters)
            return;

        try
        {
            _isApplyingFilters = true;
            var previous = SelectedReadinessIssue?.Id;
            var rows = _context.GetReadinessIssues();
            ReadinessTotalMetric.Value = rows.Count.ToString();
            ReadinessErrorMetric.Value = rows.Count(row => row.Severity.Contains("오류", StringComparison.CurrentCultureIgnoreCase) || row.Severity.Contains("error", StringComparison.CurrentCultureIgnoreCase)).ToString();
            ReadinessWarningMetric.Value = rows.Count(row => row.Severity.Contains("경고", StringComparison.CurrentCultureIgnoreCase) || row.Severity.Contains("warning", StringComparison.CurrentCultureIgnoreCase)).ToString();
            ReadinessBlockingMetric.Value = rows.Count(row => row.BlocksSave).ToString();
            var query = rows.Where(row =>
                Contains(row.SearchText, ReadinessIssueSearchBox.Text)
                && (IsAll(V(ReadinessSeverityFilterComboBox)) || row.Severity == V(ReadinessSeverityFilterComboBox))
                && (IsAll(V(ReadinessRuleFilterComboBox)) || row.RuleCode == V(ReadinessRuleFilterComboBox))
                && (IsAll(V(ReadinessTargetTypeFilterComboBox)) || row.TargetType == V(ReadinessTargetTypeFilterComboBox))
                && (IsAll(V(ReadinessStatusFilterComboBox)) || row.Status == V(ReadinessStatusFilterComboBox))
                && MatchesBlocked(row.BlocksSave, V(ReadinessBlocksSaveFilterComboBox)));

            FilteredReadinessIssues.Clear();
            foreach (var row in query)
                FilteredReadinessIssues.Add(row);

            ReadinessIssueResultCountText.Text = $"전체 {rows.Count}개 중 {FilteredReadinessIssues.Count}개 표시";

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

        ReadinessIssueDetailName.Text = row.Title;
        ReadinessIssueDetailInfo.Text =
            $"{row.Severity} · {row.RuleCode}\n" +
            $"{row.TargetType}: {row.TargetDisplay}\n" +
            $"{row.LocationDisplay}\n" +
            $"{row.Description}\n" +
            $"해결 방법: {row.ResolutionHint}\n" +
            $"{(row.BlocksSave ? "저장 차단" : "저장 가능")} · {row.Status}";
        MoveToIssueTargetButton.IsEnabled = row.CanNavigate;
        MoveToIssueTargetButton.Visibility = row.CanNavigate
            ? Microsoft.UI.Xaml.Visibility.Visible
            : Microsoft.UI.Xaml.Visibility.Collapsed;
    }

    private static bool Contains(string? source, string? query) =>
        string.IsNullOrWhiteSpace(query)
        || source?.Contains(query.Trim(), StringComparison.CurrentCultureIgnoreCase) == true;

    private static bool IsAll(string? value) =>
        string.IsNullOrWhiteSpace(value)
        || value.Contains("전체", StringComparison.CurrentCultureIgnoreCase)
        || value.Contains("모든", StringComparison.CurrentCultureIgnoreCase);

    private static bool MatchesBlocked(bool actual, string? option)
    {
        if (IsAll(option))
            return true;

        return option switch
        {
            not null when option.Contains("차단", StringComparison.CurrentCultureIgnoreCase) => actual,
            not null when option.Contains("가능", StringComparison.CurrentCultureIgnoreCase) => !actual,
            _ => true,
        };
    }

    private void Search_TextChanged(AutoSuggestBox sender, AutoSuggestBoxTextChangedEventArgs args) =>
        Apply();

    private void Filter_SelectionChanged(object sender, SelectionChangedEventArgs args) =>
        Apply();

    private void Reset_Click(object sender, Microsoft.UI.Xaml.RoutedEventArgs args)
    {
        ReadinessIssueSearchBox.Text = "";
        foreach (var comboBox in new[]
                 {
                     ReadinessSeverityFilterComboBox,
                     ReadinessRuleFilterComboBox,
                     ReadinessTargetTypeFilterComboBox,
                     ReadinessStatusFilterComboBox,
                     ReadinessBlocksSaveFilterComboBox
                 })
        {
            comboBox.SelectedIndex = 0;
        }
        Apply();
    }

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
