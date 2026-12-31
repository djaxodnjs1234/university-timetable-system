using System.Text.Json;
using Microsoft.Data.Sqlite;
using TimetableScheduler.Data;
using TimetableScheduler.Domain;
using TimetableScheduler.Scoring;
using TimetableScheduler.Solver;
using TimetableScheduler.ViewModel;
using TimetableScheduler.ViewModel.Grid;
using TimetableScheduler.ViewModel.Pages;
using TimetableScheduler.ViewModel.Services;

namespace TimetableScheduler.Data.Tests;

public sealed class ManualFixedTimeUnlockTests : IDisposable
{
    private readonly string _dbPath = Path.Combine(Path.GetTempPath(), $"manual-fixed-unlock-{Guid.NewGuid():N}.db");

    [Fact]
    public void FixedTimeCourseCannotMoveUntilUnlocked()
    {
        var (manual, _) = CreateManual();
        var fixedCell = CellFor(manual, "FIX");
        var otherCell = CellFor(manual, "OTHER");
        manual.SelectCell(fixedCell.Day, fixedCell.Period, fixedCell.Grade, fixedCell.SubColumnIdx, fixedCell.Assignment);

        Assert.True(manual.UnlockSelectedFixedTimeCommand.CanExecute(null));
        Assert.False(manual.StageSelectedBlockCommand.CanExecute(null));
        Assert.False(manual.ApplyBlockEditorToSelectionCommand.CanExecute(null));
        Assert.Equal(ManualMoveCellState.Blocked,
            manual.Grid.EditStates[new UnifiedCellKey(0, 2, 1, 0)].State);
        Assert.False(manual.CanDropMove(0, 1, 1, 0, fixedCell.Assignment, 0, 2, 1, 0));
        Assert.False(manual.HandleDropMove(0, 1, 1, 0, fixedCell.Assignment, 0, 2, 1, 0));
        Assert.Contains("고정 해제", manual.StatusMessage);
        Assert.False(manual.EvaluateSwapDropHover(0, 1, 1, 0, fixedCell.Assignment,
            0, 3, 1, 0, otherCell.Assignment).CanSwap);
        Assert.False(manual.EvaluateCrossHover(0, 3, 1, 0, otherCell.Assignment).CanCreate);
        Assert.Equal(1, CellFor(manual, "FIX").Period);
    }

    [Fact]
    public void UnlockIsUndoableAndSavedOnlyInTheTimetableSnapshot()
    {
        var (manual, workspace) = CreateManual();
        var fixedCell = CellFor(manual, "FIX");
        manual.SelectCell(fixedCell.Day, fixedCell.Period, fixedCell.Grade, fixedCell.SubColumnIdx, fixedCell.Assignment);

        manual.UnlockSelectedFixedTimeCommand.Execute(null);
        Assert.False(CellFor(manual, "FIX").Assignment.IsFixed);
        Assert.False(manual.UnlockSelectedFixedTimeCommand.CanExecute(null));
        Assert.True(manual.CanDropMove(0, 1, 1, 0, CellFor(manual, "FIX").Assignment, 0, 2, 1, 0));

        manual.UndoCommand.Execute(null);
        Assert.True(CellFor(manual, "FIX").Assignment.IsFixed);
        Assert.False(manual.CanDropMove(0, 1, 1, 0, CellFor(manual, "FIX").Assignment, 0, 2, 1, 0));
        manual.RedoCommand.Execute(null);
        Assert.False(CellFor(manual, "FIX").Assignment.IsFixed);

        fixedCell = CellFor(manual, "FIX");
        Assert.True(manual.HandleDropMove(0, 1, 1, 0, fixedCell.Assignment, 0, 2, 1, 0));
        Assert.Equal(2, CellFor(manual, "FIX").Period);
        manual.SaveName = "Unlocked timetable";
        Assert.True(manual.TrySaveTimetable(), manual.StatusMessage);

        var saved = Assert.Single(workspace.SavedTimetables);
        var savedCourse = Assert.Single(JsonSerializer.Deserialize<AppData>(saved.SnapshotJson!)!.Courses,
            course => course.Id == "FIX");
        Assert.False(savedCourse.IsFixed);
        Assert.Empty(savedCourse.FixedSlots);
        Assert.True(Assert.Single(workspace.SchedulingSnapshot().Courses,
            course => course.Id == "FIX").IsFixed);
        Assert.DoesNotContain(workspace.ValidateSavedTimetable(saved),
            issue => issue.Code == "FixedTimeViolation");

        var reopened = new ManualEditViewModel(workspace, new NullConflictDialogService());
        reopened.LoadFromSaved(saved);
        Assert.False(CellFor(reopened, "FIX").Assignment.IsFixed);
        Assert.Equal(2, CellFor(reopened, "FIX").Period);
    }

    private (ManualEditViewModel Manual, WorkspaceService Workspace) CreateManual()
    {
        var repository = new SqliteRepository(_dbPath);
        repository.EnsureCreated();
        repository.SaveAll(new AppData(
            new List<Course>
            {
                new() { Id = "FIX", Name = "Fixed", Grade = 1, HoursPerWeek = 1,
                    ProfessorId = "P1", IsFixed = true, FixedSlots = new List<TimeSlot> { new(0, 1) } },
                new() { Id = "OTHER", Name = "Other", Grade = 1, HoursPerWeek = 1, ProfessorId = "P2" },
            },
            new List<Professor>
            {
                new() { Id = "P1", Name = "Professor 1" },
                new() { Id = "P2", Name = "Professor 2" },
            },
            new List<Room>
            {
                new() { Id = "R1", Name = "Room 1", Capacity = 30 },
                new() { Id = "R2", Name = "Room 2", Capacity = 30 },
            },
            new List<CrossGroup>(),
            new List<RetakeScenario>()));
        var workspace = new WorkspaceService(repository);
        var manual = new ManualEditViewModel(workspace, new NullConflictDialogService());
        manual.LoadFromSolution(new RankedSolution(
            new[]
            {
                new SolutionAssignment("FIX", 0, 1, "R1", "fixed"),
                new SolutionAssignment("OTHER", 0, 3, "R2", "other"),
            },
            new SolutionScore(0, 0, 0, 0, 0)));
        return (manual, workspace);
    }

    private static UnifiedCell CellFor(ManualEditViewModel manual, string courseId) =>
        Assert.Single(manual.Grid.Cells, cell => cell.Assignment.CourseId == courseId);

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        if (File.Exists(_dbPath))
            File.Delete(_dbPath);
    }
}
