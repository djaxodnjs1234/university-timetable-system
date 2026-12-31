using Microsoft.Data.Sqlite;
using TimetableScheduler.Data;
using TimetableScheduler.Domain;
using TimetableScheduler.Solver;
using TimetableScheduler.ViewModel;
using TimetableScheduler.ViewModel.Pages;
using TimetableScheduler.ViewModel.Services;

namespace TimetableScheduler.Data.Tests;

public sealed class DraftSaveRegressionTests : IDisposable
{
    private readonly string _db = Path.Combine(Path.GetTempPath(), $"draft-228-{Guid.NewGuid():N}.db");
    private readonly List<string> _additionalFiles = new();

    private static Course Course(string id, params int[] blocks) => new()
    {
        Id = id, Name = id, Grade = 1, ProfessorId = "P1", CourseType = "전필",
        HoursPerWeek = blocks.Sum(), BlockStructure = blocks.ToList(),
    };

    private (SqliteRepository Repository, WorkspaceService Workspace) CreateWorkspace(bool multiRoom = false)
    {
        var repository = new SqliteRepository(_db);
        repository.EnsureCreated();
        var workspace = new WorkspaceService(repository);
        workspace.CreateEmptyProject("임시 저장 확인", 2026, "1학기");
        workspace.AddProfessor(new Professor { Id = "P1", Name = "교수1" });
        workspace.AddProfessor(new Professor { Id = "P2", Name = "교수2" });
        workspace.AddRoom(new Room { Id = "R1", Name = "강의실1", Capacity = 60 });
        workspace.AddRoom(new Room { Id = "R2", Name = "강의실2", Capacity = 60 });
        var course = Course("C1", 2);
        if (multiRoom)
        {
            course.FixedRooms.AddRange(new[] { "R1", "R2" });
            course.CoteachProfs.Add("P2");
        }
        workspace.AddCourse(course);
        return (repository, workspace);
    }

    private static SavedTimetableRecord SaveInitial(WorkspaceService workspace, bool multiRoom = false) =>
        workspace.SaveTimetable("작업 중", Enumerable.Range(1, 2)
            .SelectMany(period => (multiRoom ? new[] { "R1", "R2" } : new[] { "R1" })
                .Select(room => new SolutionAssignment("C1", 0, period, room, "A1"))).ToList());

    private static ManualEditViewModel Open(WorkspaceService workspace, SavedTimetableRecord saved)
    {
        var editor = new ManualEditViewModel(workspace, new NullConflictDialogService());
        editor.LoadFromSavedTimetable(saved);
        return editor;
    }

    private static void StageFirst(ManualEditViewModel editor)
    {
        var cell = editor.Grid.Cells.First(cell => cell.Assignment.CourseId == "C1");
        editor.SelectCell(cell.Day, cell.Period, cell.Grade, cell.SubColumnIdx, cell.Assignment);
        editor.StageSelectedBlockCommand.Execute(null);
        Assert.Single(editor.StagedBlocks);
    }

    [Fact]
    public void RuleViolationsCanBeSavedAndReopenedButCannotBeFinalized()
    {
        var (_, workspace) = CreateWorkspace();
        var saved = workspace.SaveTimetable("점심 포함 작업", new[]
        {
            new SolutionAssignment("C1", 0, 5, "R1", "A1"),
            new SolutionAssignment("C1", 0, 6, "R1", "A1"),
        });

        var reloaded = new WorkspaceService(new SqliteRepository(_db));
        var roundTrip = Assert.Single(reloaded.SavedTimetables);
        Assert.True(roundTrip.IsDraft);
        Assert.Equal(saved.Assignments, roundTrip.Assignments);
        Assert.Contains(reloaded.ValidateSavedTimetable(roundTrip), issue => issue.IsError);
        Assert.Throws<InvalidOperationException>(() => reloaded.FinalizeSavedTimetable(roundTrip.Id));
    }

    [Fact]
    public void InvalidDraftExportsRealExcelAndRemainsUnfinalizable()
    {
        var (_, workspace) = CreateWorkspace();
        var saved = workspace.SaveTimetable("오류가 있는 시간표", new[]
        {
            new SolutionAssignment("C1", 0, 5, "R1", "A1"),
            new SolutionAssignment("C1", 0, 6, "R1", "A1"),
        });
        var editor = Open(workspace, saved);
        Assert.True(editor.SaveCurrentForExport(), editor.StatusMessage);
        var output = _db + ".xlsx";
        _additionalFiles.Add(output);
        editor.ExportXlsxCommand.Execute(output);
        Assert.Contains("오류", editor.StatusMessage);
        Assert.Equal(2, TimetableXlsxService.Import(output).Count);
        Assert.Throws<InvalidOperationException>(() => workspace.FinalizeSavedTimetable(saved.Id));
    }

    [Fact]
    public void ExportWithStagedClassPreservesDraftAndWritesOnlyPlacedRows()
    {
        var (_, workspace) = CreateWorkspace();
        var editor = Open(workspace, SaveInitial(workspace));
        StageFirst(editor);
        Assert.True(editor.SaveCurrentForExport(), editor.StatusMessage);
        var output = _db + ".staged.xlsx";
        _additionalFiles.Add(output);
        editor.ExportXlsxCommand.Execute(output);
        Assert.Empty(TimetableXlsxService.Import(output));
        Assert.Single(editor.StagedBlocks);
        var saved = Assert.Single(workspace.SavedTimetables);
        Assert.Single(saved.StagedBlocks);
        Assert.True(saved.IsDraft);
        Assert.Throws<InvalidOperationException>(() => workspace.FinalizeSavedTimetable(saved.Id));
    }

    [Fact]
    public void StagedMultiRoomBlockSurvivesSaveReloadPlacementUndoAndRedo()
    {
        var (_, workspace) = CreateWorkspace(multiRoom: true);
        var editor = Open(workspace, SaveInitial(workspace, multiRoom: true));
        StageFirst(editor);
        var original = Assert.Single(editor.StagedBlocks);

        Assert.True(editor.TrySaveTimetable(), editor.StatusMessage);
        Assert.False(editor.HasUnsavedChanges);
        Assert.True(editor.ValidateBeforeExport());
        Assert.Contains("미배치", editor.StatusMessage);

        var reloaded = new WorkspaceService(new SqliteRepository(_db));
        var saved = Assert.Single(reloaded.SavedTimetables);
        Assert.True(saved.IsDraft);
        Assert.Single(saved.StagedBlocks);
        var resumed = Open(reloaded, saved);
        var restored = Assert.Single(resumed.StagedBlocks);
        Assert.Equal(original.Id, restored.Id);
        Assert.Equal(original.Assignment.AssignmentId, restored.Assignment.AssignmentId);
        Assert.Equal(2, restored.RowSpan);
        Assert.Equal(new[] { "R1", "R2" }, restored.Assignment.Rooms.OrderBy(id => id));
        Assert.Equal(new[] { "P2" }, restored.Assignment.CoteachProfIds);
        Assert.Equal(4, restored.Assignments.Count);
        Assert.Empty(resumed.Grid.Cells);
        Assert.False(resumed.HasUnsavedChanges);
        Assert.Throws<InvalidOperationException>(() => reloaded.FinalizeSavedTimetable(saved.Id));

        resumed.SelectedStagedBlock = restored;
        Assert.True(resumed.HandleStagedBlockDrop(1, 1, 1, 0), resumed.StatusMessage);
        Assert.Empty(resumed.StagedBlocks);
        resumed.UndoCommand.Execute(null);
        Assert.Single(resumed.StagedBlocks);
        resumed.RedoCommand.Execute(null);
        Assert.Empty(resumed.StagedBlocks);
        Assert.True(resumed.TrySaveTimetable(), resumed.StatusMessage);
        var completed = Assert.Single(reloaded.SavedTimetables);
        Assert.False(completed.IsDraft);
        Assert.DoesNotContain(reloaded.ValidateSavedTimetable(completed), issue => issue.IsError);
        reloaded.FinalizeSavedTimetable(completed.Id);
        Assert.Equal(completed.Id, reloaded.FinalizedTimetableId);
    }

    [Fact]
    public void StagedBlocksSurviveTimetableCopyAndProjectTransfer()
    {
        var (repository, workspace) = CreateWorkspace();
        var editor = Open(workspace, SaveInitial(workspace));
        StageFirst(editor);
        Assert.True(editor.TrySaveTimetable(), editor.StatusMessage);

        var copy = workspace.CloneSavedTimetable(editor.EditingSavedTimetableId!);
        Assert.Single(Open(workspace, copy).StagedBlocks);
        var transferFile = _db + ".backup";
        var targetFile = _db + ".target";
        _additionalFiles.AddRange(new[] { transferFile, targetFile });
        repository.ExportProject(workspace.ActiveProjectId, transferFile);
        var targetRepository = new SqliteRepository(targetFile);
        targetRepository.EnsureCreated();
        var imported = targetRepository.ImportProject(transferFile);
        var target = new WorkspaceService(targetRepository);
        target.SelectProject(imported.Id);
        Assert.Equal(2, target.SavedTimetables.Count);
        foreach (var saved in target.SavedTimetables)
            Assert.Single(Open(target, saved).StagedBlocks);
    }

    [Fact]
    public void DraftSaveStillRejectsUnknownRoomsAndCourses()
    {
        var (_, workspace) = CreateWorkspace();
        Assert.Throws<InvalidOperationException>(() => workspace.SaveTimetable("없는 강의실",
            new[] { new SolutionAssignment("C1", 0, 1, "missing", "A1") }));
        Assert.Throws<InvalidOperationException>(() => workspace.SaveTimetable("없는 과목",
            new[] { new SolutionAssignment("missing", 0, 1, "R1", "A1") }));
    }

    [Fact]
    public void ReversedBlocksAreEquivalentForInputAndCrossGeneration()
    {
        var left = Course("A", 1, 2);
        var right = Course("B", 2, 1);
        right.ProfessorId = "P2";
        var professors = new[] { new Professor { Id = "P1", Name = "교수1" }, new Professor { Id = "P2", Name = "교수2" } };
        var rooms = new[] { new Room { Id = "R1", Name = "강의실1", Capacity = 60 }, new Room { Id = "R2", Name = "강의실2", Capacity = 60 } };
        var crosses = new[] { new CrossGroup { Id = "X", BaseIds = new List<string> { "A", "B" } } };

        Assert.DoesNotContain(TimetableDiagnostics.GetInputErrors(new[] { left, right }, professors, rooms, crosses),
            issue => issue.Id == "IE-008");
        Assert.Empty(TimetableDiagnostics.GetGenerationErrors(new[] { left, right }, professors, rooms, crosses));
        Assert.Equal(left.BlockStructure, right.BlockStructure);
    }

    [Fact]
    public void SavingAnInvalidRevisionRemovesItsPreviousFinalizedStatus()
    {
        var (_, workspace) = CreateWorkspace();
        var saved = SaveInitial(workspace);
        workspace.FinalizeSavedTimetable(saved.Id);
        var draft = workspace.SaveTimetable(saved.Name, Array.Empty<SolutionAssignment>(), id: saved.Id);

        Assert.True(draft.IsDraft);
        Assert.Null(workspace.FinalizedTimetableId);
        var reloaded = new WorkspaceService(new SqliteRepository(_db));
        Assert.Null(reloaded.FinalizedTimetableId);
        Assert.Throws<InvalidOperationException>(() => reloaded.FinalizeSavedTimetable(draft.Id));
    }

    [Fact]
    public void StagedBlocksSurviveConstraintEditingHandoff()
    {
        var (_, workspace) = CreateWorkspace();
        var editor = Open(workspace, SaveInitial(workspace));
        StageFirst(editor);
        var context = editor.BuildConstraintEditContext();
        context.Snapshot.Courses.Single().ProfessorId = "P2";
        context.Snapshot.Courses.Single().Name = "수정한 수업";
        var input = new DataInputViewModel(workspace, new SolverService());
        input.LoadForManualConstraintEdit(context);
        var handoff = Assert.IsType<ManualEditHandoff>(input.BuildEditHandoff());
        var resumed = new ManualEditViewModel(workspace, new NullConflictDialogService());
        resumed.LoadFromSnapshot(input.CurrentSnapshot(), handoff.Solution, handoff.SaveName,
            handoff.ManualCrossLinks, handoff.SavedTimetableId, handoff.StagedBlocks);

        var staged = Assert.Single(resumed.StagedBlocks);
        Assert.Equal("P2", staged.Assignment.ProfessorId);
        Assert.Equal("수정한 수업", staged.Assignment.CourseName);
        Assert.True(resumed.TrySaveTimetable(), resumed.StatusMessage);
    }

    [Fact]
    public void EquivalentBlockNormalizationDoesNotMoveSavedAssignments()
    {
        var (repository, workspace) = CreateWorkspace();
        var course = workspace.Courses.Single();
        course.HoursPerWeek = 3;
        course.BlockStructure = new List<int> { 1, 2 };
        workspace.UpdateCourse(course);
        var saved = workspace.SaveTimetable("이전 형태", new[]
        {
            new SolutionAssignment("C1", 0, 1, "R1", "short"),
            new SolutionAssignment("C1", 2, 2, "R1", "long"),
            new SolutionAssignment("C1", 2, 3, "R1", "long"),
        });
        using (var connection = new SqliteConnection($"Data Source={_db}"))
        {
            connection.Open();
            using var command = connection.CreateCommand();
            command.CommandText = "UPDATE TimetableVersions SET SnapshotSchemaVersion=1,SnapshotJson=@Snapshot WHERE SavedTimetableId=@Id";
            command.Parameters.AddWithValue("@Id", saved.Id);
            command.Parameters.AddWithValue("@Snapshot", saved.SnapshotJson!.Replace("\"BlockStructure\":[1,2]", "\"BlockStructure\":[2,1]"));
            command.ExecuteNonQuery();
        }
        var roundTrip = Assert.Single(new SqliteRepository(_db).LoadSavedTimetables(workspace.ActiveProjectId));
        Assert.Equal(saved.Assignments, roundTrip.Assignments);
        Assert.Equal(new[] { 1, 2 }, System.Text.Json.JsonSerializer.Deserialize<AppData>(roundTrip.SnapshotJson!)!.Courses.Single().BlockStructure);
        Assert.Equal(saved.Assignments, repository.LoadSavedTimetables(workspace.ActiveProjectId).Single().Assignments);
    }

    [Fact]
    public void SchoolFixedBlockSurvivesStagingAndReload()
    {
        var (_, workspace) = CreateWorkspace();
        workspace.AddCourse(new Course
        {
            Id = "S", Name = "학교 공통 시간", Grade = 1, HoursPerWeek = 2,
            IsSchoolFixed = true, IsFixed = true, SchoolFixedTargetGrade = 1,
            FixedSlots = new List<TimeSlot> { new(0, 3), new(0, 4) }, BlockStructure = new List<int> { 2 },
        });
        var editor = Open(workspace, SaveInitial(workspace));
        var cell = editor.Grid.Cells.First(cell => cell.Assignment.IsSchoolFixed);
        editor.SelectCell(cell.Day, cell.Period, cell.Grade, cell.SubColumnIdx, cell.Assignment);
        editor.StageSelectedBlockCommand.Execute(null);
        Assert.True(editor.TrySaveTimetable(), editor.StatusMessage);

        var reloaded = new WorkspaceService(new SqliteRepository(_db));
        var resumed = Open(reloaded, Assert.Single(reloaded.SavedTimetables));
        var staged = Assert.Single(resumed.StagedBlocks);
        Assert.True(staged.Assignment.IsSchoolFixed);
        Assert.Equal(2, staged.RowSpan);
        resumed.SelectedStagedBlock = staged;
        Assert.True(resumed.HandleStagedBlockDrop(1, 3, 1, 0), resumed.StatusMessage);
        Assert.Empty(resumed.StagedBlocks);
    }

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        foreach (var path in _additionalFiles.Append(_db))
            if (File.Exists(path)) File.Delete(path);
    }
}
