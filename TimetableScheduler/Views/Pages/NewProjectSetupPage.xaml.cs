using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using TimetableScheduler.Navigation;
using TimetableScheduler.Services;

namespace TimetableScheduler.Views.Pages;

public sealed partial class NewProjectSetupPage : Page
{
    private readonly SchedulerAppContext _context = App.GetRequiredService<SchedulerAppContext>();

    public NewProjectSetupPage()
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
        var rules = SchedulerDisplayText.BuildRules(_context);
        var unavailableSlots = workspace.Professors.Sum(professor => professor.UnavailableSlots.Count);
        var crossGroups = workspace.CrossGroups.Count;
        var retakes = workspace.RetakeScenarios.Count;

        SetupDataScopeText.Text =
            $"교과목: {workspace.Courses.Count}개\n" +
            $"교수: {workspace.Professors.Count}명 (불가 시간 {unavailableSlots}개)\n" +
            $"강의실: {workspace.Rooms.Count}개\n" +
            $"규칙: {rules.Count}개\n" +
            $"Cross 그룹: {crossGroups}개\n" +
            $"재수강 시나리오: {retakes}개";
        SetupDataStatusBadge.Value = workspace.Courses.Count > 0 && workspace.Professors.Count > 0 && workspace.Rooms.Count > 0
            ? "DB 입력 준비됨"
            : "DB 입력 미완료";
        SetupDataStatusBadge.Variant = workspace.Courses.Count > 0 && workspace.Professors.Count > 0 && workspace.Rooms.Count > 0
            ? "Success"
            : "Warning";
        CopyCoursesCheckBox.Content = $"교과목 ({workspace.Courses.Count})";
        CopyProfessorsCheckBox.Content = $"교수 ({workspace.Professors.Count})";
        CopyProfessorAvailabilityCheckBox.Content = $"교수 불가 시간 ({unavailableSlots})";
        CopyRoomsCheckBox.Content = $"강의실 ({workspace.Rooms.Count})";
        CopyRulesCheckBox.Content = $"편성 규칙 ({rules.Count})";
        CopyCrossRelationsCheckBox.Content = $"Cross 그룹 ({crossGroups})";
        CopyLunchPolicyCheckBox.Content = $"점심시간 정책 ({workspace.SchedulePolicy.LunchMode})";
    }
}
