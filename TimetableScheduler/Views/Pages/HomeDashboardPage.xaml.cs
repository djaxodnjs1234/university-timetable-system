using System.Linq;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using TimetableScheduler.Navigation;
using TimetableScheduler.Services;

namespace TimetableScheduler.Views.Pages;

public sealed partial class HomeDashboardPage : Page
{
    private readonly SchedulerAppContext _context;

    public HomeDashboardPage()
    {
        InitializeComponent();
        _context = App.GetRequiredService<SchedulerAppContext>();

        StartFromExcelButton.Click += (_, _) => NavigationService.Instance.Navigate(AppRoute.ExcelImport);
        OpenSavedTimetableButton.Click += (_, _) => NavigationService.Instance.Navigate(AppRoute.SavedTimetable);
        ContinueEditingButton.Click += (_, _) => NavigationService.Instance.Navigate(AppRoute.ManualEdit);
        ViewValidationButton.Click += (_, _) => NavigationService.Instance.Navigate(AppRoute.ProjectReadiness);

        NewProjectButton.IsEnabled = false;
        DuplicateProjectButton.IsEnabled = false;
    }

    protected override void OnNavigatedTo(NavigationEventArgs args)
    {
        base.OnNavigatedTo(args);
        _context.RefreshInput();
        _context.RefreshSelection();
        Refresh();
    }

    private void Refresh()
    {
        CourseCountText.Text = _context.Workspace.Courses.Count.ToString();
        ProfessorCountText.Text = _context.Workspace.Professors.Count.ToString();
        RoomCountText.Text = _context.Workspace.Rooms.Count.ToString();
        SavedTimetableCountText.Text = _context.Workspace.SavedTimetables.Count.ToString();

        WorkspaceSummaryText.Text =
            $"교과목 {_context.Workspace.Courses.Count}개, 교수 {_context.Workspace.Professors.Count}명, 강의실 {_context.Workspace.Rooms.Count}개가 현재 작업 공간에 있습니다.\n" +
            $"Cross 조건 {_context.Workspace.CrossGroups.Count}개, 재수강 조건 {_context.Workspace.RetakeScenarios.Count}개를 사용합니다.";

        var loaded = _context.EnsureManualEditLoaded();
        DashboardTimetableGrid.SetGrid(loaded ? _context.Manual.Grid : null, loaded ? DashboardTimetableTitle() : "시간표");
        DashboardStatusText.Text = loaded
            ? $"현재 미리보기: {DashboardTimetableTitle()}\n저장되지 않은 변경사항: {(_context.Manual.HasUnsavedChanges ? "있음" : "없음")}"
            : "자동 편성 결과 또는 저장 시간표가 아직 없습니다.";
        ContinueEditingButton.IsEnabled = loaded;
    }

    private string DashboardTimetableTitle()
    {
        if (!string.IsNullOrWhiteSpace(_context.Manual.SaveName))
            return _context.Manual.SaveName;

        var saved = _context.Workspace.SavedTimetables.FirstOrDefault();
        return saved?.Name ?? "수동 편집 시간표";
    }
}
