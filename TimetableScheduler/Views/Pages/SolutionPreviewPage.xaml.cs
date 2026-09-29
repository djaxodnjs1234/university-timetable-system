using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Navigation;
using TimetableScheduler.Navigation;
using TimetableScheduler.Services;

namespace TimetableScheduler.Views.Pages;

public sealed partial class SolutionPreviewPage : Page
{
    private readonly SchedulerAppContext _context = App.GetRequiredService<SchedulerAppContext>();
    private readonly Dictionary<int, string> _savedRecordIdsByCandidate = new();
    private bool _isSaving;

    public SolutionPreviewPage()
    {
        InitializeComponent();
        NavigationIntent.Attach(this);
        // Candidate review favors legibility over squeezing every period into one viewport.
        // The grid keeps its full row height and uses its built-in vertical scroll bar as needed.
        SolutionPreviewGrid.FitRowsToAvailableHeight = false;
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
            SolutionPreviewContextText.Text = "현재 DB 입력으로 생성된 후보가 없습니다.";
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

        SolutionPreviewErrorBadge.Value = (row?.HardErrorCount ?? 0) == 0 ? "오류 없음" : $"오류 {(row?.HardErrorCount ?? 0)}건";
        SolutionPreviewErrorBadge.Variant = (row?.HardErrorCount ?? 0) == 0 ? "Success" : "Error";
        SolutionPreviewWarningBadge.Value = (row?.WarningCount ?? 0) == 0 ? "경고 없음" : $"경고 {(row?.WarningCount ?? 0)}건";
        SolutionPreviewWarningBadge.Variant = (row?.WarningCount ?? 0) == 0 ? "Success" : "Warning";
        SolutionTotalScoreBadge.Value = $"총점 {selected.Score.Total:0.###}";
        // 총점 now leads the screen as a tile, so the quality block starts at the breakdown.
        SolutionPreviewQualityText.Text =
            $"SC01 {selected.Score.Sc01:0.###} · SC02 {selected.Score.Sc02:0.###} · " +
            $"SC03 {selected.Score.Sc03:0.###} · SC04 {selected.Score.Sc04:0.###}\n" +
            $"배정 수업 {selected.Assignment.Select(assignment => assignment.CourseId).Distinct().Count()}개 · " +
            $"사용 강의실 {usedRooms}개 · " +
            $"Cross {selected.Assignment.GroupBy(assignment => assignment.CourseId).Count(group => group.Count() > 1)}개";
        SolutionPreviewContextText.Text =
            $"입력 교과목 {_context.Results.CurrentSnapshot.Courses.Count}개 · " +
            $"교수 {_context.Results.CurrentSnapshot.Professors.Count}명 · " +
            $"강의실 {totalRooms}개";
        SolutionPreviewPositionText.Text =
            $"후보 {row?.Rank ?? 0} / {_context.Results.Solutions.Count}";
        SetActionState(true);
    }

    private void SetActionState(bool hasSolution)
    {
        var savedRecordId = SavedRecordIdForSelectedCandidate();
        KeepCurrentSolutionButton.IsEnabled = hasSolution && !_isSaving && savedRecordId is null;
        KeepCurrentSolutionButton.Visibility = savedRecordId is null
            ? Microsoft.UI.Xaml.Visibility.Visible
            : Microsoft.UI.Xaml.Visibility.Collapsed;
        SelectCurrentSolutionButton.IsEnabled = hasSolution && !_isSaving;
        SelectCurrentSolutionButton.Content = savedRecordId is null
            ? "저장 후 수정"
            : "수정";
        CompleteSavedTimetableButton.Visibility = savedRecordId is null
            ? Microsoft.UI.Xaml.Visibility.Collapsed
            : Microsoft.UI.Xaml.Visibility.Visible;
        CompleteSavedTimetableButton.IsEnabled = hasSolution && !_isSaving && savedRecordId is not null;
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
        SaveStatusText.Text = "";
        Render();
    }

    private async void KeepCurrentSolutionButton_Click(object sender, Microsoft.UI.Xaml.RoutedEventArgs e)
    {
        if (await EnsureSavedCandidateAsync() is not null)
            Render();
    }

    private async void SelectCurrentSolutionButton_Click(object sender, Microsoft.UI.Xaml.RoutedEventArgs e)
    {
        var record = await EnsureSavedCandidateAsync();
        if (record is null)
            return;

        _context.SelectSavedTimetable(record.Id);
        if (!_context.StartManualEditFromSavedTimetable(record))
        {
            SaveStatusText.Text = "저장한 시간표를 수동 편집으로 열 수 없습니다.";
            return;
        }

        NavigationService.Instance.Navigate(AppRoute.ManualEdit);
    }

    private void CompleteSavedTimetableButton_Click(object sender, Microsoft.UI.Xaml.RoutedEventArgs e)
    {
        var savedRecordId = SavedRecordIdForSelectedCandidate();
        var record = string.IsNullOrWhiteSpace(savedRecordId)
            ? null
            : _context.SelectSavedTimetable(savedRecordId);
        if (record is null)
            return;

        _context.SelectSavedTimetable(record.Id);
        _context.EndTimetableCreationWorkflow();
        NavigationService.Instance.Navigate(AppRoute.SavedTimetable);
    }

    private async System.Threading.Tasks.Task<TimetableScheduler.Data.SavedTimetableRecord?> EnsureSavedCandidateAsync()
    {
        if (_isSaving || _context.Results.SelectedSolution is null)
            return null;

        var savedRecordId = SavedRecordIdForSelectedCandidate();
        if (!string.IsNullOrWhiteSpace(savedRecordId))
            return _context.SelectSavedTimetable(savedRecordId);

        var nameTextBox = new TextBox
        {
            Text = _context.Workspace.SuggestNextTimetableName(),
            PlaceholderText = "시간표 이름",
        };
        var dialog = new ContentDialog
        {
            XamlRoot = XamlRoot,
            Title = "시간표 저장",
            Content = nameTextBox,
            PrimaryButtonText = "저장",
            CloseButtonText = "취소",
            DefaultButton = ContentDialogButton.Primary,
        };
        if (await dialog.ShowAsync() != ContentDialogResult.Primary)
            return null;

        var name = nameTextBox.Text?.Trim() ?? "";
        if (string.IsNullOrWhiteSpace(name))
        {
            SaveStatusText.Text = "시간표 이름을 입력하세요.";
            return null;
        }
        return SaveSelectedCandidate(name);
    }

    private TimetableScheduler.Data.SavedTimetableRecord? SaveSelectedCandidate(string name)
    {

        _isSaving = true;
        SaveProgressRing.IsActive = true;
        SaveProgressRing.Visibility = Microsoft.UI.Xaml.Visibility.Visible;
        SetActionState(true);
        try
        {
            var record = _context.PromoteSelectedCandidate(name);
            if (record is null)
            {
                SaveStatusText.Text = "저장할 후보를 찾지 못했습니다. 자동 편성 설정을 확인한 뒤 다시 생성하세요.";
                return null;
            }

            _savedRecordIdsByCandidate[SelectedCandidateIndex()] = record.Id;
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

    private int SelectedCandidateIndex() => _context.Results.Solutions.IndexOf(_context.Results.SelectedSolution!);

    private string? SavedRecordIdForSelectedCandidate() =>
        _savedRecordIdsByCandidate.TryGetValue(SelectedCandidateIndex(), out var recordId) ? recordId : null;
}
