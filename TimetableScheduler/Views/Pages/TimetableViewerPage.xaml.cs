using System.Linq;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using TimetableScheduler.Data;
using TimetableScheduler.Navigation;
using TimetableScheduler.Services;
using TimetableScheduler.ViewModel.Grid;

namespace TimetableScheduler.Views.Pages;

public sealed partial class TimetableViewerPage : Page
{
    private readonly SchedulerAppContext _context;
    private readonly TimetableGridViewModel _viewerGrid = new();

    public TimetableViewerPage()
    {
        InitializeComponent();
        _context = App.GetRequiredService<SchedulerAppContext>();
        OpenManualEditButton.Click += OpenManualEditButton_Click;
        OpenValidationReportButton.Click += (_, _) => NavigationService.Instance.Navigate(AppRoute.ValidationReport);
        ExportViewerExcelButton.Click += (_, _) => NavigationService.Instance.Navigate(AppRoute.Export);
        Refresh();
    }

    private void Refresh()
    {
        _context.RefreshSelection();

        var record = _context.Selection.SelectedTimetable
            ?? _context.Workspace.SavedTimetables.FirstOrDefault();
        if (record is null)
        {
            ViewerStatusText.Text = "저장 시간표 없음";
            ViewerTimetableGrid.SetGrid((TimetableGridViewModel?)null, "저장 시간표");
            SetSummary(null, 0, 0, 0);
            OpenManualEditButton.IsEnabled = false;
            return;
        }

        _context.Selection.SelectedTimetable = record;
        OpenManualEditButton.IsEnabled = true;
        var snapshot = SchedulerDisplayText.ResolveSavedSnapshot(record.SnapshotJson);
        if (snapshot.Courses.Count == 0)
            snapshot = _context.Workspace.SchedulingSnapshot();

        _viewerGrid.Render(
            SchedulerDisplayText.SavedAssignments(record),
            snapshot.Courses,
            professors: snapshot.Professors,
            rooms: snapshot.Rooms,
            schedulePolicy: snapshot.SchedulePolicy,
            lunchPeriodsByDay: record.LunchPeriodsByDay);
        ViewerTimetableGrid.SetGrid(_viewerGrid, record.Name);
        ViewerStatusText.Text = $"{record.Name} · 저장됨";
        SetSummary(record, snapshot.Courses.Count, snapshot.Professors.Count, snapshot.Rooms.Count);
    }

    private void SetSummary(SavedTimetableRecord? record, int courseCount, int professorCount, int roomCount)
    {
        ViewerNameText.Text = record?.Name ?? "-";
        ViewerCourseCountText.Text = $"전체 교과목 {courseCount}개";
        ViewerProfessorCountText.Text = $"교수 {professorCount}명";
        ViewerRoomCountText.Text = $"강의실 {roomCount}개";
        ViewerAssignmentCountText.Text = $"수업 배정 {record?.Assignments.Count ?? 0}개";
        ViewerCreatedText.Text = record is null ? "생성 -" : $"생성 {record.CreatedAt:yyyy-MM-dd HH:mm}";
    }

    private void OpenManualEditButton_Click(object sender, RoutedEventArgs args)
    {
        var record = _context.Selection.SelectedTimetable
            ?? _context.Workspace.SavedTimetables.FirstOrDefault();
        if (_context.StartManualEditFromSavedTimetable(record))
            NavigationService.Instance.Navigate(AppRoute.ManualEdit);
    }

    protected override void OnNavigatedTo(NavigationEventArgs args)
    {
        base.OnNavigatedTo(args);
        Refresh();
    }
}
