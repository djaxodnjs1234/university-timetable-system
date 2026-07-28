using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using TimetableScheduler.Navigation;
using TimetableScheduler.Services;

namespace TimetableScheduler.Views.Pages;

public sealed partial class SolutionPreviewPage : Page
{
    private readonly SchedulerAppContext _context = App.GetRequiredService<SchedulerAppContext>();
    private string? _savedRecordId;
    private bool _isSaving;

    public SolutionPreviewPage()
    {
        InitializeComponent();
        NavigationIntent.Attach(this);
        KeepCurrentSolutionButton.Click += KeepCurrentSolutionButton_Click;
        SelectCurrentSolutionButton.Click += SelectCurrentSolutionButton_Click;
        PreviousSolutionButton.Click += (_, _) => MoveSelection(-1);
        NextSolutionButton.Click += (_, _) => MoveSelection(1);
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
            SetActionState(false);
            return;
        }

        SolutionPreviewGrid.SetGrid(_context.Results.Unified, "");

        var card = _context.Results.SolutionCards.FirstOrDefault(item => item.Solution == selected);
        var row = card is null ? null : new SolutionDisplayRow(card, _context.Workspace, _context.Results.CurrentSnapshot);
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
        SetActionState(true);
    }

    private void SetActionState(bool hasSolution)
    {
        KeepCurrentSolutionButton.IsEnabled = hasSolution && !_isSaving && _savedRecordId is null;
        KeepCurrentSolutionButton.Visibility = _savedRecordId is null
            ? Microsoft.UI.Xaml.Visibility.Visible
            : Microsoft.UI.Xaml.Visibility.Collapsed;
        SelectCurrentSolutionButton.IsEnabled = hasSolution && !_isSaving;
        SelectCurrentSolutionButton.Content = _savedRecordId is null
            ? "이 후보 선택하고 보기"
            : "저장한 시간표 보기";
        PreviousSolutionButton.IsEnabled = hasSolution && _context.Results.Solutions.Count > 1;
        NextSolutionButton.IsEnabled = PreviousSolutionButton.IsEnabled;
    }

    private void MoveSelection(int offset)
    {
        var solutions = _context.Results.Solutions;
        var index = solutions.IndexOf(_context.Results.SelectedSolution!);
        if (index < 0 || solutions.Count < 2)
            return;

        _context.Results.SelectedSolution = solutions[(index + offset + solutions.Count) % solutions.Count];
        _savedRecordId = null;
        SaveStatusText.Text = "";
        Render();
    }

    private void KeepCurrentSolutionButton_Click(object sender, Microsoft.UI.Xaml.RoutedEventArgs e)
    {
        SaveSelectedCandidate();
    }

    private void SelectCurrentSolutionButton_Click(object sender, Microsoft.UI.Xaml.RoutedEventArgs e)
    {
        var record = EnsureSavedCandidate();
        if (record is null)
            return;

        _context.SelectSavedTimetable(record.Id);
        NavigationService.Instance.Navigate(AppRoute.TimetableViewer);
    }

    private void SaveSelectedCandidate()
    {
        if (EnsureSavedCandidate() is not null)
            Render();
    }

    private TimetableScheduler.Data.SavedTimetableRecord? EnsureSavedCandidate()
    {
        if (_isSaving || _context.Results.SelectedSolution is null)
            return null;

        if (!string.IsNullOrWhiteSpace(_savedRecordId))
            return _context.SelectSavedTimetable(_savedRecordId);

        _isSaving = true;
        SaveProgressRing.IsActive = true;
        SaveProgressRing.Visibility = Microsoft.UI.Xaml.Visibility.Visible;
        SetActionState(true);
        try
        {
            var record = _context.SaveSelectedGeneratedTimetable();
            if (record is null)
            {
                SaveStatusText.Text = "저장할 후보를 찾지 못했습니다. 후보 비교에서 다시 선택하세요.";
                return null;
            }

            _savedRecordId = record.Id;
            _context.SelectSavedTimetable(record.Id);
            SaveStatusText.Text = "로컬 DB에 저장했습니다. 저장한 시간표를 바로 확인할 수 있습니다.";
            return record;
        }
        catch (Exception)
        {
            SaveStatusText.Text = "시간표 저장에 실패했습니다. 입력 상태를 확인한 뒤 다시 시도하세요.";
            return null;
        }
        finally
        {
            _isSaving = false;
            SaveProgressRing.IsActive = false;
            SaveProgressRing.Visibility = Microsoft.UI.Xaml.Visibility.Collapsed;
            SetActionState(_context.Results.SelectedSolution is not null);
        }
    }
}
