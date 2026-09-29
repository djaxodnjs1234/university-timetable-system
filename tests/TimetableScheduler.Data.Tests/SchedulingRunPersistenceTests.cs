using System.Text.Json;
using Microsoft.Data.Sqlite;
using TimetableScheduler.Domain;

namespace TimetableScheduler.Data.Tests;

public sealed class SchedulingRunPersistenceTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "TimetableScheduler.RunTests", Guid.NewGuid().ToString("N"));
    private readonly string _db;

    public SchedulingRunPersistenceTests()
    {
        Directory.CreateDirectory(_dir);
        _db = Path.Combine(_dir, "runs.db");
    }

    [Fact]
    public void RunLogsCandidatesAndAssignments_RoundTripWithAllSettings()
    {
        var repo = new SqliteRepository(_db);
        repo.EnsureCreated();
        var run = BuildRun("run-1", ProjectScope.LegacyProjectId);
        repo.CreateSchedulingRun(run);
        repo.AddSchedulingRunLog(new SchedulingRunLogRecord("log-1", run.Id, DateTime.UtcNow, "INFO", "started", 1));
        repo.CompleteSchedulingRun(run.Id, "COMPLETED",
            new[] { BuildCandidate(run.Id, "candidate-1") },
            new[] { new SchedulingCandidateAssignmentRecord("candidate-1", 0, "C1", 0, 1, "R1", "A1") });

        var loaded = Assert.IsType<SchedulingRunBundle>(repo.LoadLatestSchedulingRun(ProjectScope.LegacyProjectId));
        Assert.Equal(7, loaded.Run.CandidateCount);
        Assert.Equal(45, loaded.Run.TimeLimitSeconds);
        Assert.Equal(3, loaded.Run.DiversityLevel);
        Assert.Equal(20260817, loaded.Run.RandomSeed);
        Assert.Equal(60, loaded.Run.ExistingTimetableRetentionRate);
        Assert.Equal(1.75, loaded.Run.PreferenceWeight);
        Assert.Equal("started", Assert.Single(loaded.Logs).Message);
        Assert.Equal(9.5, Assert.Single(loaded.Candidates).TotalScore);
        Assert.Equal("A1", Assert.Single(loaded.Assignments).AssignmentId);
    }

    [Fact]
    public void LatestRun_IsProjectScoped()
    {
        var repo = new SqliteRepository(_db);
        repo.EnsureCreated();
        using (var connection = new SqliteConnection($"Data Source={_db}"))
        {
            connection.Open();
            using var command = connection.CreateCommand();
            command.CommandText = "INSERT INTO Projects (Id, DepartmentId, SemesterId, Name, NameKey, AcademicYear, CreatedAt, UpdatedAt) VALUES ('project-b','legacy-department','legacy-semester','B','b',2026,'2026-08-17T00:00:00Z','2026-08-17T00:00:00Z')";
            command.ExecuteNonQuery();
        }
        repo.CreateSchedulingRun(BuildRun("run-a", ProjectScope.LegacyProjectId));
        repo.CreateSchedulingRun(BuildRun("run-b", "project-b"));

        Assert.Equal("run-a", repo.LoadLatestSchedulingRun(ProjectScope.LegacyProjectId)!.Run.Id);
        Assert.Equal("run-b", repo.LoadLatestSchedulingRun("project-b")!.Run.Id);
    }

    [Fact]
    public void PromoteCandidate_CreatesOneTimetableAndInitialVersionOnlyOnce()
    {
        var repo = new SqliteRepository(_db);
        repo.EnsureCreated();
        var run = BuildRun("run-1", ProjectScope.LegacyProjectId);
        repo.CreateSchedulingRun(run);
        repo.CompleteSchedulingRun(run.Id, "COMPLETED",
            new[] { BuildCandidate(run.Id, "candidate-1") },
            new[] { new SchedulingCandidateAssignmentRecord("candidate-1", 0, "C1", 0, 1, "R1", "A1") });
        Assert.Empty(repo.LoadSavedTimetables());

        var first = repo.PromoteSchedulingCandidate(ProjectScope.LegacyProjectId, run.Id, "candidate-1", "선택 시간표");
        var second = repo.PromoteSchedulingCandidate(ProjectScope.LegacyProjectId, run.Id, "candidate-1", "중복 요청");

        Assert.Equal(first.Id, second.Id);
        Assert.Single(repo.LoadSavedTimetables());
        var version = Assert.Single(repo.LoadTimetableVersions(first.Id));
        Assert.Equal(1, version.Version);
        Assert.Equal("candidate-1", version.SourceCandidateId);
    }

    [Fact]
    public void PromoteCandidate_DifferentCandidatesCanEachBeSaved()
    {
        var repo = new SqliteRepository(_db);
        repo.EnsureCreated();
        var run = BuildRun("run-1", ProjectScope.LegacyProjectId);
        repo.CreateSchedulingRun(run);
        repo.CompleteSchedulingRun(run.Id, "COMPLETED",
            new[] { BuildCandidate(run.Id, "candidate-1"), BuildCandidate(run.Id, "candidate-2", 2) },
            new[]
            {
                new SchedulingCandidateAssignmentRecord("candidate-1", 0, "C1", 0, 1, "R1", "A1"),
                new SchedulingCandidateAssignmentRecord("candidate-2", 0, "C2", 1, 2, "R2", "A2")
            });

        var first = repo.PromoteSchedulingCandidate(ProjectScope.LegacyProjectId, run.Id, "candidate-1", "후보 1");
        var second = repo.PromoteSchedulingCandidate(ProjectScope.LegacyProjectId, run.Id, "candidate-2", "후보 2");

        Assert.NotEqual(first.Id, second.Id);
        Assert.Equal(2, repo.LoadSavedTimetables().Count);
        Assert.Equal("candidate-2", repo.LoadLatestSchedulingRun(ProjectScope.LegacyProjectId)!.Run.SelectedCandidateId);
    }

    private static SchedulingRunRecord BuildRun(string id, string projectId) => new(
        id, projectId, DateTime.UtcNow, null, "RUNNING", 7, 45, 3, 20260817, 60, 1.75,
        JsonSerializer.Serialize(AppData.Empty()));

    private static SchedulingCandidateRecord BuildCandidate(string runId, string id, int rank = 1) =>
        new(id, runId, rank, 9.5, 1, 2, 3, 3.5, "{}");

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        if (Directory.Exists(_dir)) Directory.Delete(_dir, true);
    }
}
