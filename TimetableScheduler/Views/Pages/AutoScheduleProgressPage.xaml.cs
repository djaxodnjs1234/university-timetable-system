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

        if (_started)
            return;

        _started = true;
        await RunGenerationAsync();
    }

    protected override void OnNavigatedFrom(NavigationEventArgs e)
    {
        base.OnNavigatedFrom(e);
        _elapsedTimer.Stop();
        _context.Input.PropertyChanged -= Input_PropertyChanged;
    }

    private async Task RunGenerationAsync()
    {
        try
        {
            AutoScheduleProgressRing.IsActive = true;
            UpdateProgressUi();

            if (_context.Input.SolveCommand is not IAsyncRelayCommand solveCommand
                || !solveCommand.CanExecute(null))
            {
                SolverStatusText.Text = "자동 편성을 실행할 수 있는 입력 데이터가 없습니다.";
                NavigationService.Instance.Navigate(AppRoute.AutoScheduleFailure);
                return;
            }

            await solveCommand.ExecuteAsync(null);
            UpdateProgressUi();

            if (_context.Input.IsSolveComplete && _context.Results.SelectedSolution is not null)
            {
                SolverStatusText.Text = "후보 생성을 완료했습니다. 후보를 선택하기 전에는 시간표로 저장되지 않습니다.";
                ProgressPreviewGrid.SetGrid(_context.Results.Unified, "");
                NavigationService.Instance.NavigateReplacingCurrent(AppRoute.SolutionComparison);
                return;
            }

            _context.FinishSchedulingRun(_context.Input.StatusMessage == "취소됨" ? "CANCELLED" : "FAILED", _context.Input.StatusMessage);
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
        ProgressMetric.Value = $"{percent:0}%";
        ElapsedMetric.Value = elapsed.ToString(@"mm\:ss");
        CandidateMetric.Value = $"{input.RankedResults.Count} / {input.TotalSolutions}";
        ScoreMetric.Value = input.RankedResults.Count == 0
            ? "-"
            : Math.Round(input.RankedResults.Max(row => row.Score.Total), 3).ToString("0.###");

        CurrentSchedulePhaseText.Text = string.IsNullOrWhiteSpace(input.StatusMessage)
            ? "자동 편성 대기"
            : input.StatusMessage;
        ElapsedTimeText.Text = $"경과 시간: {elapsed:mm\\:ss}";
        RemainingTimeText.Text = input.IsSolving
            ? $"제한 시간까지: {TimeSpan.FromSeconds(remainingSeconds):mm\\:ss}"
            : input.IsSolveComplete ? "생성 완료" : "대기";
        GeneratedSolutionCountText.Text = $"생성 후보 수: {input.RankedResults.Count} / {input.TotalSolutions}";
        BestScoreText.Text = input.RankedResults.Count == 0
            ? "현재 최고 점수: -"
            : $"현재 최고 점수: {input.RankedResults.Max(row => row.Score.Total):0.###}";
        CurrentStatusText.Text = $"진행 단계 {current} / {total} · {input.RankedResults.Count}개 후보가 생성되었습니다.";
        SolverStatusText.Text = string.IsNullOrWhiteSpace(input.StatusMessage)
            ? "계산 엔진 상태를 기다리는 중입니다."
            : input.StatusMessage;
        if (!string.IsNullOrWhiteSpace(input.StatusMessage) && input.StatusMessage != _lastLoggedStatus)
        {
            _lastLoggedStatus = input.StatusMessage;
            _context.AddSchedulingRunLog("INFO", input.StatusMessage);
            ReloadRunLogs();
        }
        RunStatusBadge.Value = input.IsSolving ? "실행 중" : input.IsSolveComplete ? "생성 완료" : "대기";
        RunStatusBadge.Variant = input.IsSolveComplete ? "Success" : input.IsSolving ? "Info" : "Warning";

        if (_context.Results.SelectedSolution is not null)
            ProgressPreviewGrid.SetGrid(_context.Results.Unified, "");
    }

    private void UpdateRunSummary()
    {
        var input = _context.Input;
        var enabledSoftRules = new[] { input.UseSc01, input.UseSc02, input.UseSc03, input.UseSc04 }.Count(value => value);
        RunSummaryText.Text =
            $"후보 {input.TotalSolutions}개 · 제한 {input.TimeLimitSec}초\n" +
            $"점심시간: {input.SelectedLunchPolicy?.Display ?? "미선택"}\n" +
            $"재수강 고려: {(input.ConsiderRetakeStudents ? "사용" : "사용 안 함")} · 선호 조건 {enabledSoftRules}개";
        RunSummaryText.Text += $"\n다양성 {input.DiversityLevel} · 시드 {input.RandomSeed} · 유지율 {input.ExistingTimetableRetentionRate:0.#}% · 선호 가중치 {input.PreferenceWeight:0.##}";
    }

    private void ApplyResponsiveLayout(double width)
    {
        ProgressStepIndicator.SetAvailableWidth(width);
        var narrow = width < 900;
        ProgressMetricColumn3.Width = narrow ? new GridLength(0) : new GridLength(1, GridUnitType.Star);
        ProgressMetricColumn4.Width = narrow ? new GridLength(0) : new GridLength(1, GridUnitType.Star);
        Grid.SetRow(CandidateMetric, narrow ? 1 : 0);
        Grid.SetColumn(CandidateMetric, narrow ? 0 : 2);
        Grid.SetRow(ScoreMetric, narrow ? 1 : 0);
        Grid.SetColumn(ScoreMetric, narrow ? 1 : 3);
        ProgressSideColumn.Width = narrow ? new GridLength(0) : new GridLength(2, GridUnitType.Star);
        Grid.SetRow(ProgressSidePanel, narrow ? 1 : 0);
        Grid.SetColumn(ProgressSidePanel, narrow ? 0 : 1);
        ProgressSidePanel.Margin = narrow ? new Thickness(0, 16, 0, 0) : new Thickness(0);
    }

    private void ReloadRunLogs()
    {
        RunLogLines.Clear();
        foreach (var log in _context.CurrentSchedulingRun?.Logs ?? Array.Empty<TimetableScheduler.Data.SchedulingRunLogRecord>())
            RunLogLines.Add($"{log.CreatedAt:HH:mm:ss}  [{log.Level}] {log.Message}");
    }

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
}
