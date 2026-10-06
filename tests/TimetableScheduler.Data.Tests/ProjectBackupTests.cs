using Microsoft.Data.Sqlite;
using System.Text.Json;
using TimetableScheduler.Data;
using TimetableScheduler.Domain;
using TimetableScheduler.ViewModel;

namespace TimetableScheduler.Data.Tests;

public sealed class ProjectBackupTests : IDisposable
{
    private readonly string _directory = Path.Combine(Path.GetTempPath(), "TimetableScheduler.Data.Tests", Guid.NewGuid().ToString("N"));

    [Fact]
    public void RestoreProjectDatabase_NormalizesLegacyProfessorTimeStates()
    {
        Directory.CreateDirectory(_directory);
        var source = new SqliteRepository(Path.Combine(_directory, "legacy-source.db"));
        source.EnsureCreated();
        var project = source.CreateProject("이전 프로젝트", 2026, "1학기");
        source.SaveAll(new AppData(new List<Course>(),
            new List<Professor> { new() { Id = "P1", Name = "Professor" } },
            new List<Room>(), new List<CrossGroup>(), new List<RetakeScenario>()), project.Id);
        var backupPath = Path.Combine(_directory, "legacy-backup.db");
        source.ExportProjectTo(backupPath, project.Id);

        using (var backup = new SqliteConnection($"Data Source={backupPath}"))
        {
            backup.Open();
            using var command = backup.CreateCommand();
            command.CommandText = @"DROP TABLE ProfessorTimePreferences;
                CREATE TABLE ProfessorTimePreferences (
                    ProjectId TEXT NOT NULL, ProfessorId TEXT NOT NULL,
                    Day INTEGER NOT NULL, Period INTEGER NOT NULL,
                    State TEXT NOT NULL CHECK (State IN ('AVAILABLE','PREFERRED','DISCOURAGED','UNAVAILABLE')),
                    PRIMARY KEY (ProjectId,ProfessorId,Day,Period),
                    FOREIGN KEY (ProjectId,ProfessorId) REFERENCES Professors(ProjectId,ProfessorId) ON DELETE CASCADE
                );
                INSERT INTO ProfessorTimePreferences VALUES
                    ('" + project.Id + @"','P1',0,1,'DISCOURAGED');
                DELETE FROM SchemaMigrations WHERE Version=16;";
            command.ExecuteNonQuery();
        }

        var target = new SqliteRepository(Path.Combine(_directory, "legacy-target.db"));
        target.EnsureCreated();
        target.RestoreProjectFrom(backupPath);

        Assert.Equal(ProjectInputState.Available,
            Assert.Single(target.LoadProfessorTimePreferences(project.Id, "P1")).State);
    }

    [Fact]
    public void RestoreProjectDatabase_AddsActiveStatusForOlderProfessorTable()
    {
        Directory.CreateDirectory(_directory);
        var source = new SqliteRepository(Path.Combine(_directory, "status-source.db"));
        source.EnsureCreated();
        var project = source.CreateProject("이전 상태 프로젝트", 2026, "1학기");
        source.SaveAll(new AppData(new List<Course>(),
            new List<Professor> { new() { Id = "P1", Name = "Professor" } },
            new List<Room>(), new List<CrossGroup>(), new List<RetakeScenario>()), project.Id);
        var backupPath = Path.Combine(_directory, "status-backup.db");
        source.ExportProjectTo(backupPath, project.Id);

        using (var backup = new SqliteConnection($"Data Source={backupPath}"))
        {
            backup.Open();
            using var command = backup.CreateCommand();
            command.CommandText = "ALTER TABLE Professors DROP COLUMN IsActive; DELETE FROM SchemaMigrations WHERE Version=17;";
            command.ExecuteNonQuery();
        }

        var target = new SqliteRepository(Path.Combine(_directory, "status-target.db"));
        target.EnsureCreated();
        target.RestoreProjectFrom(backupPath);

        Assert.True(Assert.Single(target.LoadAll(project.Id).Professors).IsActive);
    }

    [Fact]
    public void RestoreProjectDatabase_DefaultsRoomRuleForOlderCourseSectionTable()
    {
        Directory.CreateDirectory(_directory);
        var source = new SqliteRepository(Path.Combine(_directory, "room-rule-source.db"));
        source.EnsureCreated();
        var project = source.CreateProject("이전 강의실 프로젝트", 2026, "1학기");
        source.SaveAll(new AppData(
            new List<Course> { new() { Id = "C1", Name = "Course", UnavailableRooms = new List<string> { "R1" } } },
            new List<Professor>(),
            new List<Room> { new() { Id = "R1", Name = "R1" } },
            new List<CrossGroup>(), new List<RetakeScenario>()), project.Id);
        var backupPath = Path.Combine(_directory, "room-rule-backup.db");
        source.ExportProjectTo(backupPath, project.Id);

        using (var backup = new SqliteConnection($"Data Source={backupPath}"))
        {
            backup.Open();
            using var command = backup.CreateCommand();
            command.CommandText = "ALTER TABLE ProjectCourseSections DROP COLUMN UnavailableRoomRule; DELETE FROM SchemaMigrations WHERE Version=18;";
            command.ExecuteNonQuery();
        }

        var target = new SqliteRepository(Path.Combine(_directory, "room-rule-target.db"));
        target.EnsureCreated();
        target.RestoreProjectFrom(backupPath);

        var restored = Assert.Single(target.LoadAll(project.Id).Courses);
        Assert.Equal(CourseUnavailableRoomRule.Manual, restored.UnavailableRoomRule);
        Assert.Equal(new[] { "R1" }, restored.UnavailableRooms);
    }

    [Fact]
    public void ExportDatabase_ContainsOnlyActiveProjectAndRestoresWithoutRemovingOthers()
    {
        Directory.CreateDirectory(_directory);
        var source = new WorkspaceService(new SqliteRepository(Path.Combine(_directory, "source.db")));
        var selected = source.CreateEmptyProject("선택한 프로젝트");
        var selectedTimetable = source.SaveTimetable("선택한 시간표", Array.Empty<TimetableScheduler.Solver.SolutionAssignment>());
        source.FinalizeSavedTimetable(selectedTimetable.Id);
        AddRun(source, "run-selected");
        var other = source.CreateEmptyProject("다른 프로젝트");
        var otherTimetable = source.SaveTimetable("다른 시간표", Array.Empty<TimetableScheduler.Solver.SolutionAssignment>());
        source.FinalizeSavedTimetable(otherTimetable.Id);
        AddRun(source, "run-other");
        source.SelectProject(selected.Id);

        var backupPath = Path.Combine(_directory, "selected.db");
        source.ExportDatabase(backupPath);

        using (var backup = new SqliteConnection($"Data Source={backupPath}"))
        {
            backup.Open();
            using var command = backup.CreateCommand();
            command.CommandText = "SELECT Id FROM Projects";
            Assert.Equal(selected.Id, Assert.Single(ReadStrings(command)));
            command.CommandText = "SELECT Id FROM SchedulingRuns";
            Assert.Equal("run-selected", Assert.Single(ReadStrings(command)));
            command.CommandText = "PRAGMA foreign_key_check";
            Assert.Empty(ReadStrings(command));
            command.CommandText = "PRAGMA integrity_check";
            Assert.Equal("ok", Assert.Single(ReadStrings(command)));
        }

        var targetRepository = new SqliteRepository(Path.Combine(_directory, "target.db"));
        var target = new WorkspaceService(targetRepository);
        var retained = target.CreateEmptyProject("기존 프로젝트");
        targetRepository.SaveSchoolOnboarding("기존 학교", "기존 담당자");
        target.RestoreProjectDatabase(backupPath);
        target.SelectProject(selected.Id);

        Assert.Equal(selected.Id, target.ActiveProjectId);
        Assert.Equal("선택한 시간표", Assert.Single(target.SavedTimetables).Name);
        Assert.Equal(selectedTimetable.Id, target.FinalizedTimetableId);
        Assert.NotNull(targetRepository.LoadSchedulingRun(selected.Id, "run-selected"));
        Assert.Equal(2, target.LoadProjects().Count);
        Assert.True(targetRepository.ProjectExists(retained.Id));
        Assert.Equal("기존 학교", targetRepository.LoadSchoolOnboarding().SchoolName);
        Assert.Equal(2, source.LoadProjects().Count);
        Assert.True(new SqliteRepository(Path.Combine(_directory, "source.db")).ProjectExists(other.Id));

        source.SaveTimetable("백업 후 추가한 시간표", Array.Empty<TimetableScheduler.Solver.SolutionAssignment>());
        source.RestoreProjectDatabase(backupPath);
        source.SelectProject(selected.Id);

        Assert.Equal("선택한 시간표", Assert.Single(source.SavedTimetables).Name);
        Assert.Equal(selectedTimetable.Id, source.FinalizedTimetableId);
        Assert.True(new SqliteRepository(Path.Combine(_directory, "source.db")).ProjectExists(other.Id));
        Assert.Equal(2, source.LoadProjects().Count);
    }

    [Fact]
    public void RestoreProjectDatabase_RejectsMultiProjectBackupWithoutChangingWorkspace()
    {
        Directory.CreateDirectory(_directory);
        var sourceRepository = new SqliteRepository(Path.Combine(_directory, "multi-source.db"));
        var source = new WorkspaceService(sourceRepository);
        source.CreateEmptyProject("첫 번째");
        source.CreateEmptyProject("두 번째");
        var multiProjectPath = Path.Combine(_directory, "multi.db");
        sourceRepository.ExportTo(multiProjectPath);

        var target = new WorkspaceService(new SqliteRepository(Path.Combine(_directory, "multi-target.db")));
        var retained = target.CreateEmptyProject("유지할 프로젝트");

        Assert.Throws<InvalidOperationException>(() => target.RestoreProjectDatabase(multiProjectPath));
        Assert.Equal(retained.Id, Assert.Single(target.LoadProjects()).Id);
    }

    [Fact]
    public void RestoreProjectDatabase_ReplacesOnlySelectedProjectsInputData()
    {
        Directory.CreateDirectory(_directory);
        var repository = new SqliteRepository(Path.Combine(_directory, "input-source.db"));
        var workspace = new WorkspaceService(repository);
        var selected = workspace.CreateEmptyProject("복원 대상");
        repository.SaveAll(InputData("A"), selected.Id);
        var retained = workspace.CreateEmptyProject("유지 대상");
        repository.SaveAll(InputData("B"), retained.Id);
        workspace.SelectProject(selected.Id);
        var backupPath = Path.Combine(_directory, "input-backup.db");
        workspace.ExportDatabase(backupPath);

        repository.SaveAll(InputData("NEW"), selected.Id);
        workspace.RestoreProjectDatabase(backupPath);

        Assert.Equal("A", Assert.Single(repository.LoadAll(selected.Id).Courses).Id);
        Assert.Equal("B", Assert.Single(repository.LoadAll(retained.Id).Courses).Id);
        Assert.Equal("P-A", Assert.Single(repository.LoadAll(selected.Id).Professors).Id);
        Assert.Equal("R-A", Assert.Single(repository.LoadAll(selected.Id).Rooms).Id);
        using var connection = new SqliteConnection($"Data Source={repository.DbPath}");
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "PRAGMA foreign_key_check";
        Assert.Empty(ReadStrings(command));
    }

    [Fact]
    public void RestoreProjectDatabase_RejectsDifferentProjectWithSameName()
    {
        Directory.CreateDirectory(_directory);
        var source = new WorkspaceService(new SqliteRepository(Path.Combine(_directory, "name-source.db")));
        source.CreateEmptyProject("같은 이름");
        var backupPath = Path.Combine(_directory, "name-backup.db");
        source.ExportDatabase(backupPath);

        var target = new WorkspaceService(new SqliteRepository(Path.Combine(_directory, "name-target.db")));
        var retained = target.CreateEmptyProject("같은 이름");

        Assert.Throws<InvalidOperationException>(() => target.RestoreProjectDatabase(backupPath));
        Assert.Equal(retained.Id, Assert.Single(target.LoadProjects()).Id);
    }

    private static AppData InputData(string suffix) => new(
        new List<Course>
        {
            new() { Id = suffix, Name = $"Course {suffix}", Grade = 1, HoursPerWeek = 1, ProfessorId = $"P-{suffix}" },
        },
        new List<Professor> { new() { Id = $"P-{suffix}", Name = $"Professor {suffix}" } },
        new List<Room> { new() { Id = $"R-{suffix}", Name = $"Room {suffix}", Capacity = 30 } },
        new List<CrossGroup>(),
        new List<RetakeScenario>());

    private static void AddRun(WorkspaceService workspace, string runId) =>
        workspace.CreateSchedulingRun(new SchedulingRunRecord(
            runId, workspace.ActiveProjectId, DateTime.UtcNow, DateTime.UtcNow,
            "FAILED", 1, 1, 1, 0, 0, 0, JsonSerializer.Serialize(AppData.Empty())));

    private static List<string> ReadStrings(SqliteCommand command)
    {
        using var reader = command.ExecuteReader();
        var values = new List<string>();
        while (reader.Read())
            values.Add(reader.GetString(0));
        return values;
    }

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        if (Directory.Exists(_directory))
            Directory.Delete(_directory, recursive: true);
    }
}
