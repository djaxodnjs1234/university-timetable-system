using System;
using System.Collections.ObjectModel;
using System.Linq;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using TimetableScheduler.Data;
using TimetableScheduler.Navigation;
using TimetableScheduler.Services;

namespace TimetableScheduler.Views.Pages;

public sealed partial class ChangeHistoryPage : Page
{
    private readonly SchedulerAppContext _context = App.GetRequiredService<SchedulerAppContext>();
    private bool _isRendering;

    public ObservableCollection<ChangeHistoryDisplayRow> HistoryRows { get; } = new();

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
        _isRendering = true;
        try
        {
            var timetables = _context.Workspace.SavedTimetables.ToList();
            var selectedId = (HistoryTimetableComboBox.SelectedItem as SavedTimetableRecord)?.Id
                ?? _context.Selection.SelectedTimetable?.Id;
            HistoryTimetableComboBox.ItemsSource = timetables;
            var selected = timetables.FirstOrDefault(item => string.Equals(item.Id, selectedId, StringComparison.Ordinal))
                ?? timetables.FirstOrDefault();
            HistoryTimetableComboBox.SelectedItem = selected;

            HistoryRows.Clear();
            if (selected is not null)
            {
                _context.Selection.SelectedTimetable = selected;
                foreach (var record in _context.BuildTimetableActivityHistory(selected.Id).Take(100))
                    HistoryRows.Add(new ChangeHistoryDisplayRow(record));
            }

            HistorySummaryText.Text = selected is null
                ? "시간표를 먼저 저장하세요."
                : $"{selected.Name} · 변경 이력 {HistoryRows.Count}건";
            HistoryListView.Visibility = HistoryRows.Count == 0 ? Visibility.Collapsed : Visibility.Visible;
            HistoryEmptyState.Visibility = HistoryRows.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
            HistoryEmptyState.Title = selected is null ? "저장된 시간표가 없습니다" : "변경 이력이 없습니다";
            HistoryEmptyState.Description = selected is null
                ? "시간표를 저장한 뒤 변경 이력을 확인할 수 있습니다."
                : "이 시간표의 불러오기, 교수 추가, 수동 편집, 저장 기록이 여기에 표시됩니다.";
            Bindings.Update();
        }
        finally
        {
            _isRendering = false;
        }
    }

    private void HistoryTimetableComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!_isRendering)
            Render();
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
        Category = record.Category;
        Description = record.Description;
        CreatedAtText = record.CreatedAt.ToString("yyyy-MM-dd HH:mm");
        ActionTag = $"{record.RouteKey ?? ""}{Separator}{record.TimetableId ?? ""}";
    }

    public string Category { get; }
    public string Description { get; }
    public string CreatedAtText { get; }
    public string ActionTag { get; }

    public static (string RouteKey, string TimetableId) ParseActionTag(string actionTag)
    {
        var parts = actionTag.Split(Separator, 2);
        return (parts.ElementAtOrDefault(0) ?? "", parts.ElementAtOrDefault(1) ?? "");
    }
}
