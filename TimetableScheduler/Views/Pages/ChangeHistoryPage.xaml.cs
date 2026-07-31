using System;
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
    private readonly SchedulerAppContext _context = App.GetRequiredService<SchedulerAppContext>();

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
        HistoryRows.Clear();
        foreach (var record in _context.BuildActivityHistory().Take(100))
            HistoryRows.Add(new ChangeHistoryDisplayRow(record));

        HistorySummaryText.Text = $"최근 변경 {HistoryRows.Count}건";
        HistoryListView.Visibility = HistoryRows.Count == 0
            ? Visibility.Collapsed
            : Visibility.Visible;
        HistoryEmptyState.Visibility = HistoryRows.Count == 0
            ? Visibility.Visible
            : Visibility.Collapsed;
        HistoryEmptyState.Title = "아직 변경 이력이 없습니다";
        HistoryEmptyState.Description = "시간표 저장, 승인, 확정, 내보내기 작업이 발생하면 여기에 표시됩니다.";
        Bindings.Update();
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
        Title = record.Title;
        Description = record.Description;
        CreatedAtText = record.CreatedAt.ToString("yyyy-MM-dd HH:mm");
        ActionTag = $"{record.RouteKey ?? ""}{Separator}{record.TimetableId ?? ""}";
    }

    public string Category { get; }
    public string Title { get; }
    public string Description { get; }
    public string CreatedAtText { get; }
    public string ActionTag { get; }

    public static (string RouteKey, string TimetableId) ParseActionTag(string actionTag)
    {
        var parts = actionTag.Split(Separator, 2);
        var route = parts.Length > 0 ? parts[0] : "";
        var timetableId = parts.Length > 1 ? parts[1] : "";
        return (route, timetableId);
    }
}
