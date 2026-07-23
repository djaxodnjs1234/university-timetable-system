using System.Collections.ObjectModel;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using TimetableScheduler.Services;

namespace TimetableScheduler.Views.Pages;

public sealed partial class ValidationReportPage : Page
{
    private readonly SchedulerAppContext _context = App.GetRequiredService<SchedulerAppContext>();
    private bool _isInitialized;
    private bool _isApplyingFilters;
    private bool _isRestoringSelection;

    public ObservableCollection<ReadinessIssueDisplayRow> FilteredValidationIssues { get; } = new();
    public ReadinessIssueDisplayRow? SelectedValidationIssue { get; private set; }

    public ValidationReportPage()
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
        var rows = SourceRows();
        SetOptions(ValidationSeverityFilterComboBox, rows.Select(row => row.Severity).Distinct().OrderBy(text => text));
        SetOptions(ValidationRuleFilterComboBox, rows.Select(row => row.RuleCode).Distinct().OrderBy(text => text));
        SetOptions(ValidationTargetTypeFilterComboBox, rows.Select(row => row.TargetType).Distinct().OrderBy(text => text));
        SetOptions(ValidationStatusFilterComboBox, rows.Select(row => row.Status).Distinct().OrderBy(text => text));
    }

    private IReadOnlyList<ReadinessIssueDisplayRow> SourceRows() =>
        _context.GetReadinessIssues();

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
            var previous = SelectedValidationIssue?.Id;
            var rows = SourceRows();

            ValidationErrorCountText.Text = rows.Count(row => row.BlocksSave).ToString();
            ValidationWarningCountText.Text = rows.Count(row => !row.BlocksSave && row.RuleCode != "READY").ToString();
            ValidationInfoCountText.Text = rows.Count(row => row.RuleCode == "READY").ToString();
            ValidationBlocksSaveCountText.Text = rows.Count(row => row.BlocksSave).ToString();

            var query = rows.Where(row =>
                Contains(row.SearchText, ValidationSearchBox.Text)
                && (IsAll(V(ValidationSeverityFilterComboBox)) || row.Severity == V(ValidationSeverityFilterComboBox))
                && (IsAll(V(ValidationRuleFilterComboBox)) || row.RuleCode == V(ValidationRuleFilterComboBox))
                && (IsAll(V(ValidationTargetTypeFilterComboBox)) || row.TargetType == V(ValidationTargetTypeFilterComboBox))
                && (IsAll(V(ValidationStatusFilterComboBox)) || row.Status == V(ValidationStatusFilterComboBox))
                && MatchesBlocked(row.BlocksSave, V(ValidationBlocksSaveFilterComboBox)));

            FilteredValidationIssues.Clear();
            foreach (var row in query)
                FilteredValidationIssues.Add(row);

            ValidationResultCountText.Text = $"전체 {rows.Count}개 중 {FilteredValidationIssues.Count}개 표시";
            var selected = FilteredValidationIssues.FirstOrDefault(row => row.Id == previous)
                ?? FilteredValidationIssues.FirstOrDefault();
            _isRestoringSelection = true;
            SelectedValidationIssue = selected;
            ValidationIssueListView.SelectedItem = selected;
            _isRestoringSelection = false;

            ValidationIssueListView.Visibility = FilteredValidationIssues.Count == 0
                ? Microsoft.UI.Xaml.Visibility.Collapsed
                : Microsoft.UI.Xaml.Visibility.Visible;
            ValidationIssueEmptyState.Visibility = FilteredValidationIssues.Count == 0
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
        var row = SelectedValidationIssue;
        ValidationIssueDetailSelectionEmptyState.Visibility = row is null
            ? Microsoft.UI.Xaml.Visibility.Visible
            : Microsoft.UI.Xaml.Visibility.Collapsed;
        ValidationIssueDetailContentPanel.Visibility = row is null
            ? Microsoft.UI.Xaml.Visibility.Collapsed
            : Microsoft.UI.Xaml.Visibility.Visible;

        if (row is null)
            return;

        ValidationIssueDetailName.Text = row.Title;
        ValidationIssueDetailInfo.Text =
            $"{row.Severity} · {row.RuleCode}\n" +
            $"{row.TargetType}: {row.TargetDisplay}\n" +
            $"{row.LocationDisplay}\n" +
            $"{row.Description}\n" +
            $"해결 방법: {row.ResolutionHint}\n" +
            $"{(row.BlocksSave ? "저장 차단" : "저장 가능")} · {row.Status}";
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
        ValidationSearchBox.Text = "";
        foreach (var comboBox in new[]
                 {
                     ValidationSeverityFilterComboBox,
                     ValidationRuleFilterComboBox,
                     ValidationTargetTypeFilterComboBox,
                     ValidationStatusFilterComboBox,
                     ValidationBlocksSaveFilterComboBox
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

        SelectedValidationIssue = ValidationIssueListView.SelectedItem as ReadinessIssueDisplayRow;
        Detail();
    }
}
