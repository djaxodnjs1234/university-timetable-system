using System.Collections.ObjectModel;
using System.Linq;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using TimetableScheduler.Services;
using TimetableScheduler.Utilities;

namespace TimetableScheduler.Views.Pages;

public sealed partial class SchedulingRulesPage : Page
{
    private readonly SchedulerAppContext _context;
    private readonly List<RuleDisplayRow> _rules = new();
    private bool _isInitialized;
    private bool _isApplyingFilters;
    private bool _isRestoringSelection;

    public ObservableCollection<RuleDisplayRow> FilteredRules { get; } = new();
    public RuleDisplayRow? SelectedRule { get; private set; }

    public SchedulingRulesPage()
    {
        InitializeComponent();
        _context = App.GetRequiredService<SchedulerAppContext>();
        RebuildRules();
        InitializeFilterOptions();
        _isInitialized = true;
        ApplyFilters();
    }

    private void RebuildRules()
    {
        _rules.Clear();
        _rules.AddRange(SchedulerDisplayText.BuildRules(_context));
    }

    private void InitializeFilterOptions()
    {
        FillCombo(RuleCategoryFilterComboBox, _rules.Select(rule => rule.Category));
        FillCombo(RuleSeverityFilterComboBox, _rules.Select(rule => rule.Severity));
        FillCombo(RuleStatusFilterComboBox, _rules.Select(rule => rule.Status));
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
            RebuildRules();

            var previousId = SelectedRule?.Id;
            var rows = _rules.Where(MatchesFilters).OrderBy(row => row.Code).ToList();

            FilteredRules.Clear();
            foreach (var row in rows)
                FilteredRules.Add(row);

            RuleResultCountText.Text = $"전체 {_rules.Count}개 중 {FilteredRules.Count}개 표시";

            var selected = FilteredRules.FirstOrDefault(row => row.Id == previousId) ?? FilteredRules.FirstOrDefault();
            _isRestoringSelection = true;
            SelectedRule = selected;
            RuleListView.SelectedItem = selected;
            _isRestoringSelection = false;

            RuleListView.Visibility = FilteredRules.Count == 0 ? Visibility.Collapsed : Visibility.Visible;
            RuleEmptyState.Visibility = FilteredRules.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
            UpdateDetailPanel();
        }
        finally
        {
            _isApplyingFilters = false;
        }
    }

    private bool MatchesFilters(RuleDisplayRow row)
    {
        return MockFilterHelper.ContainsIgnoreCase(row.SearchText, RuleSearchBox.Text)
            && (MockFilterHelper.IsAllOption(ValueOf(RuleCategoryFilterComboBox)) || row.Category == ValueOf(RuleCategoryFilterComboBox))
            && (MockFilterHelper.IsAllOption(ValueOf(RuleSeverityFilterComboBox)) || row.Severity == ValueOf(RuleSeverityFilterComboBox))
            && MockFilterHelper.MatchesBooleanOption(row.IsEnabled, ValueOf(RuleEnabledFilterComboBox))
            && (MockFilterHelper.IsAllOption(ValueOf(RuleRequiredFilterComboBox)) || (ValueOf(RuleRequiredFilterComboBox) == "필수" ? row.IsRequired : !row.IsRequired))
            && (MockFilterHelper.IsAllOption(ValueOf(RuleStatusFilterComboBox)) || row.Status == ValueOf(RuleStatusFilterComboBox));
    }

    private void UpdateDetailPanel()
    {
        var row = SelectedRule;
        RuleDetailSelectionEmptyState.Visibility = row is null ? Visibility.Visible : Visibility.Collapsed;
        RuleDetailContentPanel.Visibility = row is null ? Visibility.Collapsed : Visibility.Visible;

        if (row is null)
            return;

        RuleDetailName.Text = $"{row.Code} · {row.Name}";
        RuleDetailInfo.Text =
            $"{row.Category} · {row.Severity}\n" +
            $"{row.Description}\n" +
            $"{(row.IsRequired ? "필수" : "선택")} · {(row.IsEnabled ? "활성" : "비활성")} · 가중치 {row.Weight}\n" +
            $"상태: {row.Status}\n" +
            "이 규칙은 WPF 자동 편성/검증 흐름에서 사용하는 실제 조건을 요약한 읽기 전용 목록입니다.";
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

    private void RuleSearchBox_TextChanged(AutoSuggestBox sender, AutoSuggestBoxTextChangedEventArgs args) => ApplyFilters();
    private void RuleFilter_SelectionChanged(object sender, SelectionChangedEventArgs args) => ApplyFilters();
    private void ResetRuleFiltersButton_Click(object sender, RoutedEventArgs args) => ResetFilters();

    private void RuleListView_SelectionChanged(object sender, SelectionChangedEventArgs args)
    {
        if (_isApplyingFilters || _isRestoringSelection)
            return;

        SelectedRule = RuleListView.SelectedItem as RuleDisplayRow;
        UpdateDetailPanel();
    }

    protected override void OnNavigatedTo(NavigationEventArgs args)
    {
        base.OnNavigatedTo(args);
        RebuildRules();
        InitializeFilterOptions();
        ApplyFilters();
    }
}
