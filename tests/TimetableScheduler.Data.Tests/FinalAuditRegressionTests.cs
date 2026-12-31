using System.Text.Json;
using Microsoft.Data.Sqlite;
using TimetableScheduler.Data;
using TimetableScheduler.Domain;
using TimetableScheduler.Solver;
using TimetableScheduler.ViewModel;

namespace TimetableScheduler.Data.Tests;

public sealed class FinalAuditRegressionTests : IDisposable
{
    private readonly string _db = Path.Combine(Path.GetTempPath(), $"final-audit-{Guid.NewGuid():N}.db");

    [Fact]
    public void FullProjectIsolationRoundTrip()
    {
        var workspace = CreateWorkspace();
        var projectA = workspace.ActiveProjectId;
        workspace.AddCourse(Course("A-Course"));
        workspace.SaveTimetable("A timetable", new[] { Assignment("A-Course", "A1", 0, 1) });
        CompleteRun(workspace, "run-a", "candidate-a", DateTime.UtcNow.AddMinutes(-2));

        var projectB = workspace.CreateEmptyProject("Project B");
        workspace.AddProfessor(Professor());
        workspace.AddRoom(Room());
        workspace.AddCourse(Course("B-Course"));
        workspace.SaveTimetable("B timetable", new[] { Assignment("B-Course", "B1", 1, 2) });
        CompleteRun(workspace, "run-b", "candidate-b", DateTime.UtcNow.AddMinutes(-1));

        workspace.SelectProject(projectA);
        Assert.Contains(workspace.Courses, course => course.Id == "A-Course");
        Assert.DoesNotContain(workspace.Courses, course => course.Id == "B-Course");
        Assert.Equal("run-a", workspace.GetLatestSchedulingRun()!.Run.Id);
        Assert.Equal("A timetable", Assert.Single(workspace.SavedTimetables).Name);

        workspace.SelectProject(projectB.Id);
        Assert.Contains(workspace.Courses, course => course.Id == "B-Course");
        Assert.DoesNotContain(workspace.Courses, course => course.Id == "A-Course");
        Assert.Equal("run-b", workspace.GetLatestSchedulingRun()!.Run.Id);
        Assert.Equal("B timetable", Assert.Single(workspace.SavedTimetables).Name);
    }

    [Fact]
    public void FullSavedTimetableRoundTrip()
    {
        var workspace = CreateWorkspace();
        workspace.AddCourse(Course("C2", "P2"));
        workspace.AddProfessor(new Professor { Id = "P2", Name = "Professor 2" });
        CompleteRun(workspace, "run", "candidate", DateTime.UtcNow);
        var saved = workspace.PromoteSchedulingCandidate("run", "candidate", "generated");

        var updated = workspace.SaveTimetable(
            "edited",
            new[] { Assignment("C1", "A1", 2, 3), Assignment("C2", "A2", 3, 4) },
            new[] { new SavedManualCrossLinkRow("C1", 1, "1", 2, 3, "R1", "C2", 1, "1", 3, 4, "R1", "HC11_ONLY_EXCEPTION", "A1", "A2") },
            id: saved.Id);

        var reloaded = new WorkspaceService(new SqliteRepository(_db));
        var restored = Assert.Single(reloaded.SavedTimetables);
        Assert.Equal(updated.Id, restored.Id);
        Assert.Equal("edited", restored.Name);
        Assert.Equal(new[] { ("C1", 2, 3), ("C2", 3, 4) },
            restored.Assignments.OrderBy(row => row.CourseId).Select(row => (row.CourseId, row.Day, row.Period)));
        Assert.Single(restored.ManualCrossLinks!);
        Assert.Equal(2, reloaded.GetTimetableVersions(restored.Id).Count);
    }

    [Fact]
    public void UnresolvableStateDoesNotPartiallyPersist()
    {
        var workspace = CreateWorkspace();
        CompleteRun(workspace, "run", "candidate", DateTime.UtcNow);
        var saved = workspace.PromoteSchedulingCandidate("run", "candidate", "generated");
        workspace.AddSavedTimetableActivity(new SavedTimetableActivityRecord(Guid.NewGuid().ToString(), saved.Id, DateTime.UtcNow, "저장", "정상 저장"));
        var before = Assert.Single(workspace.SavedTimetables);
        var versions = workspace.GetTimetableVersions(saved.Id).Count;
        var activities = workspace.GetSavedTimetableActivities(saved.Id).Count;

        Assert.Throws<InvalidOperationException>(() => workspace.SaveTimetable(
            "invalid",
            new[] { Assignment("C1", "A1", 0, 1), Assignment("C1", "A2", 0, 1) with { RoomId = "missing" } },
            id: saved.Id));

        var reloaded = new WorkspaceService(new SqliteRepository(_db));
        var after = Assert.Single(reloaded.SavedTimetables);
        Assert.Equal(before.Assignments, after.Assignments);
        Assert.Equal(versions, reloaded.GetTimetableVersions(saved.Id).Count);
        Assert.Equal(activities, reloaded.GetSavedTimetableActivities(saved.Id).Count);
    }

    [Fact]
    public void ExcelImportRollbackPreservesExistingWorkspace()
    {
        var repo = new SqliteRepository(_db);
        repo.EnsureCreated();
        repo.SaveAll(new AppData(new List<Course> { Course("existing") }, new List<Professor> { Professor() }, new List<Room> { Room() }, new List<CrossGroup>(), new List<RetakeScenario>()));
        repo.SaveProfessorTimePreferences(ProjectScope.LegacyProjectId, "P1", new[]
        {
            new ProfessorTimePreferenceRecord(ProjectScope.LegacyProjectId, "P1", 0, 1, ProjectInputState.Unavailable)
        });

        var invalidImport = new AppData(
            new List<Course> { Course("duplicate"), Course("duplicate") },
            new List<Professor> { Professor() },
            new List<Room> { Room() },
            new List<CrossGroup>(), new List<RetakeScenario>());

        Assert.ThrowsAny<Exception>(() => repo.ReplaceProjectInputFromExcel(invalidImport, ProjectScope.LegacyProjectId));

        var restored = repo.LoadAll(ProjectScope.LegacyProjectId);
        Assert.Equal("existing", Assert.Single(restored.Courses).Id);
        Assert.Single(repo.LoadProfessorTimePreferences(ProjectScope.LegacyProjectId, "P1"));
    }

    [Fact]
    public void LastProjectAndLatestRunRestoreTogether()
    {
        var workspace = CreateWorkspace();
        CompleteRun(workspace, "run-a", "candidate-a", DateTime.UtcNow.AddMinutes(-2));
        workspace.SaveTimetable("A", new[] { Assignment("C1", "A1", 0, 1) });

        var projectB = workspace.CreateEmptyProject("Project B");
        workspace.AddProfessor(Professor());
        workspace.AddRoom(Room());
        workspace.AddCourse(Course("B-Course"));
        CompleteRun(workspace, "run-b", "candidate-b", DateTime.UtcNow.AddMinutes(-1));
        workspace.SaveTimetable("B", new[] { Assignment("B-Course", "B1", 1, 2) });

        var restored = new WorkspaceService(new SqliteRepository(_db));
        Assert.Equal(projectB.Id, restored.ActiveProjectId);
        Assert.Equal("run-b", restored.GetLatestSchedulingRun()!.Run.Id);
        Assert.Equal("B", Assert.Single(restored.SavedTimetables).Name);
    }

    [Fact]
    public async Task CoreSchedulingWorkflowRoundTrip()
    {
        var workspace = CreateWorkspace();
        var solver = new SolverService();
        var result = await solver.SolveAsync(workspace, new DiverseSolverOptions { TotalSolutions = 1, TimeLimitSec = 5 });
        var ranked = solver.Rank(workspace, result, topM: 1);
        var solution = Assert.Single(ranked);
        const string runId = "solver-run";
        const string candidateId = "solver-candidate";
        workspace.CreateSchedulingRun(new SchedulingRunRecord(runId, workspace.ActiveProjectId,
            DateTime.UtcNow, null, "RUNNING", 1, 5, 1, 0, 0, 0, JsonSerializer.Serialize(workspace.SchedulingSnapshot())));
        workspace.CompleteSchedulingRun(runId, "COMPLETED",
            new[]
            {
                new SchedulingCandidateRecord(candidateId, runId, 1, solution.Score.Total, solution.Score.Sc01,
                    solution.Score.Sc02, solution.Score.Sc03, solution.Score.Sc04,
                    JsonSerializer.Serialize(solution.LunchPeriodsByDay))
            },
            solution.Assignment.Select((assignment, index) => new SchedulingCandidateAssignmentRecord(
                candidateId, index, assignment.CourseId, assignment.Day, assignment.Period, assignment.RoomId, assignment.AssignmentId)));

        var saved = workspace.PromoteSchedulingCandidate(runId, candidateId, "solver result");
        var restored = Assert.Single(new WorkspaceService(new SqliteRepository(_db)).SavedTimetables);

        Assert.Equal(saved.Id, restored.Id);
        Assert.Equal(solution.Assignment.Count, restored.Assignments.Count);
    }

    private WorkspaceService CreateWorkspace()
    {
        var repo = new SqliteRepository(_db);
        repo.EnsureCreated();
        repo.SaveAll(new AppData(new List<Course> { Course("C1") }, new List<Professor> { Professor() }, new List<Room> { Room() }, new List<CrossGroup>(), new List<RetakeScenario>()));
        return new WorkspaceService(repo);
    }

    private static void CompleteRun(WorkspaceService workspace, string runId, string candidateId, DateTime createdAt)
    {
        workspace.CreateSchedulingRun(new SchedulingRunRecord(runId, workspace.ActiveProjectId, createdAt, null, "RUNNING", 1, 1, 1, 0, 0, 0, JsonSerializer.Serialize(AppData.Empty())));
        workspace.CompleteSchedulingRun(runId, "COMPLETED",
            new[] { new SchedulingCandidateRecord(candidateId, runId, 1, 1, 1, 1, 1, 1, "{}") },
            new[] { new SchedulingCandidateAssignmentRecord(candidateId, 0, "C1", 0, 1, "R1", "A1") });
    }

    private static Course Course(string id, string professorId = "P1") => new()
    {
        Id = id, Name = id, Grade = 1, Section = 1, HoursPerWeek = 1, ProfessorId = professorId
    };

    private static Professor Professor() => new() { Id = "P1", Name = "Professor" };
    private static Room Room() => new() { Id = "R1", Name = "Room", Capacity = 100 };
    private static SolutionAssignment Assignment(string courseId, string assignmentId, int day, int period) =>
        new(courseId, day, period, "R1", assignmentId);

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        if (File.Exists(_db)) File.Delete(_db);
    }
}
