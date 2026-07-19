using System.Linq;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using TimetableScheduler.Data;
using TimetableScheduler.Services;
using TimetableScheduler.ViewModel.Grid;

namespace TimetableScheduler.Views.Pages;

public sealed partial class ApprovalPage : Page
{
    private readonly SchedulerAppContext _context;
    private readonly TimetableGridViewModel _grid = new();

    public ApprovalPage()
    {
        InitializeComponent();
        _context = App.GetRequiredService<SchedulerAppContext>();
    }

    protected override void OnNavigatedTo(NavigationEventArgs args)
    {
        base.OnNavigatedTo(args);
        Refresh();
    }

    private void Refresh()
    {
        var record = _context.Selection.SelectedTimetable
            ?? _context.Workspace.SavedTimetables.FirstOrDefault();
        if (record == null)
        {
            ApprovalSummaryText.Text = "저장 시간표가 없습니다.";
            ApprovalTimetableGrid.SetGrid((TimetableGridViewModel?)null, "저장 시간표");
            return;
        }

        _context.Selection.SelectedTimetable = record;
        var snapshot = SchedulerDisplayText.ResolveSavedSnapshot(record.SnapshotJson);
        if (snapshot.Courses.Count == 0)
            snapshot = _context.Workspace.SchedulingSnapshot();

        _grid.Render(
            SchedulerDisplayText.SavedAssignments(record),
            snapshot.Courses,
            professors: snapshot.Professors,
            rooms: snapshot.Rooms,
            schedulePolicy: snapshot.SchedulePolicy,
            lunchPeriodsByDay: record.LunchPeriodsByDay);
        ApprovalTimetableGrid.SetGrid(_grid, record.Name);
        ApprovalSummaryText.Text =
            $"{record.Name}\n" +
            $"생성 {record.CreatedAt:yyyy-MM-dd HH:mm}\n" +
            $"수업 배정 {record.Assignments.Count}개";
    }
}
