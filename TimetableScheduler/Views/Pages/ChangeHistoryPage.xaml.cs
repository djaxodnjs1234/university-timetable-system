using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using TimetableScheduler.Navigation;
using TimetableScheduler.Services;

namespace TimetableScheduler.Views.Pages;

public sealed partial class ChangeHistoryPage : Page
{
    private const string AllFilterOption = "전체 유형";

    private readonly SchedulerAppContext _context = App.GetRequiredService<SchedulerAppContext>();
    private readonly List<ChangeHistoryDisplayRow> _allRows = new();
    private bool _suppressFilterEvents;

    public ObservableCollection<ChangeHistoryDisplayRow> FilteredHistoryRows { get; } = new();

    public ChangeHistoryPage()
    {
        InitializeComponent();
        Render();
    }

    protected override void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        _context.RefreshWorkspace();
        Render();
    }

    private void Render()
    {
        var selectedId = _context.Selection.SelectedTimetable?.Id;
        var selected = _context.Workspace.SavedTimetables
            .FirstOrDefault(item => string.Equals(item.Id, selectedId, StringComparison.Ordinal));

        _allRows.Clear();
        if (selected is not null)
        {
            _context.Selection.SelectedTimetable = selected;
            foreach (var record in _context.BuildTimetableActivityHistory(selected.Id).Take(100))
                _allRows.Add(new ChangeHistoryDisplayRow(record));
        }

        PopulateCategoryFilter();
        ApplyFilters();
    }

    private void PopulateCategoryFilter()
    {
        var previous = HistoryCategoryFilterComboBox.SelectedItem as string;
        var options = new List<string> { AllFilterOption };
        options.AddRange(_allRows
            .Select(row => row.Category)
            .Where(category => !string.IsNullOrWhiteSpace(category))
            .Distinct(StringComparer.Ordinal)
            .OrderBy(category => category, StringComparer.Ordinal));

        _suppressFilterEvents = true;
        HistoryCategoryFilterComboBox.ItemsSource = options;
        HistoryCategoryFilterComboBox.SelectedItem = previous is not null && options.Contains(previous, StringComparer.Ordinal)
            ? previous
            : AllFilterOption;
        _suppressFilterEvents = false;
    }

    private void ApplyFilters()
    {
        // The period combo raises SelectionChanged while InitializeComponent is still
        // walking the tree, so the list and empty state below it do not exist yet.
        if (HistoryListView is null || HistoryEmptyState is null)
            return;

        var query = (HistorySearchBox.Text ?? string.Empty).Trim();
        var category = HistoryCategoryFilterComboBox.SelectedItem as string ?? AllFilterOption;
        var period = (HistoryPeriodFilterComboBox.SelectedItem as ComboBoxItem)?.Content as string ?? "전체 기간";
        var since = period switch
        {
            "오늘" => DateTime.Today,
            "최근 7일" => DateTime.Today.AddDays(-7),
            _ => DateTime.MinValue,
        };

        FilteredHistoryRows.Clear();
        foreach (var row in _allRows)
        {
            if (row.CreatedAt < since)
                continue;
            if (!string.Equals(category, AllFilterOption, StringComparison.Ordinal)
                && !string.Equals(row.Category, category, StringComparison.Ordinal))
                continue;
            if (query.Length > 0 && !row.MatchesQuery(query))
                continue;

            FilteredHistoryRows.Add(row);
        }

        var selectedName = _context.Selection.SelectedTimetable?.Name;
        HistorySummaryText.Text = selectedName is null
            ? "조회할 시간표가 없습니다."
            : $"{selectedName} · 전체 {_allRows.Count}건 중 {FilteredHistoryRows.Count}건 표시";
        HistoryListView.Visibility = FilteredHistoryRows.Count == 0 ? Visibility.Collapsed : Visibility.Visible;
        HistoryEmptyState.Visibility = FilteredHistoryRows.Count == 0 ? Visibility.Visible : Visibility.Collapsed;

        if (selectedName is null)
        {
            HistoryEmptyState.Title = "선택된 시간표가 없습니다";
            HistoryEmptyState.Description = "시간표 목록에서 시간표를 조회한 뒤 변경 이력을 열 수 있습니다.";
        }
        else if (_allRows.Count == 0)
        {
            HistoryEmptyState.Title = "변경 이력이 없습니다";
            HistoryEmptyState.Description = "이 시간표의 불러오기, 교수 추가, 수동 편집, 저장 기록이 여기에 표시됩니다.";
        }
        else
        {
            HistoryEmptyState.Title = "조건에 맞는 기록이 없습니다";
            HistoryEmptyState.Description = "검색어나 기간, 작업 유형 조건을 바꿔보세요.";
        }

        Bindings.Update();
    }

    private void HistorySearchBox_TextChanged(AutoSuggestBox sender, AutoSuggestBoxTextChangedEventArgs args)
    {
        if (args.Reason == AutoSuggestionBoxTextChangeReason.ProgrammaticChange)
            return;
        ApplyFilters();
    }

    private void HistoryFilter_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_suppressFilterEvents)
            return;
        ApplyFilters();
    }

    private void OpenHistoryItemButton_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: string actionTag })
            return;

        var (routeKey, timetableId) = ChangeHistoryDisplayRow.ParseActionTag(actionTag);
        if (!string.IsNullOrWhiteSpace(timetableId))
            _context.SelectSavedTimetable(timetableId);
        if (!string.IsNullOrWhiteSpace(routeKey))
            NavigationService.Instance.Navigate(routeKey);
    }
}

public sealed class ChangeHistoryDisplayRow
{
    private const char Separator = '|';

    public ChangeHistoryDisplayRow(SchedulerActivityRecord record)
    {
        CreatedAt = record.CreatedAt;
        Category = record.Category;
        Description = record.Description;
        TimetableName = record.Title;
        CreatedAtText = record.CreatedAt.ToString("yyyy-MM-dd HH:mm:ss");
        CategoryVariant = ResolveVariant(record.Category);
        ActionTag = $"{record.RouteKey ?? ""}{Separator}{record.TimetableId ?? ""}";
    }

    public DateTime CreatedAt { get; }
    public string Category { get; }
    public string Description { get; }
    public string TimetableName { get; }
    public string CreatedAtText { get; }
    public string CategoryVariant { get; }
    public string ActionTag { get; }

    public bool MatchesQuery(string query) =>
        Category.Contains(query, StringComparison.OrdinalIgnoreCase)
        || Description.Contains(query, StringComparison.OrdinalIgnoreCase)
        || TimetableName.Contains(query, StringComparison.OrdinalIgnoreCase)
        || CreatedAtText.Contains(query, StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Colours the badge by what the activity did, the way the reference separates
    /// additions, edits and removals.
    /// </summary>
    private static string ResolveVariant(string category) => category switch
    {
        "시간표 저장" or "교수 추가" => "Success",
        "수동 편집" => "Warning",
        "시간표 확정 취소" => "Error",
        "시간표 확정" or "시간표 불러오기" => "Info",
        _ => "Neutral",
    };

    public static (string RouteKey, string TimetableId) ParseActionTag(string actionTag)
    {
        var parts = actionTag.Split(Separator, 2);
        return (parts.ElementAtOrDefault(0) ?? "", parts.ElementAtOrDefault(1) ?? "");
    }
}
