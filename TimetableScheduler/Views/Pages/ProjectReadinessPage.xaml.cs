using System.Linq;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using TimetableScheduler.Navigation;
using TimetableScheduler.Services;

namespace TimetableScheduler.Views.Pages;

public sealed partial class ProjectReadinessPage : Page
{
    private readonly SchedulerAppContext _context;

    public ProjectReadinessPage()
    {
        InitializeComponent();
        _context = App.GetRequiredService<SchedulerAppContext>();
        Refresh();
    }

    private void Refresh()
    {
        _context.RefreshInput();

        var issues = SchedulerDisplayText.BuildReadinessIssues(_context);
        var blockingCount = issues.Count(issue => issue.BlocksSave);
        var isReady = blockingCount == 0;

        CourseCountText.Text = _context.Workspace.Courses.Count.ToString();
        ProfessorCountText.Text = _context.Workspace.Professors.Count.ToString();
        RoomCountText.Text = _context.Workspace.Rooms.Count.ToString();
        RuleCountText.Text = SchedulerDisplayText.BuildRules(_context).Count.ToString();
        OverallReadinessText.Text = isReady ? "100%" : "확인 필요";
        OverallDetailText.Text = isReady ? "자동 편성 가능" : $"{blockingCount}개 문제";

        ReadinessIssueSummaryText.Text = isReady
            ? "필수 입력 오류와 생성 조건 오류가 없습니다."
            : string.Join("\n", issues.Where(issue => issue.BlocksSave).Take(5).Select(issue => $"{issue.RuleCode}: {issue.TargetDisplay}"));

        AutoScheduleStatusText.Text = isReady ? "자동 편성 가능" : "일부 수정 필요";
        AutoScheduleMessageText.Text = isReady
            ? "자동 편성 설정으로 이동해 후보 생성을 시작할 수 있습니다."
            : "필수 오류를 해결하면 자동 편성을 시작할 수 있습니다.";
        OpenAutoScheduleSettingsButton.IsEnabled = isReady;
        ReadinessProgressRing.IsActive = false;
    }

    private void ValidateAllDataButton_Click(object sender, RoutedEventArgs args) => Refresh();
    private void OpenReadinessIssuesButton_Click(object sender, RoutedEventArgs args) => NavigationService.Instance.Navigate(AppRoute.ReadinessIssues);
    private void OpenAutoScheduleSettingsButton_Click(object sender, RoutedEventArgs args) => NavigationService.Instance.Navigate(AppRoute.AutoScheduleSettings);
    private void EditCoursesButton_Click(object sender, RoutedEventArgs args) => NavigationService.Instance.Navigate(AppRoute.CourseManagement);
    private void EditProfessorsButton_Click(object sender, RoutedEventArgs args) => NavigationService.Instance.Navigate(AppRoute.ProfessorManagement);
    private void EditRoomsButton_Click(object sender, RoutedEventArgs args) => NavigationService.Instance.Navigate(AppRoute.RoomManagement);
    private void EditRulesButton_Click(object sender, RoutedEventArgs args) => NavigationService.Instance.Navigate(AppRoute.SchedulingRules);
    private void OpenExcelImportButton_Click(object sender, RoutedEventArgs args) => NavigationService.Instance.Navigate(AppRoute.ExcelImport);

    protected override void OnNavigatedTo(NavigationEventArgs args)
    {
        base.OnNavigatedTo(args);
        Refresh();
    }
}
