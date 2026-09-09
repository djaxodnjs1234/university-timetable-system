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

public sealed class FixedTimeViolationVisualTests : IDisposable
{
    private readonly string _dbPath = Path.Combine(Path.GetTempPath(), $"fixed-time-visual-{Guid.NewGuid():N}.db");

    [Fact]
    public void FixedTimeViolation_LabelsOnlyTheFixedCourseBlock()
    {
        var manual = CreateManualEditor();

        manual.LoadFromSolution(new RankedSolution(
            new List<SolutionAssignment>
            {
                new("FIX-01", 0, 1, "R1", "fixed-slot"),
                new("OTHER-01", 0, 1, "R2", "other-slot"),
            },
            new SolutionScore(0, 0, 0, 0, 0)));

        var fixedKey = KeyFor(manual.Grid.Cells.Single(cell => cell.Assignment.CourseId == "FIX-01"));
        var otherKey = KeyFor(manual.Grid.Cells.Single(cell => cell.Assignment.CourseId == "OTHER-01"));

        Assert.Equal("고정시간 이탈", manual.Grid.ViolationLabels[fixedKey]);
        Assert.DoesNotContain(otherKey, manual.Grid.ViolationLabels.Keys);
    }

    [Fact]
    public void FixedTimeViolation_WithoutFixedCourseBlock_DoesNotLabelAnotherCourse()
    {
        var manual = CreateManualEditor();

        manual.LoadFromSolution(new RankedSolution(
            new List<SolutionAssignment>
            {
                new("OTHER-01", 0, 1, "R2", "other-slot"),
            },
            new SolutionScore(0, 0, 0, 0, 0)));

        var otherKey = KeyFor(manual.Grid.Cells.Single(cell => cell.Assignment.CourseId == "OTHER-01"));

        Assert.Contains(manual.Conflicts, conflict => conflict.Type == ConflictType.FixedTimeViolation);
        Assert.DoesNotContain(otherKey, manual.Grid.ViolationLabels.Keys);
    }

    private ManualEditViewModel CreateManualEditor()
    {
        var repository = new SqliteRepository(_dbPath);
        repository.EnsureCreated();
        repository.SaveAll(new AppData(
            new List<Course>
            {
                new()
                {
                    Id = "FIX-01",
                    Name = "Fixed",
                    Grade = 2,
                    HoursPerWeek = 2,
                    ProfessorId = "P1",
                    IsFixed = true,
                    FixedSlots = new List<TimeSlot> { new(0, 1), new(1, 1) },
                },
                new()
                {
                    Id = "OTHER-01",
                    Name = "Other",
                    Grade = 3,
                    HoursPerWeek = 1,
                    ProfessorId = "P2",
                },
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
        return new ManualEditViewModel(new WorkspaceService(repository), new NullConflictDialogService());
    }

    private static UnifiedCellKey KeyFor(UnifiedCell cell) =>
        new(cell.Day, cell.Period, cell.Grade, cell.SubColumnIdx);

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        if (File.Exists(_dbPath))
            File.Delete(_dbPath);
    }
}
