using System.Collections.ObjectModel;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using TimetableScheduler.Services;
using TimetableScheduler.ViewModel;

namespace TimetableScheduler.Views.Pages;

public sealed partial class SchedulingRulesPage : Page
{
    private readonly SchedulerAppContext _context = App.GetRequiredService<SchedulerAppContext>();
    private bool _isInitialized;
    private bool _isApplyingFilters;
    private bool _isRestoringSelection;

    public ObservableCollection<RuleDisplayRow> FilteredRules { get; } = new();
    public RuleDisplayRow? SelectedRule { get; private set; }

    public SchedulingRulesPage()
    {
        InitializeComponent();
        NavigationIntent.Attach(this);
        InitializeFilterOptions();
        _isInitialized = true;
        ApplyFilters();
    }

    protected override void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        ReturnToProjectReadinessButton.Visibility = _context.IsTimetableCreationWorkflowActive
            ? Microsoft.UI.Xaml.Visibility.Visible
            : Microsoft.UI.Xaml.Visibility.Collapsed;
        _context.RefreshWorkspace();
        InitializeFilterOptions();
        ApplyFilters();
    }

    private void InitializeFilterOptions()
    {
        var rows = BuildCatalogRules();
        SetOptions(RuleCategoryFilterComboBox, rows.Select(row => row.Category).Distinct().OrderBy(text => text));
        SetOptions(RuleSeverityFilterComboBox, rows.Select(row => row.Severity).Distinct().OrderBy(text => text));
        SetOptions(RuleStatusFilterComboBox, rows.Select(row => row.Status).Distinct().OrderBy(text => text));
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

    private void ApplyFilters()
    {
        if (!_isInitialized || _isApplyingFilters)
            return;

        try
        {
            _isApplyingFilters = true;
            var previous = SelectedRule?.Id;
            var rows = BuildCatalogRules();
            var query = rows.Where(row =>
                Contains(row.SearchText, RuleSearchBox.Text)
                && (IsAll(V(RuleCategoryFilterComboBox)) || row.Category == V(RuleCategoryFilterComboBox))
                && (IsAll(V(RuleSeverityFilterComboBox)) || row.Severity == V(RuleSeverityFilterComboBox))
                && MatchesBoolean(row.IsEnabled, V(RuleEnabledFilterComboBox))
                && MatchesRequired(row.IsRequired, V(RuleRequiredFilterComboBox))
                && (IsAll(V(RuleStatusFilterComboBox)) || row.Status == V(RuleStatusFilterComboBox)));

            FilteredRules.Clear();
            foreach (var row in query.OrderBy(row => row.Code))
                FilteredRules.Add(row);

            RuleResultCountText.Text = $"전체 {rows.Count}개 중 {FilteredRules.Count}개 표시";

            var selected = FilteredRules.FirstOrDefault(row => row.Id == previous)
                ?? FilteredRules.FirstOrDefault();
            _isRestoringSelection = true;
            SelectedRule = selected;
            RuleListView.SelectedItem = selected;
            _isRestoringSelection = false;

            RuleListView.Visibility = FilteredRules.Count == 0
                ? Microsoft.UI.Xaml.Visibility.Collapsed
                : Microsoft.UI.Xaml.Visibility.Visible;
            RuleEmptyState.Visibility = FilteredRules.Count == 0
                ? Microsoft.UI.Xaml.Visibility.Visible
                : Microsoft.UI.Xaml.Visibility.Collapsed;
            UpdateDetailPanel();
        }
        finally
        {
            _isApplyingFilters = false;
        }
    }

    private IReadOnlyList<RuleDisplayRow> BuildCatalogRules() =>
        SchedulingRuleCatalog.Create().Select(rule => new RuleDisplayRow
        {
            Id = rule.Id,
            Code = rule.Id,
            Name = rule.Name,
            Description = rule.Description,
            Category = rule.Type,
            Severity = rule.Type == "Hard" ? "오류" : rule.Type == "Soft" ? "선호" : "정책",
            IsEnabled = rule.Enabled,
            IsRequired = rule.Type == "Hard",
            Weight = rule.Weight,
            Source = rule.Source,
            Status = rule.Enabled ? "적용" : "비활성"
        }).ToList();

    private void UpdateDetailPanel()
    {
        var row = SelectedRule;
        RuleDetailSelectionEmptyState.Visibility = row is null
            ? Microsoft.UI.Xaml.Visibility.Visible
            : Microsoft.UI.Xaml.Visibility.Collapsed;
        RuleDetailContentPanel.Visibility = row is null
            ? Microsoft.UI.Xaml.Visibility.Collapsed
            : Microsoft.UI.Xaml.Visibility.Visible;

        if (row is null)
            return;

        RuleDetailName.Text = $"{row.Code} · {row.Name}";
        RuleDetailInfo.Text =
            $"{row.Category} · {row.Severity}\n" +
            $"{row.Description}\n" +
            $"{(row.IsRequired ? "필수" : "선택")} · {(row.IsEnabled ? "활성" : "비활성")} · 가중치 {row.WeightDisplay}\n" +
            $"출처: {row.Source}\n" +
            $"상태: {row.Status}\n" +
            "이 규칙은 현재 DB 입력값과 자동 편성 옵션을 기준으로 표시됩니다.";
    }

    private void ResetFilters()
    {
        RuleSearchBox.Text = "";
        foreach (var comboBox in new[]
                 {
                     RuleCategoryFilterComboBox,
                     RuleSeverityFilterComboBox,
                     RuleEnabledFilterComboBox,
                     RuleRequiredFilterComboBox,
                     RuleStatusFilterComboBox
                 })
        {
            comboBox.SelectedIndex = 0;
        }
        ApplyFilters();
    }

    private static bool Contains(string? source, string? query) =>
        string.IsNullOrWhiteSpace(query)
        || source?.Contains(query.Trim(), StringComparison.CurrentCultureIgnoreCase) == true;

    private static bool IsAll(string? value) =>
        string.IsNullOrWhiteSpace(value)
        || value.Contains("전체", StringComparison.CurrentCultureIgnoreCase)
        || value.Contains("모든", StringComparison.CurrentCultureIgnoreCase)
        || value.Equals("all", StringComparison.CurrentCultureIgnoreCase);

    private static bool MatchesRequired(bool actual, string? option)
    {
        if (IsAll(option))
            return true;

        return option switch
        {
            not null when option.Contains("필수", StringComparison.CurrentCultureIgnoreCase) => actual,
            not null when option.Contains("선택", StringComparison.CurrentCultureIgnoreCase) => !actual,
            _ => true,
        };
    }

    private static bool MatchesBoolean(bool actual, string? option)
    {
        if (IsAll(option))
            return true;

        return option switch
        {
            not null when option.Contains("예", StringComparison.CurrentCultureIgnoreCase)
                || option.Contains("있음", StringComparison.CurrentCultureIgnoreCase)
                || option.Contains("활성", StringComparison.CurrentCultureIgnoreCase) => actual,
            not null when option.Contains("아니오", StringComparison.CurrentCultureIgnoreCase)
                || option.Contains("없음", StringComparison.CurrentCultureIgnoreCase)
                || option.Contains("비활성", StringComparison.CurrentCultureIgnoreCase) => !actual,
            _ => true,
        };
    }

    private void RuleSearchBox_TextChanged(AutoSuggestBox sender, AutoSuggestBoxTextChangedEventArgs args) =>
        ApplyFilters();

    private void RuleFilter_SelectionChanged(object sender, SelectionChangedEventArgs args) =>
        ApplyFilters();

    private void ResetRuleFiltersButton_Click(object sender, Microsoft.UI.Xaml.RoutedEventArgs args) =>
        ResetFilters();

    private void RuleListView_SelectionChanged(object sender, SelectionChangedEventArgs args)
    {
        if (_isApplyingFilters || _isRestoringSelection)
            return;

        SelectedRule = RuleListView.SelectedItem as RuleDisplayRow;
        UpdateDetailPanel();
    }
}
