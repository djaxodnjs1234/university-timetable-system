using System;
using System.ComponentModel;
using System.Linq;
using System.Threading.Tasks;
using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using TimetableScheduler.Navigation;
using TimetableScheduler.Services;

namespace TimetableScheduler.Views.Pages;

public sealed partial class AutoScheduleProgressPage : Page
{
    private readonly SchedulerAppContext _context = App.GetRequiredService<SchedulerAppContext>();
    private readonly DispatcherTimer _elapsedTimer;
    private DateTimeOffset _startedAt;
    private bool _started;
    private string? _startedRunId;
    private string _lastLoggedStatus = "";
    public ObservableCollection<string> RunLogLines { get; } = new();

    public AutoScheduleProgressPage()
    {
        InitializeComponent();
        SizeChanged += (_, args) => ApplyResponsiveLayout(args.NewSize.Width);
        NavigationIntent.Attach(this);
        StopAutoScheduleButton.Click += StopAutoScheduleButton_Click;
        RunLogListView.ItemsSource = RunLogLines;

        _elapsedTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        _elapsedTimer.Tick += (_, _) => UpdateProgressUi();
    }

    protected override async void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        _context.Input.PropertyChanged -= Input_PropertyChanged;
        _context.Input.PropertyChanged += Input_PropertyChanged;
        _startedAt = DateTimeOffset.Now;
        _elapsedTimer.Start();
        UpdateRunSummary();
        ReloadRunLogs();
        UpdateProgressUi();

        var runId = _context.CurrentSchedulingRun?.Run.Id;
        if (_started && _startedRunId == runId)
            return;

        _started = true;
        _startedRunId = runId;
        await RunGenerationAsync();
    }

    protected override void OnNavigatedFrom(NavigationEventArgs e)
    {
        base.OnNavigatedFrom(e);
        if (_context.Input.CancelCommand.CanExecute(null))
            _context.Input.CancelCommand.Execute(null);
        _elapsedTimer.Stop();
        _context.Input.PropertyChanged -= Input_PropertyChanged;
    }

    private async Task RunGenerationAsync()
    {
        AppDiagnostics.RecordEvent("자동 편성 시작");
        try
        {
            AutoScheduleProgressRing.IsActive = true;
            UpdateProgressUi();

            if (_context.Input.SolveCommand is not IAsyncRelayCommand solveCommand
                || !solveCommand.CanExecute(null))
            {
                SolverStatusText.Text = "자동 편성을 실행할 수 있는 입력 데이터가 없습니다.";
                _context.FinishSchedulingRun("FAILED", SolverStatusText.Text);
                NavigationService.Instance.Navigate(AppRoute.AutoScheduleFailure);
                return;
            }

            await solveCommand.ExecuteAsync(null);
            AppDiagnostics.RecordEvent("자동 편성 계산 종료", $"Completed={_context.Input.IsSolveComplete}; Candidates={_context.Results.Solutions.Count}");
            foreach (var message in _context.Input.CandidateValidationLogMessages)
                _context.AddSchedulingRunLog("ERROR", message);
            ReloadRunLogs();
            UpdateProgressUi();

            if (_context.Input.IsSolveComplete && _context.Results.SelectedSolution is not null)
            {
                _context.Results.SelectedSolution = _context.Results.Solutions.FirstOrDefault();
                SolverStatusText.Text = $"후보 {_context.Results.Solutions.Count}개 생성됨. 다음을 눌러 후보 1을 확인하세요.";
                return;
            }

            _context.FinishSchedulingRun(_context.Input.StatusMessage == "취소됨" ? "CANCELLED" : "FAILED", _context.Input.StatusMessage);
            if (NavigationService.Instance.CurrentRouteKey == AppRoute.AutoScheduleProgress)
                NavigationService.Instance.Navigate(AppRoute.AutoScheduleFailure);
        }
        catch (Exception ex)
        {
            App.ReportUnhandledException(ex, "자동 편성 실행 오류");
            SolverStatusText.Text = $"자동 편성 실행 중 오류가 발생했습니다: {ex.Message}";
            _context.FinishSchedulingRun("FAILED", SolverStatusText.Text);
            NavigationService.Instance.Navigate(AppRoute.AutoScheduleFailure);
        }
        finally
        {
            AutoScheduleProgressRing.IsActive = false;
            _elapsedTimer.Stop();
            UpdateProgressUi();
        }
    }

    private void UpdateProgressUi()
    {
        var input = _context.Input;
        var total = Math.Max(1, input.ProgressTotal == 0 ? input.TotalSolutions : input.ProgressTotal);
        var current = Math.Clamp(input.ProgressCurrent, 0, total);
        var percent = Math.Clamp(Math.Round((double)current / total * 100), 0, 100);
        var elapsed = DateTimeOffset.Now - _startedAt;
        var remainingSeconds = Math.Max(0, input.TimeLimitSec - elapsed.TotalSeconds);

        AutoScheduleProgressBar.Value = percent;
        CurrentSchedulePhaseText.Text = string.IsNullOrWhiteSpace(input.StatusMessage)
            ? "자동 편성 대기"
            : input.StatusMessage;
        ProgressPercentText.Text = $"{percent:0}%";
        RemainingTimeBadge.Value = input.IsSolving
            ? $"남은 시간 {TimeSpan.FromSeconds(remainingSeconds):mm\\:ss}"
            : input.IsSolveComplete ? "생성 완료" : "대기";
        GeneratedSolutionBadge.Value = input.IsSolving
            ? $"후보 {input.RankedResults.Count}개 생성 중"
            : $"후보 {input.RankedResults.Count}개 생성됨";
        CurrentStatusText.Text = input.IsSolveComplete
            ? $"후보 {input.RankedResults.Count}개 생성됨"
            : $"진행 단계 {current} / {total} · 후보 {input.RankedResults.Count}개 생성 중";
        SolverStatusText.Text = string.IsNullOrWhiteSpace(input.StatusMessage)
            ? "계산 엔진 상태를 기다리는 중입니다."
            : ToUserFacingStatus(input.StatusMessage);
        if (!string.IsNullOrWhiteSpace(input.StatusMessage) && input.StatusMessage != _lastLoggedStatus)
        {
            _lastLoggedStatus = input.StatusMessage;
            _context.AddSchedulingRunLog("INFO", input.StatusMessage);
            ReloadRunLogs();
        }
        RunStatusBadge.Value = input.IsSolving ? "실행 중" : input.IsSolveComplete ? "생성 완료" : "대기";
        RunStatusBadge.Variant = input.IsSolveComplete ? "Success" : input.IsSolving ? "Info" : "Warning";
        NextAutoScheduleButton.IsEnabled = input.IsSolveComplete && _context.Results.SelectedSolution is not null;
        StopAutoScheduleButton.IsEnabled = input.IsSolving;

    }

    private void UpdateRunSummary()
    {
        var input = _context.Input;
        var enabledSoftRules = new[] { input.UseSc01, input.UseSc02, input.UseSc03, input.UseSc04 }.Count(value => value);
        RunSummaryText.Text =
            $"후보 {input.TotalSolutions}개 · 제한 {input.TimeLimitSec}초\n" +
            $"점심시간: {input.SelectedLunchPolicy?.Display ?? "미선택"}\n" +
            $"학년별 전필 충돌 회피: {(input.ConsiderRetakeStudents ? "사용" : "사용 안 함")} · 선호 조건 {enabledSoftRules}개 · 수동 교차 과목 {_context.Workspace.CrossGroups.Count}개";
    }

    private void ApplyResponsiveLayout(double width)
    {
        var narrow = width < 900;
        ProgressSideColumn.Width = narrow ? new GridLength(0) : new GridLength(2, GridUnitType.Star);
        Grid.SetRow(ProgressSidePanel, narrow ? 1 : 0);
        Grid.SetColumn(ProgressSidePanel, narrow ? 0 : 1);
        ProgressSidePanel.Margin = narrow ? new Thickness(0, 16, 0, 0) : new Thickness(0);
    }

    private void ReloadRunLogs()
    {
        RunLogLines.Clear();
        foreach (var log in (_context.CurrentSchedulingRun?.Logs ?? Array.Empty<TimetableScheduler.Data.SchedulingRunLogRecord>())
                     .OrderByDescending(log => log.Sequence)
                     .ThenByDescending(log => log.CreatedAt))
            RunLogLines.Add($"{log.CreatedAt:HH:mm:ss}  [{log.Level}] {ToUserFacingStatus(log.Message)}");
    }

    private static string ToUserFacingStatus(string message) =>
        message.Replace("OPTIMAL", "최적", StringComparison.OrdinalIgnoreCase)
            .Replace("SC-04", "1교시 제한", StringComparison.OrdinalIgnoreCase);

    private void Input_PropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (DispatcherQueue.HasThreadAccess)
        {
            UpdateRunSummary();
            UpdateProgressUi();
            return;
        }

        DispatcherQueue.TryEnqueue(() =>
        {
            UpdateRunSummary();
            UpdateProgressUi();
        });
    }

    private void StopAutoScheduleButton_Click(object sender, RoutedEventArgs e)
    {
        if (_context.Input.CancelCommand.CanExecute(null))
            _context.Input.CancelCommand.Execute(null);
    }

    private void NextAutoScheduleButton_Click(object sender, RoutedEventArgs e)
    {
        if (!_context.Input.IsSolveComplete || _context.Results.SelectedSolution is null)
            return;

        _context.Results.SelectedSolution = _context.Results.Solutions.FirstOrDefault();
        NavigationService.Instance.NavigateReplacingCurrent(AppRoute.SolutionPreview);
    }
}
