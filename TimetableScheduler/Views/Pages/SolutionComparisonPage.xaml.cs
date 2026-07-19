using System.Collections.ObjectModel;
using System.Linq;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using TimetableScheduler.Navigation;
using TimetableScheduler.Services;
using TimetableScheduler.Utilities;

namespace TimetableScheduler.Views.Pages;

public sealed partial class SolutionComparisonPage : Page
{
    private readonly SchedulerAppContext _context;
    private bool _isInitialized;
    private bool _isApplyingFilters;
    private bool _isRestoringSelection;

    public ObservableCollection<SolutionDisplayRow> FilteredSolutions { get; } = new();
    public SolutionDisplayRow? SelectedSolution { get; private set; }

    public SolutionComparisonPage()
    {
        InitializeComponent();
        _context = App.GetRequiredService<SchedulerAppContext>();
        AddDetailActions();
        _isInitialized = true;
        Apply();
    }

    private void AddDetailActions()
    {
        var actions = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        var keepButton = CreateActionButton("후보 보관", "SecondaryButtonStyle");
        keepButton.Click += KeepButton_Click;
        var previewButton = CreateActionButton("미리보기", "OutlineButtonStyle");
        previewButton.Click += PreviewButton_Click;
        var savedButton = CreateActionButton("저장 목록", "GhostButtonStyle");
        savedButton.Click += SavedButton_Click;

        actions.Children.Add(keepButton);
        actions.Children.Add(previewButton);
        actions.Children.Add(savedButton);
        SolutionDetailContentPanel.Children.Add(actions);
    }

    private static Button CreateActionButton(string content, string styleKey)
    {
        var button = new Button { Content = content };
        if (Application.Current.Resources.TryGetValue(styleKey, out var style) && style is Style typedStyle)
            button.Style = typedStyle;
        return button;
    }

    private static string ValueOf(ComboBox comboBox) =>
        (comboBox.SelectedItem as ComboBoxItem)?.Content?.ToString() ?? "전체";

    private void Apply()
    {
        if (!_isInitialized || _isApplyingFilters)
            return;

        try
        {
            _isApplyingFilters = true;
            var previousId = SelectedSolution?.Id;
            var source = _context.Results.SolutionCards
                .Select(card => new SolutionDisplayRow(card, _context.Workspace))
                .ToList();

            var query = source
                .Where(MatchesFilters);

            query = ValueOf(SolutionSortComboBox) switch
            {
                "종합 점수 높은 순" => query.OrderByDescending(row => row.TotalScore).ThenBy(row => row.Rank),
                "종합 점수 낮은 순" => query.OrderBy(row => row.TotalScore).ThenBy(row => row.Rank),
                _ => query.OrderBy(row => row.Rank)
            };

            FilteredSolutions.Clear();
            foreach (var row in query)
                FilteredSolutions.Add(row);

            SolutionResultCountText.Text = $"전체 {source.Count}개 중 {FilteredSolutions.Count}개 표시";

            var selected = FilteredSolutions.FirstOrDefault(row => row.Id == previousId) ?? FilteredSolutions.FirstOrDefault();
            _isRestoringSelection = true;
            SelectedSolution = selected;
            SolutionListView.SelectedItem = selected;
            _isRestoringSelection = false;
            if (selected is not null)
                _context.Results.SelectedSolution = selected.Card.Solution;

            SolutionListView.Visibility = FilteredSolutions.Count == 0 ? Visibility.Collapsed : Visibility.Visible;
            SolutionEmptyState.Visibility = FilteredSolutions.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
            Detail();
        }
        finally
        {
            _isApplyingFilters = false;
        }
    }

    private bool MatchesFilters(SolutionDisplayRow row)
    {
        return MockFilterHelper.ContainsIgnoreCase(row.SearchText, SolutionSearchBox.Text)
            && (!RecommendedOnlyToggle.IsOn || row.IsRecommended)
            && (!ErrorFreeOnlyToggle.IsOn || row.WarningCount == 0)
            && (!KeptOnlyToggle.IsOn || row.IsKept)
            && (!SelectedOnlyToggle.IsOn || row.IsSelected)
            && MatchWarning(row.WarningCount);
    }

    private bool MatchWarning(int count) => ValueOf(SolutionWarningFilterComboBox) switch
    {
        "0개" => count == 0,
        "1~2개" => count is >= 1 and <= 2,
        "3~5개" => count is >= 3 and <= 5,
        "6개 이상" => count >= 6,
        _ => true
    };

    private void Detail()
    {
        var row = SelectedSolution;
        SolutionDetailSelectionEmptyState.Visibility = row is null ? Visibility.Visible : Visibility.Collapsed;
        SolutionDetailContentPanel.Visibility = row is null ? Visibility.Collapsed : Visibility.Visible;

        if (row is null)
            return;

        var score = row.Card.Solution.Score;
        SolutionDetailName.Text = $"{row.Id} · 점수 {row.TotalScore}";
        SolutionDetailInfo.Text =
            $"{row.Summary}\n" +
            $"SC01 {score.Sc01:0.###} · SC02 {score.Sc02:0.###} · SC03 {score.Sc03:0.###} · SC04 {score.Sc04:0.###}\n" +
            $"추천 {(row.IsRecommended ? "예" : "아니오")} · 보관 {(row.IsKept ? "예" : "아니오")} · 선택됨 {(row.IsSelected ? "예" : "아니오")}\n" +
            $"배정 행 {row.Assignments.Count}개";
    }

    private void KeepButton_Click(object sender, RoutedEventArgs args)
    {
        if (SelectedSolution is null)
            return;

        if (_context.Results.KeepSolutionCommand.CanExecute(SelectedSolution.Card))
            _context.Results.KeepSolutionCommand.Execute(SelectedSolution.Card);

        _context.RefreshSelection();
        Apply();
    }

    private void PreviewButton_Click(object sender, RoutedEventArgs args)
    {
        if (SelectedSolution is not null)
            _context.Results.SelectedSolution = SelectedSolution.Card.Solution;
        NavigationService.Instance.Navigate(AppRoute.SolutionPreview);
    }

    private void SavedButton_Click(object sender, RoutedEventArgs args) => NavigationService.Instance.Navigate(AppRoute.SavedTimetable);
    private void Search_TextChanged(AutoSuggestBox sender, AutoSuggestBoxTextChangedEventArgs args) => Apply();
    private void Toggle_Toggled(object sender, RoutedEventArgs args) => Apply();
    private void Filter_SelectionChanged(object sender, SelectionChangedEventArgs args) => Apply();

    private void Reset_Click(object sender, RoutedEventArgs args)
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

    protected override void OnNavigatedTo(NavigationEventArgs args)
    {
        base.OnNavigatedTo(args);
        Apply();
    }
}
