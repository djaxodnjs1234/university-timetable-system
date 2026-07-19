using System.Linq;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using TimetableScheduler.Navigation;
using TimetableScheduler.Services;
using TimetableScheduler.ViewModel.Grid;

namespace TimetableScheduler.Views.Pages;

public sealed partial class SolutionPreviewPage : Page
{
    private readonly SchedulerAppContext _context;
    private readonly TimetableGridViewModel _previewGrid = new();

    public SolutionPreviewPage()
    {
        InitializeComponent();
        _context = App.GetRequiredService<SchedulerAppContext>();
        PreviousSolutionButton.Click += PreviousSolutionButton_Click;
        NextSolutionButton.Click += NextSolutionButton_Click;
        KeepCurrentSolutionButton.Click += KeepCurrentSolutionButton_Click;
        SelectCurrentSolutionButton.Click += SelectCurrentSolutionButton_Click;
        EditCurrentSolutionButton.Click += EditCurrentSolutionButton_Click;
        BackToSolutionComparisonButton.Click += BackToSolutionComparisonButton_Click;
        Refresh();
    }

    private void Refresh()
    {
        var selected = _context.Results.SolutionCards.FirstOrDefault(card => card.IsSelected)
            ?? _context.Results.SolutionCards.FirstOrDefault();
        if (selected is null)
        {
            SolutionPreviewStatusText.Text = "선택된 후보 없음";
            SolutionCounterText.Text = "후보 - / -";
            SolutionTimetableGrid.SetGrid((TimetableGridViewModel?)null, "후보 시간표");
            return;
        }

        _context.Results.SelectedSolution = selected.Solution;
        var snapshot = _context.Results.CurrentSnapshot;
        _previewGrid.Render(
            selected.Solution.Assignment,
            snapshot.Courses,
            professors: snapshot.Professors,
            rooms: snapshot.Rooms,
            schedulePolicy: snapshot.SchedulePolicy,
            lunchPeriodsByDay: selected.Solution.LunchPeriodsByDay);
        SolutionTimetableGrid.SetGrid(_previewGrid, $"후보 {selected.Rank} 시간표");
        SolutionPreviewStatusText.Text =
            $"{(selected.Rank == 1 ? "추천" : "후보")} · 점수 {selected.Solution.Score.Total:0.###} · 배정 {selected.Solution.Assignment.Count}개";
        SolutionCounterText.Text = $"후보 {selected.Rank} / {_context.Results.SolutionCards.Count}";
    }

    private void MoveSelection(int delta)
    {
        if (_context.Results.SolutionCards.Count == 0)
            return;

        var selectedIndex = _context.Results.SolutionCards
            .Select((card, index) => new { card, index })
            .FirstOrDefault(item => item.card.IsSelected)?.index ?? 0;
        var nextIndex = (selectedIndex + delta + _context.Results.SolutionCards.Count) % _context.Results.SolutionCards.Count;
        _context.Results.SelectedSolution = _context.Results.SolutionCards[nextIndex].Solution;
        Refresh();
    }

    private void PreviousSolutionButton_Click(object sender, RoutedEventArgs args) => MoveSelection(-1);
    private void NextSolutionButton_Click(object sender, RoutedEventArgs args) => MoveSelection(1);

    private void KeepCurrentSolutionButton_Click(object sender, RoutedEventArgs args)
    {
        var selected = _context.Results.SolutionCards.FirstOrDefault(card => card.IsSelected);
        if (selected is not null && _context.Results.KeepSolutionCommand.CanExecute(selected))
            _context.Results.KeepSolutionCommand.Execute(selected);
        _context.RefreshSelection();
        Refresh();
    }

    private void SelectCurrentSolutionButton_Click(object sender, RoutedEventArgs args) => NavigationService.Instance.Navigate(AppRoute.SolutionComparison);
    private void EditCurrentSolutionButton_Click(object sender, RoutedEventArgs args)
    {
        var selected = _context.Results.SolutionCards.FirstOrDefault(card => card.IsSelected)
            ?? _context.Results.SolutionCards.FirstOrDefault();
        if (selected is null)
            return;

        _context.Results.SelectedSolution = selected.Solution;
        if (_context.StartManualEditFromSelectedSolution())
            NavigationService.Instance.Navigate(AppRoute.ManualEdit);
    }

    private void BackToSolutionComparisonButton_Click(object sender, RoutedEventArgs args) => NavigationService.Instance.Navigate(AppRoute.SolutionComparison);

    protected override void OnNavigatedTo(NavigationEventArgs args)
    {
        base.OnNavigatedTo(args);
        Refresh();
    }
}
