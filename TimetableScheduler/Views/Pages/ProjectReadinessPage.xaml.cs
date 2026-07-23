using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using TimetableScheduler.Navigation;
using TimetableScheduler.Services;
namespace TimetableScheduler.Views.Pages;
public sealed partial class ProjectReadinessPage : Page
{
    private readonly SchedulerAppContext _context = App.GetRequiredService<SchedulerAppContext>();

    public ProjectReadinessPage()
    {
        InitializeComponent();
        NavigationIntent.Attach(this);
    }

    protected override void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        _context.RefreshWorkspace();
        Render();
    }

    private void Render()
    {
        var workspace = _context.Workspace;
        var issues = _context.GetReadinessIssues();
        var blocking = issues.Count(issue => issue.BlocksSave);
        var completeGroups = new[]
        {
            workspace.Courses.Count > 0,
            workspace.Professors.Count > 0,
            workspace.Rooms.Count > 0
        }.Count(value => value);

        ReadinessCourseMetric.Value = workspace.Courses.Count.ToString();
        ReadinessProfessorMetric.Value = workspace.Professors.Count.ToString();
        ReadinessRoomMetric.Value = workspace.Rooms.Count.ToString();
        ReadinessRuleMetric.Value = issues.Count.ToString();
        ProjectReadinessProgressBar.Value = completeGroups / 3d * 100d;

        var hasInput = completeGroups == 3;
        var completionText = hasInput ? "입력 그룹 준비 완료" : $"입력 그룹 {completeGroups}/3";
        var issueText = blocking == 0 ? "저장 차단 없음" : $"저장 차단 {blocking}건";
        ReadinessCompleteStatusBadge.Value = completionText;
        ReadinessCompleteStatusBadge.Variant = hasInput ? "Success" : "Info";
        ReadinessIssueStatusBadge.Value = issueText;
        ReadinessIssueStatusBadge.Variant = blocking == 0 ? "Success" : "Warning";
        ReadinessSummaryStatusBadge.Value = blocking == 0 ? "자동 편성 가능" : "수정 필요";
        ReadinessSummaryStatusBadge.Variant = blocking == 0 ? "Success" : "Warning";
    }
}
