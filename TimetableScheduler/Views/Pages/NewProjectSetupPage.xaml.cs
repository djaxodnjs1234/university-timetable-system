using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using TimetableScheduler.Navigation;
using TimetableScheduler.Services;

namespace TimetableScheduler.Views.Pages;

public sealed partial class NewProjectSetupPage : Page
{
    private readonly SchedulerAppContext _context = App.GetRequiredService<SchedulerAppContext>();
    private NewProjectSetupRequest _request = new(NewProjectStartMethod.Blank);
    private bool _isCreating;

    public NewProjectSetupPage()
    {
        InitializeComponent();
        NavigationIntent.Attach(this);
    }

    protected override void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        if (e.Parameter is NewProjectSetupRequest request)
            _request = request;
        _context.RefreshWorkspace();
        Render();
    }

    private void Render()
    {
        var isDuplicate = _request.Method == NewProjectStartMethod.Duplicate;
        CloneScopePanel.Visibility = isDuplicate ? Visibility.Visible : Visibility.Collapsed;
        NextSetupButton.Content = _request.Method == NewProjectStartMethod.Excel ? "Excel 파일 선택" : "프로젝트 만들기";

        if (_request.Method == NewProjectStartMethod.Blank)
        {
            SelectedStartMethodText.Text = "빈 프로젝트를 만들고 교과목·교수·강의실 관리 화면으로 이동합니다.";
            SetupDataScopeText.Text = "교과목, 교수, 강의실, Cross 그룹, 재수강 조건은 모두 빈 상태에서 시작합니다.";
            SetupDataStatusBadge.Value = "빈 프로젝트";
            SetupDataStatusBadge.Variant = "Info";
            return;
        }

        if (_request.Method == NewProjectStartMethod.Excel)
        {
            SelectedStartMethodText.Text = "빈 프로젝트를 만든 뒤 선택한 Excel 파일의 데이터로 채웁니다.";
            SetupDataScopeText.Text = "Excel 가져오기는 새 프로젝트의 교과목·교수·강의실 데이터만 채웁니다.";
            SetupDataStatusBadge.Value = "Excel 가져오기 대기";
            SetupDataStatusBadge.Variant = "Info";
            return;
        }

        if (string.IsNullOrWhiteSpace(_request.SourceProjectId))
        {
            SelectedStartMethodText.Text = "복제할 원본 프로젝트를 다시 선택하세요.";
            SetupDataScopeText.Text = "원본 프로젝트가 선택되지 않았습니다.";
            SetupDataStatusBadge.Value = "원본 선택 필요";
            SetupDataStatusBadge.Variant = "Warning";
            return;
        }

        var source = _context.Workspace.LoadProjectSnapshot(_request.SourceProjectId);
        var sourceProject = _context.Workspace.LoadProjects()
            .FirstOrDefault(project => project.Id == _request.SourceProjectId);
        if (string.IsNullOrWhiteSpace(ProjectNameTextBox.Text))
            ProjectNameTextBox.Text = $"{sourceProject?.Name ?? "프로젝트"} 복사본";

        var unavailableSlots = source.Professors.Sum(professor => professor.UnavailableSlots.Count);
        SelectedStartMethodText.Text = $"‘{sourceProject?.Name ?? "선택한 프로젝트"}’의 입력 데이터와 프로젝트별 조건을 복제합니다.";
        SetupDataScopeText.Text =
            $"교과목: {source.Courses.Count}개\n" +
            $"교수: {source.Professors.Count}명 (불가 시간 {unavailableSlots}개)\n" +
            $"강의실: {source.Rooms.Count}개\n" +
            $"Cross 그룹: {source.CrossGroups.Count}개\n" +
            $"재수강 시나리오: {source.RetakeScenarios.Count}개";
        SetupDataStatusBadge.Value = "원본 데이터 복제";
        SetupDataStatusBadge.Variant = "Success";
        CopyCoursesCheckBox.Content = $"교과목 ({source.Courses.Count})";
        CopyProfessorsCheckBox.Content = $"교수 ({source.Professors.Count})";
        CopyProfessorAvailabilityCheckBox.Content = $"교수 불가 시간 ({unavailableSlots})";
        CopyRoomsCheckBox.Content = $"강의실 ({source.Rooms.Count})";
        CopyRulesCheckBox.Content = "프로젝트별 시간·강의실 조건";
        CopyCrossRelationsCheckBox.Content = $"Cross 그룹 ({source.CrossGroups.Count})";
        CopyLunchPolicyCheckBox.Content = $"점심시간 정책 ({source.SchedulePolicy.LunchMode})";
    }

    private void NextSetupButton_Click(object sender, RoutedEventArgs e)
    {
        if (_isCreating)
            return;

        var projectName = ProjectNameTextBox.Text?.Trim();
        if (string.IsNullOrWhiteSpace(projectName))
        {
            SelectedStartMethodText.Text = "프로젝트명을 입력하세요.";
            return;
        }

        _isCreating = true;
        NextSetupButton.IsEnabled = false;
        try
        {
            switch (_request.Method)
            {
                case NewProjectStartMethod.Blank:
                    _context.StartBlankProject(projectName);
                    NavigationService.Instance.NavigateReplacingCurrent(AppRoute.CourseManagement);
                    break;
                case NewProjectStartMethod.Duplicate:
                    _context.CloneProject(_request.SourceProjectId ?? throw new InvalidOperationException("원본 프로젝트를 선택하세요."), projectName);
                    NavigationService.Instance.NavigateReplacingCurrent(AppRoute.ProjectReadiness);
                    break;
                case NewProjectStartMethod.Excel:
                    _context.StartProjectFromExcel(projectName);
                    NavigationService.Instance.NavigateReplacingCurrent(AppRoute.ExcelImport);
                    break;
            }
        }
        catch (Exception ex)
        {
            SelectedStartMethodText.Text = $"프로젝트를 만들지 못했습니다: {ex.Message}";
            NextSetupButton.IsEnabled = true;
        }
        finally
        {
            _isCreating = false;
        }
    }
}
