using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using TimetableScheduler.Navigation;
using TimetableScheduler.Services;

namespace TimetableScheduler.Views.Pages;

public sealed partial class AppSettingsPage : Page
{
    private readonly SchedulerAppContext _context = App.GetRequiredService<SchedulerAppContext>();
    private bool _isRendering;

    public AppSettingsPage()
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
        _isRendering = true;
        try
        {
        var workspace = _context.Workspace;
        AppSettingsCourseMetric.Value = workspace.Courses.Count.ToString();
        AppSettingsProfessorMetric.Value = workspace.Professors.Count.ToString();
        AppSettingsRoomMetric.Value = workspace.Rooms.Count.ToString();
        AppSettingsSavedMetric.Value = workspace.SavedTimetables.Count.ToString();
        AppSettingsStatusBadge.Value = "DB 연결됨";
        AppSettingsStatusBadge.Variant = "Success";
        AppSettingsScopeText.Text = $"교과목 {workspace.Courses.Count}개 · 교수 {workspace.Professors.Count}명 · 강의실 {workspace.Rooms.Count}개\n저장 시간표 {workspace.SavedTimetables.Count}개";
        NotificationStatusBadge.Value = "요약 알림";
        NotificationStatusBadge.Variant = "Info";
        ShowAdditionalRoomInfoToggle.IsOn = _context.Manual.ShowRoomAdditionalInfo;
        }
        finally
        {
            _isRendering = false;
        }
    }

    private void ShowAdditionalRoomInfoToggle_Toggled(object sender, Microsoft.UI.Xaml.RoutedEventArgs e)
    {
        if (_isRendering)
            return;

        _context.Manual.ShowRoomAdditionalInfo = ShowAdditionalRoomInfoToggle.IsOn;
    }
}
