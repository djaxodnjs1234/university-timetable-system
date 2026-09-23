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
        ApplyFilters();
    }

    private void ApplyFilters()
    {
        if (!_isInitialized || _isApplyingFilters)
            return;

        try
        {
            _isApplyingFilters = true;
            var previous = SelectedRule?.Id;
            var rows = BuildCatalogRules();
            var query = rows.Where(row => Contains(row.SearchText, RuleSearchBox.Text));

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
            IsEnabled = rule.Enabled,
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
        RuleDetailDescription.Text = row.Description;
        RuleDetailCategoryBadge.Value = row.CategoryLabel;
        RuleDetailCategoryBadge.Variant = row.CategoryVariant;
        RuleDetailWeightText.Text = row.WeightDisplay;
        // 필수 is what the 유형 badge above already says, and 적용 is what 활성 says. One fact, once.
        RuleDetailStateText.Text = row.EnabledLabel;
        RuleDetailConditionText.Text =
            "이 규칙은 현재 DB 입력값과 자동 편성 옵션을 기준으로 표시됩니다. "
            + "읽기 전용이며 자동 편성과 최종 검증에 동일하게 적용됩니다.";
        RuleDetailSourceText.Text = string.IsNullOrWhiteSpace(row.Source) ? "-" : row.Source;
    }

    private static bool Contains(string? source, string? query) =>
        string.IsNullOrWhiteSpace(query)
        || source?.Contains(query.Trim(), StringComparison.CurrentCultureIgnoreCase) == true;

    private void RuleSearchBox_TextChanged(AutoSuggestBox sender, AutoSuggestBoxTextChangedEventArgs args) =>
        ApplyFilters();

    private void RuleListView_SelectionChanged(object sender, SelectionChangedEventArgs args)
    {
        if (_isApplyingFilters || _isRestoringSelection)
            return;

        SelectedRule = RuleListView.SelectedItem as RuleDisplayRow;
        UpdateDetailPanel();
    }
}
