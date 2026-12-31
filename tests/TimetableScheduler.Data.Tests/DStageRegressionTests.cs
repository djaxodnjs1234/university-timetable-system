using Microsoft.Data.Sqlite;
using TimetableScheduler.Data;
using TimetableScheduler.Domain;
using TimetableScheduler.Solver;
using TimetableScheduler.ViewModel;
using TimetableScheduler.ViewModel.Pages;
using TimetableScheduler.ViewModel.Services;

namespace TimetableScheduler.Data.Tests;

public sealed class DStageRegressionTests : IDisposable
{
    private readonly string _db = Path.Combine(Path.GetTempPath(), $"d-stage-{Guid.NewGuid():N}.db");

    [Fact]
    public void ManualEditRoundTripPersistsAssignments()
    {
        var workspace = CreateWorkspace();
        var saved = workspace.SaveTimetable("manual", new[] { Assignment(0, 1) });
        var reloaded = new WorkspaceService(new SqliteRepository(_db));

        Assert.Equal(saved.Id, Assert.Single(reloaded.SavedTimetables).Id);
        Assert.Equal((0, 1), (reloaded.SavedTimetables[0].Assignments[0].Day, reloaded.SavedTimetables[0].Assignments[0].Period));
    }

    [Fact]
    public void ManualEditRoundTripPersistsAllSlotsForOneAssignment()
    {
        var repo = new SqliteRepository(_db);
        repo.EnsureCreated();
        repo.SaveAll(new AppData(
            new List<Course> { new() { Id = "C1", Name = "One", Grade = 1, HoursPerWeek = 2, ProfessorId = "P1" } },
            new List<Professor> { new() { Id = "P1", Name = "Professor" } },
            new List<Room>
            {
                new() { Id = "R1", Name = "Room 1", Capacity = 100 },
                new() { Id = "R2", Name = "Room 2", Capacity = 100 },
            },
            new List<CrossGroup>(), new List<RetakeScenario>()));
        var rows = new[]
        {
            new TimetableAssignmentRow("C1", 0, 1, "R1", "A1"),
            new TimetableAssignmentRow("C1", 0, 1, "R2", "A1"),
            new TimetableAssignmentRow("C1", 0, 2, "R1", "A1"),
            new TimetableAssignmentRow("C1", 0, 2, "R2", "A1"),
        };

        repo.UpsertSavedTimetable(new SavedTimetableRecord("multi-slot", "multi-slot", DateTime.UtcNow, rows));

        var loaded = Assert.Single(repo.LoadSavedTimetables(ProjectScope.LegacyProjectId));
        Assert.Equal(rows, loaded.Assignments);
        using var conn = new SqliteConnection($"Data Source={_db}");
        conn.Open();
        using var parentCount = conn.CreateCommand();
        parentCount.CommandText = "SELECT COUNT(*) FROM TimetableVersionAssignments";
        Assert.Equal(1L, (long)parentCount.ExecuteScalar()!);
        using var slotCount = conn.CreateCommand();
        slotCount.CommandText = "SELECT COUNT(*) FROM TimetableVersionAssignmentSlots";
        Assert.Equal(4L, (long)slotCount.ExecuteScalar()!);
    }

    [Fact]
    public void ManualEditorCanResaveGroupedMultiPeriodOccurrence()
    {
        var repo = new SqliteRepository(_db);
        repo.EnsureCreated();
        var data = new AppData(
            new List<Course>
            {
                new()
                {
                    Id = "C1", Name = "One", Grade = 1, HoursPerWeek = 2, ProfessorId = "P1",
                    BlockStructure = new List<int> { 2 }, FixedRooms = new List<string> { "R1" },
                },
            },
            new List<Professor> { new() { Id = "P1", Name = "Professor" } },
            new List<Room> { new() { Id = "R1", Name = "Room", Capacity = 100 } },
            new List<CrossGroup>(), new List<RetakeScenario>());
        repo.SaveAll(data);
        repo.UpsertSavedTimetable(new SavedTimetableRecord("edit-multi", "edit-multi", DateTime.UtcNow,
            new[]
            {
                new TimetableAssignmentRow("C1", 0, 1, "R1", "slot-1"),
                new TimetableAssignmentRow("C1", 0, 2, "R1", "slot-2"),
            }, SnapshotJson: System.Text.Json.JsonSerializer.Serialize(data)));
        var workspace = new WorkspaceService(repo);
        var manual = new ManualEditViewModel(workspace, new NullConflictDialogService());
        manual.LoadFromSavedTimetable(Assert.Single(workspace.SavedTimetables));

        Assert.True(manual.TrySaveTimetable());

        var loaded = Assert.Single(repo.LoadSavedTimetables(ProjectScope.LegacyProjectId));
        Assert.Equal(2, loaded.Assignments.Count);
        Assert.Single(loaded.Assignments.Select(row => row.AssignmentId).Distinct());
        Assert.Equal(2, repo.LoadTimetableVersions(loaded.Id).Count);
    }

    [Fact]
    public void ManualEditCrossRoundTrip()
    {
        var repo = new SqliteRepository(_db);
        repo.EnsureCreated();
        var links = new[] { new SavedManualCrossLinkRow("C1", 1, "1", 0, 1, "R1", "C2", 1, "1", 0, 1, "R1", "HC11_ONLY_EXCEPTION", "A1", "A2") };
        repo.UpsertSavedTimetable(new SavedTimetableRecord("t1", "cross", DateTime.UtcNow,
            new[]
            {
                new TimetableAssignmentRow("C1", 0, 1, "R1", "A1"),
                new TimetableAssignmentRow("C1", 0, 2, "R1", "A1"),
                new TimetableAssignmentRow("C2", 0, 1, "R1", "A2"),
                new TimetableAssignmentRow("C2", 0, 2, "R1", "A2"),
            }, links));

        var loaded = Assert.Single(repo.LoadSavedTimetables(ProjectScope.LegacyProjectId));
        var restored = new ManualEditViewModel(new WorkspaceService(repo), new NullConflictDialogService());
        restored.LoadFromSavedTimetable(loaded);

        Assert.Single(loaded.ManualCrossLinks!);
        Assert.Equal(4, loaded.Assignments.Count);
        Assert.Equal(1, restored.LastRestoredCrossLinkCount);
    }

    [Fact]
    public void ManualEditSwapRoundTripPersistsSwappedTimes()
    {
        var workspace = CreateWorkspace();
        workspace.SaveTimetable("swap", new[] { Assignment(0, 2, "C1", "A1"), Assignment(0, 1, "C2", "A2") });
        var loaded = Assert.Single(new SqliteRepository(_db).LoadSavedTimetables(ProjectScope.LegacyProjectId));

        Assert.Equal(2, loaded.Assignments.Single(row => row.CourseId == "C1").Period);
        Assert.Equal(1, loaded.Assignments.Single(row => row.CourseId == "C2").Period);
    }

    [Fact]
    public void ManualEditSaveCreatesVersion()
    {
        CreateWorkspace();
        var repo = new SqliteRepository(_db);
        repo.EnsureCreated();
        var run = new SchedulingRunRecord("run-version", ProjectScope.LegacyProjectId, DateTime.UtcNow, null, "RUNNING", 1, 10, 1, 1, 0, 0, System.Text.Json.JsonSerializer.Serialize(AppData.Empty()));
        repo.CreateSchedulingRun(run);
        repo.CompleteSchedulingRun(run.Id, "COMPLETED", new[] { new SchedulingCandidateRecord("candidate-version", run.Id, 1, 1, 1, 1, 1, 1, "{}") }, new[] { new SchedulingCandidateAssignmentRecord("candidate-version", 0, "C1", 0, 1, "R1", "A1") });
        var saved = repo.PromoteSchedulingCandidate(ProjectScope.LegacyProjectId, run.Id, "candidate-version", "versioned");

        var workspace = new WorkspaceService(repo);
        workspace.SaveTimetable("versioned update", new[] { Assignment(1, 2) }, id: saved.Id);
        Assert.Equal(2, repo.LoadTimetableVersions(saved.Id).Count);
    }

    [Fact]
    public void BrokenReferenceDoesNotCreateVersion()
    {
        var workspace = CreateWorkspace();
        var saved = workspace.SaveTimetable("valid", new[] { Assignment(0, 1) });
        var before = workspace.GetTimetableVersions(saved.Id).Count;

        Assert.Throws<InvalidOperationException>(() => workspace.SaveTimetable("invalid",
            new[] { Assignment(0, 1) with { RoomId = "missing" } }));
        Assert.Equal(before, workspace.GetTimetableVersions(saved.Id).Count);
    }

    [Fact]
    public void ProjectNameUniquenessIsEnforced()
    {
        var repo = new SqliteRepository(_db);
        repo.EnsureCreated();
        var first = repo.CreateProject("Alpha", 2026, "1학기");
        var second = repo.CreateProject("Beta", 2026, "1학기");

        Assert.Throws<InvalidOperationException>(() => repo.UpdateProject(second.Id, first.Name.ToUpperInvariant(), 2026, "1학기"));
    }

    [Fact]
    public void ProjectRenameKeepsId()
    {
        var repo = new SqliteRepository(_db);
        repo.EnsureCreated();
        var created = repo.CreateProject("Before", 2026, "1학기");

        var updated = repo.UpdateProject(created.Id, "After", 2027, "2학기");

        Assert.Equal(created.Id, updated.Id);
        Assert.Equal("After", updated.Name);
        Assert.Equal(2027, updated.AcademicYear);
        Assert.Equal("2학기", updated.SemesterName);
    }

    [Fact]
    public void ExportUsesReloadedSavedTimetable()
    {
        var workspace = CreateWorkspace();
        var saved = workspace.SaveTimetable("export", new[] { Assignment(1, 3) });
        var reloaded = new WorkspaceService(new SqliteRepository(_db));

        var exportInput = Assert.Single(reloaded.SavedTimetables).Assignments;
        Assert.Equal(saved.Id, reloaded.SavedTimetables[0].Id);
        Assert.Equal(3, Assert.Single(exportInput).Period);
    }

    [Fact]
    public void CoreSchedulingWorkflowRoundTrip()
    {
        var workspace = CreateWorkspace();
        var saved = workspace.SaveTimetable("workflow", new[] { Assignment(0, 1) });

        var reloaded = new WorkspaceService(new SqliteRepository(_db));

        Assert.Equal(saved.Assignments, Assert.Single(reloaded.SavedTimetables).Assignments);
    }

    [Fact]
    public void CloneSavedTimetable_CreatesIndependentCopyWithManualCrossLinks()
    {
        var workspace = CreateWorkspace();
        var saved = workspace.SaveTimetable("원본", new[] { Assignment(0, 1) },
            new[] { new SavedManualCrossLinkRow("C1", 1, "1", 0, 1, "R1", "C2", 1, "1", 0, 1, "R1", "HC11_ONLY_EXCEPTION", "A1", "A2") });

        var copy = workspace.CloneSavedTimetable(saved.Id);

        Assert.NotEqual(saved.Id, copy.Id);
        Assert.Equal("원본 복사본", copy.Name);
        Assert.Equal(saved.Assignments, copy.Assignments);
        Assert.Equal(saved.ManualCrossLinks, copy.ManualCrossLinks);
        Assert.NotSame(saved.Assignments, copy.Assignments);
        Assert.NotSame(saved.ManualCrossLinks, copy.ManualCrossLinks);
        Assert.Equal(2, workspace.SavedTimetables.Count);
    }

    private WorkspaceService CreateWorkspace()
    {
        var repo = new SqliteRepository(_db);
        repo.EnsureCreated();
        repo.SaveAll(new AppData(
            new List<Course>
            {
                new() { Id = "C1", Name = "One", Grade = 1, HoursPerWeek = 1, ProfessorId = "P1" },
                new() { Id = "C2", Name = "Two", Grade = 1, HoursPerWeek = 1, ProfessorId = "P1" },
            },
            new List<Professor> { new() { Id = "P1", Name = "Professor" } },
            new List<Room> { new() { Id = "R1", Name = "Room", Capacity = 100 } },
            new List<CrossGroup>(), new List<RetakeScenario>()));
        return new WorkspaceService(repo);
    }

    private static SolutionAssignment Assignment(int day, int period, string courseId = "C1", string assignmentId = "A1") =>
        new(courseId, day, period, "R1", assignmentId);

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        if (File.Exists(_db)) File.Delete(_db);
    }
}
