using System.Collections.ObjectModel;
using System.Linq;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using TimetableScheduler.Services;
using TimetableScheduler.Utilities;

namespace TimetableScheduler.Views.Pages;

public sealed partial class ReadinessIssuesPage : Page
{
    private readonly SchedulerAppContext _context;
    private readonly List<ReadinessIssueDisplayRow> _issues = new();
    private bool _isInitialized;
    private bool _isApplyingFilters;
    private bool _isRestoringSelection;

    public ObservableCollection<ReadinessIssueDisplayRow> FilteredReadinessIssues { get; } = new();
    public ReadinessIssueDisplayRow? SelectedReadinessIssue { get; private set; }

    public ReadinessIssuesPage()
    {
        InitializeComponent();
        _context = App.GetRequiredService<SchedulerAppContext>();
        RebuildIssues();
        InitializeFilterOptions();
        _isInitialized = true;
        ApplyFilters();
    }

    private void RebuildIssues()
    {
        _context.RefreshInput();
        _issues.Clear();
        _issues.AddRange(SchedulerDisplayText.BuildReadinessIssues(_context));
    }

    private void InitializeFilterOptions()
    {
        FillCombo(ReadinessSeverityFilterComboBox, _issues.Select(issue => issue.Severity));
        FillCombo(ReadinessRuleFilterComboBox, _issues.Select(issue => issue.RuleCode));
        FillCombo(ReadinessTargetTypeFilterComboBox, _issues.Select(issue => issue.TargetType));
        FillCombo(ReadinessStatusFilterComboBox, _issues.Select(issue => issue.Status));
    }

    private static void FillCombo(ComboBox comboBox, IEnumerable<string> values)
    {
        comboBox.Items.Clear();
        comboBox.Items.Add(new ComboBoxItem { Content = "전체" });
        foreach (var value in values.Distinct().OrderBy(value => value))
            comboBox.Items.Add(new ComboBoxItem { Content = value });
        comboBox.SelectedIndex = 0;
    }

    private static string ValueOf(ComboBox comboBox) =>
        (comboBox.SelectedItem as ComboBoxItem)?.Content?.ToString() ?? "전체";

    private void ApplyFilters()
    {
        if (!_isInitialized || _isApplyingFilters)
            return;

        try
        {
            _isApplyingFilters = true;
            RebuildIssues();

            var previousId = SelectedReadinessIssue?.Id;
            var rows = _issues.Where(MatchesFilters).OrderBy(row => row.RuleCode).ToList();

            FilteredReadinessIssues.Clear();
            foreach (var row in rows)
                FilteredReadinessIssues.Add(row);

            ReadinessIssueResultCountText.Text = $"전체 {_issues.Count}개 중 {FilteredReadinessIssues.Count}개 표시";

            var selected = FilteredReadinessIssues.FirstOrDefault(row => row.Id == previousId) ?? FilteredReadinessIssues.FirstOrDefault();
            _isRestoringSelection = true;
            SelectedReadinessIssue = selected;
            ReadinessIssueListView.SelectedItem = selected;
            _isRestoringSelection = false;

            ReadinessIssueListView.Visibility = FilteredReadinessIssues.Count == 0 ? Visibility.Collapsed : Visibility.Visible;
            ReadinessIssueEmptyState.Visibility = FilteredReadinessIssues.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
            UpdateDetailPanel();
        }
        finally
        {
            _isApplyingFilters = false;
        }
    }

    private bool MatchesFilters(ReadinessIssueDisplayRow row)
    {
        var saveFilter = ValueOf(ReadinessBlocksSaveFilterComboBox);
        var blocksSaveMatches = MockFilterHelper.IsAllOption(saveFilter)
            || (saveFilter == "저장 차단" ? row.BlocksSave : !row.BlocksSave);

        return MockFilterHelper.ContainsIgnoreCase(row.SearchText, ReadinessIssueSearchBox.Text)
            && (MockFilterHelper.IsAllOption(ValueOf(ReadinessSeverityFilterComboBox)) || row.Severity == ValueOf(ReadinessSeverityFilterComboBox))
            && (MockFilterHelper.IsAllOption(ValueOf(ReadinessRuleFilterComboBox)) || row.RuleCode == ValueOf(ReadinessRuleFilterComboBox))
            && (MockFilterHelper.IsAllOption(ValueOf(ReadinessTargetTypeFilterComboBox)) || row.TargetType == ValueOf(ReadinessTargetTypeFilterComboBox))
            && (MockFilterHelper.IsAllOption(ValueOf(ReadinessStatusFilterComboBox)) || row.Status == ValueOf(ReadinessStatusFilterComboBox))
            && blocksSaveMatches;
    }

    private void UpdateDetailPanel()
    {
        var row = SelectedReadinessIssue;
        ReadinessIssueDetailSelectionEmptyState.Visibility = row is null ? Visibility.Visible : Visibility.Collapsed;
        ReadinessIssueDetailContentPanel.Visibility = row is null ? Visibility.Collapsed : Visibility.Visible;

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
    }

    private void Search_TextChanged(AutoSuggestBox sender, AutoSuggestBoxTextChangedEventArgs args) => ApplyFilters();
    private void Filter_SelectionChanged(object sender, SelectionChangedEventArgs args) => ApplyFilters();

    private void Reset_Click(object sender, RoutedEventArgs args)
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

        ApplyFilters();
    }

    private void List_SelectionChanged(object sender, SelectionChangedEventArgs args)
    {
        if (_isApplyingFilters || _isRestoringSelection)
            return;

        SelectedReadinessIssue = ReadinessIssueListView.SelectedItem as ReadinessIssueDisplayRow;
        UpdateDetailPanel();
    }

    protected override void OnNavigatedTo(NavigationEventArgs args)
    {
        base.OnNavigatedTo(args);
        RebuildIssues();
        InitializeFilterOptions();
        ApplyFilters();
    }
}
