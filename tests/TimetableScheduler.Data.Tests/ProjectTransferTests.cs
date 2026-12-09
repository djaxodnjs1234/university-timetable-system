using System.Text.Json;
using Dapper;
using Microsoft.Data.Sqlite;
using TimetableScheduler.Data;
using TimetableScheduler.Domain;

namespace TimetableScheduler.Data.Tests;

public sealed class ProjectTransferTests : IDisposable
{
    private readonly string _directory = Path.Combine(Path.GetTempPath(), "project-transfer-" + Guid.NewGuid().ToString("N"));
    public ProjectTransferTests() => Directory.CreateDirectory(_directory);

    [Fact]
    public void BackupAndRepeatedImport_PreserveHistoryAndExistingProjects()
    {
        var source = Create("source");
        var project = Seed(source, "공유 프로젝트");
        Seed(source, "백업에 포함되면 안 되는 프로젝트");
        source.SaveSchoolOnboarding("보내는 학교", "보내는 담당자");
        var path = Path.Combine(_directory, "project.db");
        source.ExportProject(project.Id, path);
        var backup = new SqliteRepository(path);
        Assert.Equal(project.Id, Assert.Single(backup.LoadProjects()).Id);
        Assert.False(backup.LoadSchoolOnboarding().IsCompleted);
        SqliteConnection.ClearAllPools();
        var exportedContents = System.Text.Encoding.UTF8.GetString(File.ReadAllBytes(path));
        Assert.DoesNotContain("백업에 포함되면 안 되는 프로젝트", exportedContents);
        Assert.DoesNotContain("보내는 담당자", exportedContents);
        var destination = Create("destination");
        var own = Seed(destination, "내 프로젝트");
        var before = JsonSerializer.Serialize(destination.LoadAll(own.Id));
        var ownSaved = Assert.Single(destination.LoadSavedTimetables(own.Id));
        destination.SaveSchoolOnboarding("받는 학교", "받는 담당자");
        destination.SaveLastActiveProjectId(own.Id);

        var first = destination.ImportProject(path);
        var second = destination.ImportProject(path);

        Assert.Equal("공유 프로젝트", first.Name);
        Assert.Equal("공유 프로젝트 (1)", second.Name);
        Assert.NotEqual(project.Id, first.Id);
        Assert.NotEqual(first.Id, second.Id);
        Assert.Equal(before, JsonSerializer.Serialize(destination.LoadAll(own.Id)));
        Assert.Equal(ownSaved.Id, Assert.Single(destination.LoadSavedTimetables(own.Id)).Id);
        Assert.Equal(own.Id, destination.LoadLastActiveProjectId());
        Assert.Equal(new SchoolOnboardingRecord(true, "받는 학교", "받는 담당자"), destination.LoadSchoolOnboarding());
        foreach (var imported in new[] { first, second })
        {
            Assert.Equal(JsonSerializer.Serialize(source.LoadAll(project.Id)), JsonSerializer.Serialize(destination.LoadAll(imported.Id)));
            Assert.Equal(ProjectInputState.Unavailable, Assert.Single(destination.LoadProfessorTimePreferences(imported.Id, "P1")).State);
            var timetable = Assert.Single(destination.LoadSavedTimetables(imported.Id));
            Assert.NotEqual(ownSaved.Id, timetable.Id);
            Assert.Equal(2, destination.LoadTimetableVersions(timetable.Id).Count);
            Assert.Equal(timetable.Id, destination.LoadFinalizedTimetableId(imported.Id));
            Assert.Contains(destination.LoadSavedTimetableActivities(timetable.Id), activity => activity.Description == "이력 보존");
            var run = destination.LoadLatestSchedulingRun(imported.Id)!;
            Assert.Equal(timetable.Id, run.Run.SavedTimetableId);
            Assert.Single(run.Candidates);
            Assert.Equal(2, run.Assignments.Count);
            Assert.Single(run.Logs);
            Assert.NotEqual("run-" + project.Id, run.Run.Id);
            Assert.Equal(10, run.Candidates[0].TotalScore);
        }
        using var conn = Open(destination.DbPath);
        Assert.Empty(conn.Query("PRAGMA foreign_key_check"));
        Assert.Equal(3, destination.LoadProjects().Count);
    }

    [Fact]
    public void InvalidOrNewerBackup_DoesNotChangeEitherWorkspace()
    {
        var target = Create("target");
        var project = Seed(target, "기존 프로젝트");
        var before = JsonSerializer.Serialize(target.LoadAll(project.Id));
        var invalid = Path.Combine(_directory, "invalid.db");
        File.WriteAllText(invalid, "not a database");
        Assert.Throws<SqliteException>(() => target.ImportProject(invalid));
        Assert.Throws<SqliteException>(() => target.ReplaceWith(invalid));
        var newer = Create("newer");
        Seed(newer, "새 버전");
        using (var conn = Open(newer.DbPath))
            conn.Execute("INSERT INTO SchemaMigrations(Version,Name,Checksum,AppliedAt) VALUES(999,'future','future','2026-12-08')");
        SqliteConnection.ClearAllPools();
        var sourceBefore = File.ReadAllBytes(newer.DbPath);
        Assert.Throws<InvalidDataException>(() => target.ImportProject(newer.DbPath));
        Assert.Equal(sourceBefore, File.ReadAllBytes(newer.DbPath));
        Assert.Equal(before, JsonSerializer.Serialize(target.LoadAll(project.Id)));
        Assert.Equal(project.Id, Assert.Single(target.LoadProjects()).Id);
    }

    [Fact]
    public void Backup_CapturesCommittedWalDataAndProtectsTheActiveFile()
    {
        var source = Create("wal");
        using var keeper = Open(source.DbPath);
        var project = Seed(source, "WAL 프로젝트");
        var path = Path.Combine(_directory, "wal-project.db");
        source.ExportProject(project.Id, path);
        Assert.Equal(2, new SqliteRepository(path).LoadAll(project.Id).Courses.Count);
        Assert.Throws<InvalidOperationException>(() => source.ExportProject(project.Id, source.DbPath));
        Assert.Equal(project.Id, Assert.Single(source.LoadProjects()).Id);
    }

    [Fact]
    public void WorkspaceBackup_CanSelectOneProjectWithoutImportingTheOthers()
    {
        var source = Create("workspace");
        var first = Seed(source, "첫 프로젝트");
        var second = source.CreateProject("둘째 프로젝트");
        var target = Create("select-target");
        Assert.Equal(2, SqliteRepository.ReadBackupProjects(source.DbPath).Count);
        Assert.Throws<InvalidOperationException>(() => target.ImportProject(source.DbPath));
        var imported = target.ImportProject(source.DbPath, second.Id);
        Assert.Empty(target.LoadAll(imported.Id).Courses);
        Assert.Equal("둘째 프로젝트", Assert.Single(target.LoadProjects()).Name);
        Assert.True(source.ProjectExists(first.Id));
    }

    private SqliteRepository Create(string name)
    {
        var repository = new SqliteRepository(Path.Combine(_directory, name + ".db"));
        repository.EnsureCreated();
        return repository;
    }

    [Fact]
    public async Task BackgroundImportDoesNotSwitchTheCurrentEditingProject()
    {
        var source = Create("background-source");
        var shared = Seed(source, "공유 프로젝트");
        var target = Create("background-target");
        var own = Seed(target, "현재 편집 프로젝트");
        var workspace = new TimetableScheduler.ViewModel.WorkspaceService(target);
        workspace.SelectProject(own.Id);
        var imported = await workspace.ImportProjectAsync(source.DbPath, shared.Id);
        Assert.Equal(own.Id, workspace.ActiveProjectId);
        Assert.True(target.ProjectExists(imported.Id));
        Assert.Equal(2, workspace.LoadProjects().Count);
        Assert.Equal(2, workspace.Courses.Count);
    }

    [Fact]
    public void BrokenTimetablePayloadRollsBackTheWholeImport()
    {
        var source = Create("broken-payload");
        Seed(source, "손상된 프로젝트");
        using (var connection = Open(source.DbPath))
            connection.Execute("UPDATE TimetableVersions SET SnapshotJson='not json'");
        var target = Create("rollback-target");
        var own = Seed(target, "내 프로젝트");
        Assert.Throws<InvalidDataException>(() => target.ImportProject(source.DbPath));
        Assert.Equal(own.Id, Assert.Single(target.LoadProjects()).Id);
        Assert.Single(target.LoadSavedTimetables(own.Id));
        using var targetConnection = Open(target.DbPath);
        Assert.Empty(targetConnection.Query("PRAGMA foreign_key_check"));
    }

    private static ProjectRecord Seed(SqliteRepository repo, string name)
    {
        var project = repo.CreateProject(name, 2027, "1학기");
        var data = new AppData(
            new() { new() { Id = "C1", Name = "첫 과목", ProfessorId = "P1", Grade = 1, HoursPerWeek = 1 },
                    new() { Id = "C2", Name = "둘째 과목", ProfessorId = "P2", Grade = 2, HoursPerWeek = 1 } },
            new() { new() { Id = "P1", Name = "첫 교수" }, new() { Id = "P2", Name = "둘째 교수" } },
            new() { new() { Id = "R1", Name = "강의실", Capacity = 30 } },
            new() { new() { Id = "cross", BaseIds = new() { "C1", "C2" } } },
            new() { new() { CurrentGrade = 2, RetakeBaseId = "C1" } });
        repo.SaveAll(data, project.Id);
        repo.SaveProfessorTimePreferences(project.Id, "P1", new[]
        { new ProfessorTimePreferenceRecord(project.Id, "P1", 4, 9, ProjectInputState.Unavailable) });
        var runId = "run-" + project.Id;
        var candidateId = "candidate-" + project.Id;
        repo.CreateSchedulingRun(new SchedulingRunRecord(runId, project.Id, DateTime.UtcNow, null, "RUNNING", 1, 10, 1, 1, 0, 1, JsonSerializer.Serialize(data)));
        repo.AddSchedulingRunLog(new SchedulingRunLogRecord(Guid.NewGuid().ToString(), runId, DateTime.UtcNow, "INFO", "완료", 1));
        repo.CompleteSchedulingRun(runId, "COMPLETED",
            new[] { new SchedulingCandidateRecord(candidateId, runId, 1, 10, 1, 2, 3, 4, "{}") },
            new[] { new SchedulingCandidateAssignmentRecord(candidateId, 0, "C1", 0, 1, "R1", "A1"),
                    new SchedulingCandidateAssignmentRecord(candidateId, 1, "C2", 1, 1, "R1", "A2") });
        var saved = repo.PromoteSchedulingCandidate(project.Id, runId, candidateId, "시간표");
        repo.UpsertSavedTimetable(saved with { Assignments = saved.Assignments.Select(row => row with { Day = row.Day + 1 }).ToArray() }, project.Id);
        repo.AddSavedTimetableActivity(new SavedTimetableActivityRecord(Guid.NewGuid().ToString(), saved.Id, DateTime.UtcNow, "INFO", "이력 보존"));
        repo.FinalizeSavedTimetable(project.Id, saved.Id);
        return project;
    }

    private static SqliteConnection Open(string path)
    {
        var conn = new SqliteConnection($"Data Source={path};Pooling=False");
        conn.Open();
        return conn;
    }

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        Directory.Delete(_directory, recursive: true);
    }
}
