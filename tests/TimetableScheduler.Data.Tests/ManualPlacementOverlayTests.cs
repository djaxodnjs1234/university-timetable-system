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
    public void SelectedBlock_WarnsForPrimaryProfessorUnavailableTime()
    {
        var manual = CreateManual(configureInputs: (_, professors) =>
        {
            professors.Single(professor => professor.Id == "P1").UnavailableSlots.Add(new TimeSlot(0, 4));
            professors.Single(professor => professor.Id == "P4").UnavailableSlots.Add(new TimeSlot(0, 7));
        });
        var source = Assert.Single(manual.Grid.Cells, cell => cell.Assignment.CourseId == "A");

        manual.SelectCell(source.Day, source.Period, source.Grade, source.SubColumnIdx, source.Assignment);

        Assert.Equal(ManualMoveCellState.Warning, StateAt(manual, 4).State);
        Assert.Equal("교수 불가시간", StateAt(manual, 4).Reason);
        Assert.True(StateAt(manual, 4).CanMove);
        Assert.Equal(ManualMoveCellState.Movable, StateAt(manual, 7).State);
    }

    [Fact]
    public void SelectedBlock_ShowsOverlapAndUnavailableTimeTogether()
    {
        var manual = CreateManual(configureInputs: (_, professors) =>
            professors.Single(professor => professor.Id == "P1").UnavailableSlots.Add(new TimeSlot(0, 2)));
        var source = Assert.Single(manual.Grid.Cells, cell => cell.Assignment.CourseId == "A");

        manual.SelectCell(source.Day, source.Period, source.Grade, source.SubColumnIdx, source.Assignment);

        Assert.Equal(ManualMoveCellState.Warning, StateAt(manual, 2).State);
        Assert.Equal("교수 중복·교수 불가시간", StateAt(manual, 2).Reason);
    }

    [Fact]
    public void StagedBlock_WarnsForCoteacherUnavailableTime()
    {
        var manual = CreateManual(configureInputs: (courses, professors) =>
        {
            courses.Single(course => course.Id == "A").CoteachProfs.Add("P2");
            professors.Single(professor => professor.Id == "P2").UnavailableSlots.Add(new TimeSlot(0, 4));
        });
        var source = Assert.Single(manual.Grid.Cells, cell => cell.Assignment.CourseId == "A");
        manual.SelectCell(source.Day, source.Period, source.Grade, source.SubColumnIdx, source.Assignment);
        manual.StageSelectedBlockCommand.Execute(null);

        manual.SelectedStagedBlock = Assert.Single(manual.StagedBlocks);

        Assert.Equal(ManualMoveCellState.Warning, StateAt(manual, 4).State);
        Assert.Equal("교수 불가시간", StateAt(manual, 4).Reason);
    }

    [Fact]
    public void SavedSnapshot_UsesItsProfessorUnavailableTime()
    {
        var manual = CreateManual();
        var snapshot = new SqliteRepository(_dbPath).LoadAll();
        snapshot.Professors.Single(professor => professor.Id == "P1")
            .UnavailableSlots.Add(new TimeSlot(0, 4));
        manual.LoadFromSnapshot(snapshot, Assert.IsType<RankedSolution>(manual.BaseSolution), "Saved");
        var source = Assert.Single(manual.Grid.Cells, cell => cell.Assignment.CourseId == "A");

        manual.SelectCell(source.Day, source.Period, source.Grade, source.SubColumnIdx, source.Assignment);

        Assert.Equal("교수 불가시간", StateAt(manual, 4).Reason);
    }

    [Fact]
    public void TwoPeriodBlock_WarnsWhenSecondPeriodIsUnavailable()
    {
        var manual = CreateManual(twoPeriodFirstCourse: true, configureInputs: (_, professors) =>
            professors.Single(professor => professor.Id == "P1").UnavailableSlots.Add(new TimeSlot(0, 8)));
        var source = Assert.Single(manual.Grid.Cells, cell => cell.Assignment.CourseId == "A");
        Assert.Equal(2, source.Assignment.RowSpan);

        manual.SelectCell(source.Day, source.Period, source.Grade, source.SubColumnIdx, source.Assignment);

        Assert.Equal(ManualMoveCellState.Warning, StateAt(manual, 7).State);
        Assert.Equal("교수 불가시간", StateAt(manual, 7).Reason);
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
    public void ResetAfterEditingSavedTimetableRestoresAssignmentsCourseDataAndStagedBlocks()
    {
        var manual = CreateManual(fixFirstCourseRoom: true);
        var original = manual.BuildConstraintEditContext();
        var record = new SavedTimetableRecord(
            "saved", "Saved", DateTime.UtcNow,
            original.Handoff.Solution.Assignment.Select(assignment => new TimetableAssignmentRow(
                assignment.CourseId, assignment.Day, assignment.Period, assignment.RoomId, assignment.AssignmentId)).ToList(),
            SnapshotJson: JsonSerializer.Serialize(original.Snapshot));
        manual.LoadFromSavedTimetable(record);

        var source = Assert.Single(manual.Grid.Cells, cell => cell.Assignment.CourseId == "A");
        manual.SelectCell(source.Day, source.Period, source.Grade, source.SubColumnIdx, source.Assignment);
        manual.NewBlockRoomName = "R2";
        manual.ApplyBlockEditorToWholeCourse();
        var edited = Assert.Single(manual.Grid.Cells, cell => cell.Assignment.CourseId == "A");
        manual.SelectCell(edited.Day, edited.Period, edited.Grade, edited.SubColumnIdx, edited.Assignment);
        manual.StageSelectedBlockCommand.Execute(null);
        Assert.Single(manual.StagedBlocks);
        Assert.True(manual.HasUnsavedChanges);

        manual.ResetCommand.Execute(null);

        Assert.Empty(manual.StagedBlocks);
        Assert.Contains(manual.Grid.Cells, cell => cell.Assignment.CourseId == "A" && cell.Period == 1 && cell.Assignment.Rooms.Contains("R1"));
        Assert.Equal(new[] { "R1" }, Assert.Single(manual.BuildConstraintEditContext().Snapshot.Courses,
            course => course.Id == "A").FixedRooms);
        Assert.False(manual.HasUnsavedChanges);

        manual.UndoCommand.Execute(null);
        Assert.Single(manual.StagedBlocks);
        Assert.Equal(new[] { "R2" }, Assert.Single(manual.BuildConstraintEditContext().Snapshot.Courses,
            course => course.Id == "A").FixedRooms);
    }

    [Fact]
    public void ResetAfterIntermediateSaveRestoresManualEditEntryState()
    {
        var manual = CreateManual(fixFirstCourseRoom: true);
        manual.SaveName = "Reset checkpoint";
        var source = Assert.Single(manual.Grid.Cells, cell => cell.Assignment.CourseId == "A");
        manual.SelectCell(source.Day, source.Period, source.Grade, source.SubColumnIdx, source.Assignment);
        manual.NewBlockRoomName = "R2";
        manual.ApplyBlockEditorToWholeCourse();
        Assert.True(manual.TrySaveTimetable(), manual.StatusMessage);
        Assert.False(manual.HasUnsavedChanges);

        var savedCell = Assert.Single(manual.Grid.Cells, cell => cell.Assignment.CourseId == "A");
        manual.SelectCell(savedCell.Day, savedCell.Period, savedCell.Grade, savedCell.SubColumnIdx, savedCell.Assignment);
        manual.StageSelectedBlockCommand.Execute(null);
        Assert.Single(manual.StagedBlocks);

        manual.ResetCommand.Execute(null);

        Assert.Empty(manual.StagedBlocks);
        Assert.Contains(manual.Grid.Cells, cell => cell.Assignment.CourseId == "A" && cell.Assignment.Rooms.Contains("R1"));
        Assert.Equal(new[] { "R1" }, Assert.Single(manual.BuildConstraintEditContext().Snapshot.Courses,
            course => course.Id == "A").FixedRooms);
        Assert.True(manual.HasUnsavedChanges);

        manual.UndoCommand.Execute(null);
        Assert.Single(manual.StagedBlocks);
        Assert.Equal(new[] { "R2" }, Assert.Single(manual.BuildConstraintEditContext().Snapshot.Courses,
            course => course.Id == "A").FixedRooms);

        manual.ResetCommand.Execute(null);
        Assert.True(manual.TrySaveTimetable(), manual.StatusMessage);
        Assert.False(manual.HasUnsavedChanges);
        var saved = Assert.Single(new SqliteRepository(_dbPath).LoadSavedTimetables(ProjectScope.LegacyProjectId));
        Assert.Contains(saved.Assignments, assignment => assignment.CourseId == "A" && assignment.RoomId == "R1");
    }

    [Fact]
    public void DraftSaveKeepsLunchConflictForFinalization()
    {
        var manual = CreateManual();
        var source = Assert.Single(manual.Grid.Cells, cell => cell.Assignment.CourseId == "A");
        manual.SelectCell(source.Day, source.Period, source.Grade, source.SubColumnIdx, source.Assignment);

        manual.NewBlockRoomName = "R2";
        manual.ApplyBlockEditorToSelectionCommand.Execute(null);

        Assert.True(manual.TrySaveTimetable(), manual.StatusMessage);
        var workspace = new WorkspaceService(new SqliteRepository(_dbPath));
        var saved = Assert.Single(workspace.SavedTimetables);
        Assert.True(saved.IsDraft);
        Assert.Contains(workspace.ValidateSavedTimetable(saved), issue => issue.Code == "LunchConflict" && issue.IsError);
        Assert.Throws<InvalidOperationException>(() => workspace.FinalizeSavedTimetable(saved.Id));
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

    private ManualEditViewModel CreateManual(
        bool fixFirstCourseRoom = false,
        bool twoPeriodFirstCourse = false,
        Action<List<Course>, List<Professor>>? configureInputs = null)
    {
        var repository = new SqliteRepository(_dbPath);
        repository.EnsureCreated();
        var courses = new List<Course>
            {
                new() { Id = "A", Name = "A", Grade = 1, HoursPerWeek = twoPeriodFirstCourse ? 2 : 1,
                    BlockStructure = twoPeriodFirstCourse ? new List<int> { 2 } : new List<int>(),
                    ProfessorId = "P1", FixedRooms = fixFirstCourseRoom ? new List<string> { "R1" } : new List<string>() },
                new() { Id = "B", Name = "B", Grade = 2, HoursPerWeek = 1, ProfessorId = "P1" },
                new() { Id = "C", Name = "C", Grade = 3, HoursPerWeek = 1, ProfessorId = "P2" },
                new() { Id = "D", Name = "D", Grade = 2, HoursPerWeek = 1, ProfessorId = "P3" },
                new() { Id = "E", Name = "E", Grade = 1, HoursPerWeek = 1, ProfessorId = "P4" },
                new() { Id = "F", Name = "F", Grade = 2, HoursPerWeek = 1, ProfessorId = "P1" },
            };
        var professors = new[] { "P1", "P2", "P3", "P4" }
            .Select(id => new Professor { Id = id, Name = id }).ToList();
        configureInputs?.Invoke(courses, professors);
        repository.SaveAll(new AppData(
            courses,
            professors,
            new[] { "R1", "R2", "R3", "R4" }
                .Select(id => new Room { Id = id, Name = id, Capacity = 30 }).ToList(),
            new List<CrossGroup>(),
            new List<RetakeScenario>()));
        foreach (var professor in professors.Where(professor => professor.UnavailableSlots.Count > 0))
            repository.SaveProfessorTimePreferences(ProjectScope.LegacyProjectId, professor.Id,
                professor.UnavailableSlots.Select(slot => new ProfessorTimePreferenceRecord(
                    ProjectScope.LegacyProjectId, professor.Id, slot.Day, slot.Period, ProjectInputState.Unavailable)));
        var manual = new ManualEditViewModel(new WorkspaceService(repository), new NullConflictDialogService());
        var assignments = new List<SolutionAssignment>
            {
                new SolutionAssignment("A", 0, 1, "R1", "a"),
                new SolutionAssignment("B", 0, 2, "R2", "b"),
                new SolutionAssignment("C", 0, 3, "R1", "c"),
                new SolutionAssignment("D", 0, 4, "R3", "d"),
                new SolutionAssignment("E", fixFirstCourseRoom ? 1 : 0,
                    fixFirstCourseRoom ? 1 : 5, "R4", "e"),
                new SolutionAssignment("F", 0, 6, "R1", "f"),
            };
        if (twoPeriodFirstCourse)
            assignments.Insert(1, new SolutionAssignment("A", 0, 2, "R1", "a2"));
        manual.LoadFromSolution(new RankedSolution(
            assignments,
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
