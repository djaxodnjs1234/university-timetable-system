using System.Collections.ObjectModel;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using TimetableScheduler.Navigation;
using TimetableScheduler.Services;
using TimetableScheduler.ViewModel.Pages;

namespace TimetableScheduler.Views.Pages;

public sealed partial class SolutionComparisonPage : Page
{
    private readonly SchedulerAppContext _context = App.GetRequiredService<SchedulerAppContext>();
    private bool _isInitialized;
    private bool _isApplyingFilters;
    private bool _isRestoringSelection;
    private readonly Dictionary<SolutionCardViewModel, SolutionDisplayRow> _rowCache = new();
    private long _rowCacheRevision = -1;

    public ObservableCollection<SolutionDisplayRow> FilteredSolutions { get; } = new();
    public SolutionDisplayRow? SelectedSolution { get; private set; }

    public SolutionComparisonPage()
    {
        InitializeComponent();
        SizeChanged += (_, args) => ApplyResponsiveLayout(args.NewSize.Width);
        _isInitialized = true;
        Apply();
    }

    protected override void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        if (_context.Results.Solutions.Count == 0)
            _context.RestoreLatestSchedulingRun();
        Apply();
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
            var previous = SelectedSolution?.Rank;
            var workspace = _context.Workspace;
            if (_rowCacheRevision != workspace.Revision)
            {
                _rowCache.Clear();
                _rowCacheRevision = workspace.Revision;
            }

            var snapshot = _context.Results.CurrentSnapshot;
            var source = _context.Results.SolutionCards
                .Select(card =>
                {
                    if (_rowCache.TryGetValue(card, out var cached))
                        return cached;

                    var row = new SolutionDisplayRow(card, workspace, snapshot);
                    _rowCache[card] = row;
                    return row;
                })
                .ToList();

            ComparisonTotalMetric.Value = source.Count.ToString();
            ComparisonErrorFreeMetric.Value = source.Count(row => row.HardErrorCount == 0).ToString();
            ComparisonRecommendedMetric.Value = source.Count(row => row.IsRecommended).ToString();
            ComparisonBestScoreMetric.Value = source.Count == 0
                ? "-"
                : source.Max(row => row.TotalScore).ToString("0.###");

            var query = source.Where(row =>
                Contains(row.SearchText, SolutionSearchBox.Text)
                && (!RecommendedOnlyToggle.IsOn || row.IsRecommended)
                && (!ErrorFreeOnlyToggle.IsOn || row.HardErrorCount == 0)
                && (!KeptOnlyToggle.IsOn || row.IsKept)
                && (!SelectedOnlyToggle.IsOn || row.IsSelected)
                && MatchWarning(row.WarningCount));

            query = Sort(query);

            FilteredSolutions.Clear();
            foreach (var row in query)
                FilteredSolutions.Add(row);

            SolutionResultCountText.Text = $"전체 {source.Count}개 중 {FilteredSolutions.Count}개 표시";
            SelectedSolution = FilteredSolutions.FirstOrDefault(row => row.Rank == previous)
                ?? FilteredSolutions.FirstOrDefault(row => row.Card.Solution == _context.Results.SelectedSolution)
                ?? FilteredSolutions.FirstOrDefault();
            _isRestoringSelection = true;
            SolutionListView.SelectedItem = SelectedSolution;
            _isRestoringSelection = false;

            if (SelectedSolution is not null)
                _context.Results.SelectedSolution = SelectedSolution.Card.Solution;

            SolutionListView.Visibility = FilteredSolutions.Count == 0
                ? Microsoft.UI.Xaml.Visibility.Collapsed
                : Microsoft.UI.Xaml.Visibility.Visible;
            SolutionEmptyState.Visibility = FilteredSolutions.Count == 0
                ? Microsoft.UI.Xaml.Visibility.Visible
                : Microsoft.UI.Xaml.Visibility.Collapsed;
            Detail();
        }
        finally
        {
            _isApplyingFilters = false;
        }
    }

    private IEnumerable<SolutionDisplayRow> Sort(IEnumerable<SolutionDisplayRow> query)
    {
        var sort = V(SolutionSortComboBox);
        if (sort.Contains("낮", StringComparison.CurrentCultureIgnoreCase))
            return query.OrderBy(row => row.TotalScore).ThenBy(row => row.Rank);
        if (sort.Contains("경고", StringComparison.CurrentCultureIgnoreCase))
            return query.OrderBy(row => row.WarningCount).ThenBy(row => row.Rank);
        if (sort.Contains("높", StringComparison.CurrentCultureIgnoreCase)
            || sort.Contains("점수", StringComparison.CurrentCultureIgnoreCase))
            return query.OrderByDescending(row => row.TotalScore).ThenBy(row => row.Rank);

        return query.OrderBy(row => row.Rank);
    }

    private bool MatchWarning(int count)
    {
        var value = V(SolutionWarningFilterComboBox);
        if (IsAll(value))
            return true;

        return value switch
        {
            not null when value.StartsWith("0", StringComparison.Ordinal) => count == 0,
            not null when value.StartsWith("1", StringComparison.Ordinal) => count is >= 1 and <= 2,
            not null when value.StartsWith("3", StringComparison.Ordinal) => count is >= 3 and <= 5,
            not null when value.Contains("6", StringComparison.Ordinal) => count >= 6,
            _ => true,
        };
    }

    private void Detail()
    {
        var row = SelectedSolution;
        SolutionDetailSelectionEmptyState.Visibility = row is null
            ? Microsoft.UI.Xaml.Visibility.Visible
            : Microsoft.UI.Xaml.Visibility.Collapsed;
        SolutionDetailContentPanel.Visibility = row is null
            ? Microsoft.UI.Xaml.Visibility.Collapsed
            : Microsoft.UI.Xaml.Visibility.Visible;

        if (row is null)
        {
            OpenSolutionPreviewButton.IsEnabled = false;
            PromoteCandidateButton.IsEnabled = false;
            ToolTipService.SetToolTip(OpenSolutionPreviewButton, "후보를 선택하면 미리보기를 열 수 있습니다.");
            return;
        }

        SolutionDetailName.Text = $"후보 {row.Rank} · {row.Id}";
        SolutionDetailInfo.Text =
            $"점수 {row.TotalScore}\n" +
            $"Hard 오류 {row.HardErrorCount} · 경고 {row.WarningCount}\n" +
            $"수업 배정 {row.AssignmentCount}개\n" +
            $"추천 {(row.IsRecommended ? "예" : "아니오")} · 보관 {(row.IsKept ? "예" : "아니오")} · 선택됨 {(row.IsSelected ? "예" : "아니오")}\n" +
            row.Summary;
        OpenSolutionPreviewButton.IsEnabled = true;
        PromoteCandidateButton.IsEnabled = _context.CurrentSchedulingRun?.Run.SavedTimetableId is null;
        ToolTipService.SetToolTip(OpenSolutionPreviewButton, "선택한 후보의 시간표를 확인합니다.");
    }

    private static bool Contains(string? source, string? query) =>
        string.IsNullOrWhiteSpace(query)
        || source?.Contains(query.Trim(), StringComparison.CurrentCultureIgnoreCase) == true;

    private static bool IsAll(string? value) =>
        string.IsNullOrWhiteSpace(value)
        || value.Contains("전체", StringComparison.CurrentCultureIgnoreCase)
        || value.Contains("모든", StringComparison.CurrentCultureIgnoreCase);

    private void Search_TextChanged(AutoSuggestBox sender, AutoSuggestBoxTextChangedEventArgs args) =>
        Apply();

    private void Toggle_Toggled(object sender, Microsoft.UI.Xaml.RoutedEventArgs args) =>
        Apply();

    private void Filter_SelectionChanged(object sender, SelectionChangedEventArgs args) =>
        Apply();

    private void Reset_Click(object sender, Microsoft.UI.Xaml.RoutedEventArgs args)
    {
        SolutionSearchBox.Text = "";
        RecommendedOnlyToggle.IsOn = false;
        ErrorFreeOnlyToggle.IsOn = false;
        KeptOnlyToggle.IsOn = false;
        SelectedOnlyToggle.IsOn = false;
        SolutionWarningFilterComboBox.SelectedIndex = 0;
        SolutionSortComboBox.SelectedIndex = 0;
        Apply();
    }

    private void List_SelectionChanged(object sender, SelectionChangedEventArgs args)
    {
        if (_isApplyingFilters || _isRestoringSelection)
            return;

        SelectedSolution = SolutionListView.SelectedItem as SolutionDisplayRow;
        if (SelectedSolution is not null)
            _context.Results.SelectedSolution = SelectedSolution.Card.Solution;
        Detail();
    }

    private void OpenSolutionPreviewButton_Click(object sender, Microsoft.UI.Xaml.RoutedEventArgs e)
    {
        if (SelectedSolution is not null)
            NavigationService.Instance.Navigate(AppRoute.SolutionPreview);
    }

    private void ApplyResponsiveLayout(double width)
    {
        ComparisonStepIndicator.SetAvailableWidth(width);
        var narrow = width < 980;
        ComparisonMetricColumn3.Width = narrow ? new GridLength(0) : new GridLength(1, GridUnitType.Star);
        ComparisonMetricColumn4.Width = narrow ? new GridLength(0) : new GridLength(1, GridUnitType.Star);
        Grid.SetRow(ComparisonRecommendedMetric, narrow ? 1 : 0);
        Grid.SetColumn(ComparisonRecommendedMetric, narrow ? 0 : 2);
        Grid.SetRow(ComparisonBestScoreMetric, narrow ? 1 : 0);
        Grid.SetColumn(ComparisonBestScoreMetric, narrow ? 1 : 3);
        ComparisonDetailColumn.Width = narrow ? new GridLength(0) : new GridLength(2, GridUnitType.Star);
        Grid.SetRow(SolutionDetailPanel, narrow ? 1 : 0);
        Grid.SetColumn(SolutionDetailPanel, narrow ? 0 : 1);
        SolutionDetailPanel.Margin = narrow ? new Thickness(0, 16, 0, 0) : new Thickness(0);
    }

    private void PromoteCandidateButton_Click(object sender, Microsoft.UI.Xaml.RoutedEventArgs e)
    {
        var record = _context.PromoteSelectedCandidate();
        if (record is null)
        {
            PromotionStatusText.Text = "시간표로 만들 후보를 선택하세요.";
            return;
        }
        PromotionStatusText.Text = $"{record.Name} 및 버전 1을 생성했습니다.";
        PromoteCandidateButton.IsEnabled = false;
    }
}
