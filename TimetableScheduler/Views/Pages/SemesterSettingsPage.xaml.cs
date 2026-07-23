using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using TimetableScheduler.Navigation;
using TimetableScheduler.Services;
using TimetableScheduler.ViewModel.Pages;

namespace TimetableScheduler.Views.Pages;

public sealed partial class SemesterSettingsPage : Page
{
    private readonly SchedulerAppContext _context = App.GetRequiredService<SchedulerAppContext>();
    private bool _isRendering;

    public SemesterSettingsPage()
    {
        InitializeComponent();
        NavigationIntent.Attach(this);
        LunchPolicyComboBox.ItemsSource = _context.Input.LunchPolicyOptions;
    }

    protected override void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        _context.RefreshWorkspace();
        _context.RefreshInput();
        Render();
    }

    private void Render()
    {
        _isRendering = true;
        var workspace = _context.Workspace;
        SemesterCourseMetric.Value = workspace.Courses.Count.ToString();
        SemesterProfessorMetric.Value = workspace.Professors.Count.ToString();
        SemesterRoomMetric.Value = workspace.Rooms.Count.ToString();
        SemesterSavedMetric.Value = workspace.SavedTimetables.Count.ToString();
        LunchPolicyComboBox.SelectedItem = _context.Input.LunchPolicyOptions.FirstOrDefault(option => option.Mode == workspace.SchedulePolicy.LunchMode);
        SchedulePolicyDescriptionText.Text = $"현재 점심시간 정책: {workspace.SchedulePolicy.LunchMode}";
        SemesterStatusBadge.Value = workspace.Courses.Count == 0 ? "교과목 입력 없음" : "DB 정책 불러옴";
        SemesterStatusBadge.Variant = workspace.Courses.Count == 0 ? "Warning" : "Success";
        SemesterScopeText.Text = $"교과목 {workspace.Courses.Count}개 · 교수 {workspace.Professors.Count}명 · 강의실 {workspace.Rooms.Count}개\n저장 시간표 {workspace.SavedTimetables.Count}개";
        _isRendering = false;
    }

    private void LunchPolicyComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_isRendering || LunchPolicyComboBox.SelectedItem is not LunchPolicyOption option)
            return;

        _context.Input.SelectedLunchPolicy = option;
        Render();
    }
}
