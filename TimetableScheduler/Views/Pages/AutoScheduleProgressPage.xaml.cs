using System;
using System.ComponentModel;
using System.Linq;
using CommunityToolkit.Mvvm.Input;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using TimetableScheduler.Navigation;
using TimetableScheduler.Services;
using TimetableScheduler.ViewModel.Grid;

namespace TimetableScheduler.Views.Pages;

public sealed partial class AutoScheduleProgressPage : Page
{
    private readonly SchedulerAppContext _context;
    private readonly TimetableGridViewModel _previewGrid = new();
    private bool _started;
    private bool _navigatedAway;

    public AutoScheduleProgressPage()
    {
        InitializeComponent();
        _context = App.GetRequiredService<SchedulerAppContext>();
        StopAutoScheduleButton.Click += StopAutoScheduleButton_Click;
        MinimizeAutoScheduleButton.Click += MinimizeAutoScheduleButton_Click;
        ViewDetailedLogButton.IsEnabled = false;
        CopySolverLogButton.IsEnabled = false;
        SaveSolverLogButton.IsEnabled = false;
        RefreshProgress();
    }

    protected override void OnNavigatedTo(NavigationEventArgs args)
    {
        base.OnNavigatedTo(args);
        _context.Input.PropertyChanged += Input_PropertyChanged;
        RefreshProgress();

        if (!_started && !_context.Input.IsSolving && !_context.Input.IsSolveComplete)
            _ = RunSolveAsync();
    }

    protected override void OnNavigatedFrom(NavigationEventArgs args)
    {
        base.OnNavigatedFrom(args);
        _context.Input.PropertyChanged -= Input_PropertyChanged;
    }

    private async System.Threading.Tasks.Task RunSolveAsync()
    {
        _started = true;
        AutoScheduleProgressRing.IsActive = true;
        RefreshProgress();

        if (_context.Input.SolveCommand is IAsyncRelayCommand command && command.CanExecute(null))
            await command.ExecuteAsync(null);

        RefreshProgress();
        AutoScheduleProgressRing.IsActive = false;

        if (_navigatedAway)
            return;

        if (_context.Input.IsSolveComplete)
            NavigationService.Instance.Navigate(AppRoute.SolutionComparison);
        else
            NavigationService.Instance.Navigate(AppRoute.AutoScheduleFailure);
    }

    private void Input_PropertyChanged(object? sender, PropertyChangedEventArgs args)
    {
        RefreshProgress();
    }

    private void RefreshProgress()
    {
        var total = Math.Max(1, _context.Input.ProgressTotal == 0 ? _context.Input.TotalSolutions : _context.Input.ProgressTotal);
        var current = Math.Clamp(_context.Input.ProgressCurrent, 0, total);
        var percent = Math.Round((double)current / total * 100);

        AutoScheduleProgressRing.IsActive = _context.Input.IsSolving;
        AutoScheduleProgressBar.Value = percent;
        ProgressPercentText.Text = $"{percent}%";
        CurrentSchedulePhaseText.Text = string.IsNullOrWhiteSpace(_context.Input.StatusMessage)
            ? "자동 편성 대기 중"
            : _context.Input.StatusMessage;
        ElapsedTimeText.Text = $"진행률: {percent}%";
        RemainingTimeText.Text = _context.Input.IsSolving ? "Solver 실행 중" : "Solver 대기";
        GeneratedSolutionCountText.Text = $"생성 후보 수: {_context.Input.UniqueSolutionsFound} / {_context.Input.TotalSolutions}";
        ProgressLogText.Text =
            $"{CurrentSchedulePhaseText.Text}\n" +
            $"진행 {current} / {total}\n" +
            $"후보 {_context.Input.UniqueSolutionsFound}개";

        var best = _context.Results.SolutionCards.FirstOrDefault();
        BestScoreText.Text = best is null
            ? "현재 최고 점수: -"
            : $"현재 최고 점수: {Math.Round(best.Solution.Score.Total, 3)}";

        if (best is null)
        {
            CurrentSolutionPreviewGrid.SetGrid((TimetableGridViewModel?)null, "현재 생성 후보");
            return;
        }

        var snapshot = _context.Results.CurrentSnapshot;
        _previewGrid.Render(
            best.Solution.Assignment,
            snapshot.Courses,
            professors: snapshot.Professors,
            rooms: snapshot.Rooms,
            schedulePolicy: snapshot.SchedulePolicy,
            lunchPeriodsByDay: best.Solution.LunchPeriodsByDay);
        CurrentSolutionPreviewGrid.SetGrid(_previewGrid, $"후보 {best.Rank} 시간표");
    }

    private void StopAutoScheduleButton_Click(object sender, RoutedEventArgs args)
    {
        if (_context.Input.CancelCommand.CanExecute(null))
            _context.Input.CancelCommand.Execute(null);
    }

    private void MinimizeAutoScheduleButton_Click(object sender, RoutedEventArgs args)
    {
        _navigatedAway = true;
        NavigationService.Instance.Navigate(AppRoute.Home);
    }
}
