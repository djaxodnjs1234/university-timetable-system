using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using TimetableScheduler.Navigation;
using TimetableScheduler.Services;

namespace TimetableScheduler.Views.Pages;

public sealed partial class SolutionPreviewPage : Page
{
    private readonly SchedulerAppContext _context = App.GetRequiredService<SchedulerAppContext>();

    public SolutionPreviewPage()
    {
        InitializeComponent();
        NavigationIntent.Attach(this);
        KeepCurrentSolutionButton.Click += KeepCurrentSolutionButton_Click;
        SelectCurrentSolutionButton.Click += SelectCurrentSolutionButton_Click;
    }

    protected override void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        if (_context.Results.SelectedSolution is null)
            _context.Results.SelectedSolution = _context.Results.Solutions.FirstOrDefault();

        Render();
    }

    private void Render()
    {
        var selected = _context.Results.SelectedSolution;
        if (selected is null)
        {
            SolutionPreviewGrid.SetGrid((TimetableScheduler.ViewModel.Grid.UnifiedTimetableViewModel?)null, "");
            SolutionPreviewCandidateText.Text = "생성된 후보가 없습니다.";
            SolutionPreviewContextText.Text = "현재 DB 입력으로 생성된 후보가 없습니다.";
            PreviewScoreMetric.Value = "-";
            PreviewErrorMetric.Value = "-";
            PreviewWarningMetric.Value = "-";
            PreviewRoomUsageMetric.Value = "-";
            return;
        }

        SolutionPreviewGrid.SetGrid(_context.Results.Unified, "");

        var card = _context.Results.SolutionCards.FirstOrDefault(item => item.Solution == selected);
        var row = card is null ? null : new SolutionDisplayRow(card, _context.Workspace);
        var totalRooms = _context.Results.CurrentSnapshot.Rooms.Count;
        var usedRooms = selected.Assignment
            .Select(assignment => assignment.RoomId)
            .Where(roomId => !string.IsNullOrWhiteSpace(roomId))
            .Distinct(StringComparer.Ordinal)
            .Count();

        SolutionPreviewStatusBadge.Value = row?.IsRecommended == true ? "추천 후보" : "후보";
        SolutionPreviewStatusBadge.Variant = row?.IsRecommended == true ? "Accent" : "Info";
        SolutionPreviewCandidateText.Text = $"후보 {row?.Rank ?? 0} · 현재 선택";
        PreviewScoreMetric.Value = row?.TotalScore.ToString("0.###") ?? selected.Score.Total.ToString("0.###");
        PreviewErrorMetric.Value = (row?.HardErrorCount ?? 0).ToString();
        PreviewWarningMetric.Value = (row?.WarningCount ?? 0).ToString();
        PreviewRoomUsageMetric.Value = totalRooms == 0 ? "-" : $"{usedRooms}/{totalRooms}";
        SolutionPreviewErrorBadge.Value = (row?.HardErrorCount ?? 0) == 0 ? "오류 없음" : $"오류 {(row?.HardErrorCount ?? 0)}건";
        SolutionPreviewErrorBadge.Variant = (row?.HardErrorCount ?? 0) == 0 ? "Success" : "Error";
        SolutionPreviewWarningBadge.Value = (row?.WarningCount ?? 0) == 0 ? "경고 없음" : $"경고 {(row?.WarningCount ?? 0)}건";
        SolutionPreviewWarningBadge.Variant = (row?.WarningCount ?? 0) == 0 ? "Success" : "Warning";
        SolutionPreviewQualityText.Text =
            $"배정 수업 {selected.Assignment.Select(assignment => assignment.CourseId).Distinct().Count()}개 · " +
            $"사용 강의실 {usedRooms}개 · " +
            $"Cross {selected.Assignment.GroupBy(assignment => assignment.CourseId).Count(group => group.Count() > 1)}개";
        SolutionPreviewContextText.Text =
            $"입력 교과목 {_context.Results.CurrentSnapshot.Courses.Count}개 · " +
            $"교수 {_context.Results.CurrentSnapshot.Professors.Count}명 · " +
            $"강의실 {totalRooms}개";
        SolutionPreviewPositionText.Text = $"후보 {row?.Rank ?? 0} / {_context.Results.Solutions.Count}";
    }

    private void KeepCurrentSolutionButton_Click(object sender, Microsoft.UI.Xaml.RoutedEventArgs e)
    {
        var record = _context.SaveSelectedGeneratedTimetable();
        if (record is not null)
            KeepCurrentSolutionButton.Content = "DB 저장됨";
    }

    private void SelectCurrentSolutionButton_Click(object sender, Microsoft.UI.Xaml.RoutedEventArgs e)
    {
        var record = _context.SaveSelectedGeneratedTimetable();
        if (record is not null)
            _context.SelectSavedTimetable(record.Id);

        NavigationService.Instance.Navigate(AppRoute.TimetableViewer);
    }
}
