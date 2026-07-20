using System.Linq;
using Microsoft.UI.Xaml.Controls;
using TimetableScheduler.Services;

namespace TimetableScheduler.Controls;

public sealed partial class AppStatusBar : UserControl
{
    public AppStatusBar()
    {
        InitializeComponent();
        Refresh();
    }

    private void Refresh()
    {
        var context = App.GetRequiredService<SchedulerAppContext>();
        CurrentProjectStatusText.Text =
            $"교과목 {context.Workspace.Courses.Count}개 · 교수 {context.Workspace.Professors.Count}명 · 강의실 {context.Workspace.Rooms.Count}개";
        CurrentDocumentStateBadge.Text = context.Manual.HasUnsavedChanges ? "● 변경 있음" : "● 대기";
        LastSavedTimeText.Text = context.Workspace.SavedTimetables.FirstOrDefault() is { } saved
            ? $"최근 저장: {saved.CreatedAt:yyyy-MM-dd HH:mm}"
            : "저장 시간표 없음";
        GlobalErrorCountBadge.Text = "오류 -";
        GlobalWarningCountBadge.Text = "경고 -";
        AutoSaveStatusText.Text = "자동 저장 미지원";
        DatabaseStatusText.Text = "DB 연결 정상";
        SolverStatusText.Text = "Solver 대기";
    }
}
