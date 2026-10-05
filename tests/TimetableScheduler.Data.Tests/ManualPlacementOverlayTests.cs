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

public sealed class ManualPlacementOverlayTests : IDisposable
{
    private readonly string _dbPath = Path.Combine(Path.GetTempPath(), $"manual-placement-overlay-{Guid.NewGuid():N}.db");

    [Fact]
    public void SelectingBlock_WarnsOnlyForRoomOrProfessorOverlapDestinations()
    {
        var manual = CreateManual();
        var source = Assert.Single(manual.Grid.Cells, cell => cell.Assignment.CourseId == "A");

        manual.SelectCell(source.Day, source.Period, source.Grade, source.SubColumnIdx, source.Assignment);

        Assert.Equal(ManualMoveCellState.Warning, StateAt(manual, 2).State);
        Assert.Equal("교수 중복", StateAt(manual, 2).Reason);
        Assert.Equal(ManualMoveCellState.Warning, StateAt(manual, 3).State);
        Assert.Equal("강의실 중복", StateAt(manual, 3).Reason);
        Assert.Equal(ManualMoveCellState.Movable, StateAt(manual, 4).State);
        Assert.Equal(ManualMoveCellState.Blocked, StateAt(manual, 5).State);
        Assert.Equal("강의실·교수 중복", StateAt(manual, 6).Reason);
        Assert.True(StateAt(manual, 2).CanMove);
        Assert.True(manual.CanDropMove(0, 1, 1, 0, source.Assignment, 0, 2, 1, 0));
    }

    [Fact]
    public void StagedBlock_UsesSamePlacementWarnings()
    {
        var manual = CreateManual();
        var source = Assert.Single(manual.Grid.Cells, cell => cell.Assignment.CourseId == "A");
        manual.SelectCell(source.Day, source.Period, source.Grade, source.SubColumnIdx, source.Assignment);
        manual.StageSelectedBlockCommand.Execute(null);

        manual.SelectedStagedBlock = Assert.Single(manual.StagedBlocks);

        Assert.Equal("교수 중복", StateAt(manual, 2).Reason);
        Assert.Equal("강의실 중복", StateAt(manual, 3).Reason);
        Assert.Equal(ManualMoveCellState.Movable, StateAt(manual, 4).State);
    }

    [Fact]
    public void SelectedBlock_ResolvesRoomAndSavesNewCoteacherAndSharedRoom()
    {
        var manual = CreateManual();
        var source = Assert.Single(manual.Grid.Cells, cell => cell.Assignment.CourseId == "A");
        var assignmentWithoutRoomLabel = source.Assignment with
        {
            RoomDisplayNames = new[] { "" },
        };

        manual.SelectCell(source.Day, source.Period, source.Grade, source.SubColumnIdx, assignmentWithoutRoomLabel);
        Assert.Equal("R1", manual.NewBlockRoomName);

        manual.NewBlockCoteachProfessorNames = "New Coteacher";
        manual.NewBlockSharedRoomNames = "New Shared Room";
        manual.ApplyBlockEditorToSelectionCommand.Execute(null);

        var edited = Assert.Single(manual.Grid.Cells, cell => cell.Assignment.CourseName == "A");
        Assert.Contains("New Coteacher", edited.Assignment.CoteachProfDisplayNames);
        Assert.Contains("New Shared Room", edited.Assignment.RoomDisplayNames);
    }

    [Fact]
    public void EditedBlockRoomCanBeSavedAndReloaded()
    {
        var manual = CreateManual(fixFirstCourseRoom: true);
        var source = Assert.Single(manual.Grid.Cells, cell => cell.Assignment.CourseId == "A");
        manual.SelectCell(source.Day, source.Period, source.Grade, source.SubColumnIdx, source.Assignment);

        manual.NewBlockRoomName = "R2";
        manual.ApplyBlockEditorToSelectionCommand.Execute(null);

        Assert.Contains("변경했습니다", manual.ManualBlockStatusMessage);
        Assert.True(manual.TrySaveTimetable(), manual.StatusMessage);
        var saved = Assert.Single(new SqliteRepository(_dbPath).LoadSavedTimetables(ProjectScope.LegacyProjectId));
        Assert.Contains(saved.Assignments, assignment => assignment.RoomId == "R2" && assignment.Period == 1);
        var snapshot = JsonSerializer.Deserialize<AppData>(saved.SnapshotJson!)!;
        Assert.Equal(new[] { "R2" }, Assert.Single(snapshot.Courses,
            course => course.Id.StartsWith("manual-block-edit-", StringComparison.Ordinal)).FixedRooms);
    }

    [Fact]
    public void WholeCourseRoomEditUpdatesFixedRoomForSave()
    {
        var manual = CreateManual(fixFirstCourseRoom: true);
        var source = Assert.Single(manual.Grid.Cells, cell => cell.Assignment.CourseId == "A");
        manual.SelectCell(source.Day, source.Period, source.Grade, source.SubColumnIdx, source.Assignment);

        manual.NewBlockRoomName = "R2";
        manual.ApplyBlockEditorToWholeCourse();

        Assert.True(manual.TrySaveTimetable(), manual.StatusMessage);
        var saved = Assert.Single(new SqliteRepository(_dbPath).LoadSavedTimetables(ProjectScope.LegacyProjectId));
        Assert.Contains(saved.Assignments, assignment => assignment.CourseId == "A" && assignment.RoomId == "R2");
        Assert.Equal(new[] { "R2" }, Assert.Single(
            JsonSerializer.Deserialize<AppData>(saved.SnapshotJson!)!.Courses,
            course => course.Id == "A").FixedRooms);
    }

    [Fact]
    public void FailedSaveExplainsHiddenValidationError()
    {
        var manual = CreateManual();
        var source = Assert.Single(manual.Grid.Cells, cell => cell.Assignment.CourseId == "A");
        manual.SelectCell(source.Day, source.Period, source.Grade, source.SubColumnIdx, source.Assignment);

        manual.NewBlockRoomName = "R2";
        manual.ApplyBlockEditorToSelectionCommand.Execute(null);

        Assert.False(manual.TrySaveTimetable());
        Assert.Contains("점심", manual.StatusMessage);
    }

    [Fact]
    public void ManualBlockEditor_UsesLowestIdDefaultsForNewAndIncompleteBlocks()
    {
        var manual = CreateManual();

        manual.ResetManualBlockEditorCommand.Execute(null);

        Assert.Equal("P1", manual.NewBlockProfessorName);
        Assert.Equal("R1", manual.NewBlockRoomName);
        Assert.Equal("R1", manual.NewBlockRoomId);
        Assert.Equal(1, manual.NewBlockGrade);
        Assert.Equal(1, manual.NewBlockRowSpan);
        Assert.Equal("1", manual.NewBlockStructureText);
        Assert.Equal(1, manual.NewBlockSectionCount);

        var source = Assert.Single(manual.Grid.Cells, cell => cell.Assignment.CourseId == "A");
        var incompleteAssignment = source.Assignment with
        {
            ProfessorId = "",
            ProfessorDisplayName = "",
            Rooms = Array.Empty<string>(),
            RoomDisplayNames = Array.Empty<string>(),
        };

        manual.SelectCell(source.Day, source.Period, source.Grade, source.SubColumnIdx, incompleteAssignment);

        Assert.Equal("P1", manual.NewBlockProfessorName);
        Assert.Equal("R1", manual.NewBlockRoomName);
        Assert.Equal("R1", manual.NewBlockRoomId);
    }

    private ManualEditViewModel CreateManual(bool fixFirstCourseRoom = false)
    {
        var repository = new SqliteRepository(_dbPath);
        repository.EnsureCreated();
        repository.SaveAll(new AppData(
            new List<Course>
            {
                new() { Id = "A", Name = "A", Grade = 1, HoursPerWeek = 1, ProfessorId = "P1",
                    FixedRooms = fixFirstCourseRoom ? new List<string> { "R1" } : new List<string>() },
                new() { Id = "B", Name = "B", Grade = 2, HoursPerWeek = 1, ProfessorId = "P1" },
                new() { Id = "C", Name = "C", Grade = 3, HoursPerWeek = 1, ProfessorId = "P2" },
                new() { Id = "D", Name = "D", Grade = 2, HoursPerWeek = 1, ProfessorId = "P3" },
                new() { Id = "E", Name = "E", Grade = 1, HoursPerWeek = 1, ProfessorId = "P4" },
                new() { Id = "F", Name = "F", Grade = 2, HoursPerWeek = 1, ProfessorId = "P1" },
            },
            new[] { "P1", "P2", "P3", "P4" }
                .Select(id => new Professor { Id = id, Name = id }).ToList(),
            new[] { "R1", "R2", "R3", "R4" }
                .Select(id => new Room { Id = id, Name = id, Capacity = 30 }).ToList(),
            new List<CrossGroup>(),
            new List<RetakeScenario>()));
        var manual = new ManualEditViewModel(new WorkspaceService(repository), new NullConflictDialogService());
        manual.LoadFromSolution(new RankedSolution(
            new[]
            {
                new SolutionAssignment("A", 0, 1, "R1", "a"),
                new SolutionAssignment("B", 0, 2, "R2", "b"),
                new SolutionAssignment("C", 0, 3, "R1", "c"),
                new SolutionAssignment("D", 0, 4, "R3", "d"),
                new SolutionAssignment("E", fixFirstCourseRoom ? 1 : 0,
                    fixFirstCourseRoom ? 1 : 5, "R4", "e"),
                new SolutionAssignment("F", 0, 6, "R1", "f"),
            },
            new SolutionScore(0, 0, 0, 0, 0)));
        return manual;
    }

    private static EditCellState StateAt(ManualEditViewModel manual, int period) =>
        manual.Grid.EditStates[new UnifiedCellKey(0, period, 1, 0)];

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        if (File.Exists(_dbPath))
            File.Delete(_dbPath);
    }
}
