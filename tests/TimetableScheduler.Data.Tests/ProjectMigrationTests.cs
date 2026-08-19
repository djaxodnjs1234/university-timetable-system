using Microsoft.Data.Sqlite;
using TimetableScheduler.Domain;

namespace TimetableScheduler.Data.Tests;

public sealed class ProjectMigrationTests : IDisposable
{
    private readonly string _tempDir = Path.Combine(Path.GetTempPath(), "TimetableScheduler.ProjectMigrationTests", Guid.NewGuid().ToString("N"));
    private readonly string _dbPath;

    public ProjectMigrationTests()
    {
        Directory.CreateDirectory(_tempDir);
        _dbPath = Path.Combine(_tempDir, "legacy.db");
    }

    [Fact]
    public void EnsureCreated_MigratesLegacyWorkspaceWithoutLosingInputOrSavedTimetable()
    {
        var repository = SeedLegacyWorkspace();
        ResetProjectFoundation();

        repository.EnsureCreated();

        Assert.True(File.Exists(repository.LastMigrationBackupPath));
        var data = repository.LoadAll();
        var timetable = Assert.Single(repository.LoadSavedTimetables());
        Assert.Single(data.Courses);
        Assert.Single(data.Professors);
        Assert.Single(data.Rooms);
        Assert.Equal("saved-1", timetable.Id);
        Assert.Equal("assignment-1", Assert.Single(timetable.Assignments).AssignmentId);

        using var conn = Open();
        Assert.Equal(1L, Scalar(conn, "SELECT COUNT(*) FROM SchemaMigrations WHERE Version = 1"));
        Assert.Equal(1L, Scalar(conn, "SELECT COUNT(*) FROM SchemaMigrations WHERE Version = 2"));
        Assert.Equal(1L, Scalar(conn, "SELECT COUNT(*) FROM SchemaMigrations WHERE Version = 3"));
        Assert.Equal(1L, Scalar(conn, "SELECT COUNT(*) FROM SchemaMigrations WHERE Version = 4"));
        Assert.Equal(1L, Scalar(conn, "SELECT COUNT(*) FROM Projects WHERE Id = 'legacy-workspace'"));
        Assert.Equal(1L, Scalar(conn, "SELECT COUNT(*) FROM MigrationBackups"));
        Assert.Equal(0L, Scalar(conn, "SELECT COUNT(*) FROM Courses WHERE ProjectId <> 'legacy-workspace'"));
        Assert.Equal(0L, Scalar(conn, "SELECT COUNT(*) FROM Professors WHERE ProjectId <> 'legacy-workspace'"));
        Assert.Equal(0L, Scalar(conn, "SELECT COUNT(*) FROM Rooms WHERE ProjectId <> 'legacy-workspace'"));
        Assert.Equal(0L, Scalar(conn, "SELECT COUNT(*) FROM SavedTimetables WHERE ProjectId <> 'legacy-workspace'"));
        Assert.Equal(1L, Scalar(conn, "SELECT COUNT(*) FROM ProjectCourses"));
        Assert.Equal(1L, Scalar(conn, "SELECT COUNT(*) FROM ProjectCourseSections"));
        Assert.Equal(1L, Scalar(conn, "SELECT COUNT(*) FROM ProjectCourseBlocks"));
    }

    [Fact]
    public void EnsureCreated_WhenProjectMigrationFails_RollsBackAndKeepsBackup()
    {
        var repository = SeedLegacyWorkspace();
        ResetProjectFoundation();
        using (var conn = Open())
        using (var command = conn.CreateCommand())
        {
            command.CommandText = @"CREATE TRIGGER FailProjectMigration
                BEFORE UPDATE OF ProjectId ON Courses
                BEGIN SELECT RAISE(ABORT, 'test migration failure'); END;";
            command.ExecuteNonQuery();
        }

        Assert.Throws<SqliteException>(() => repository.EnsureCreated());

        Assert.True(File.Exists(repository.LastMigrationBackupPath));
        using var check = Open();
        Assert.Equal(0L, Scalar(check, "SELECT COUNT(*) FROM sqlite_master WHERE type = 'table' AND name = 'Projects'"));
        Assert.Equal(1L, Scalar(check, "SELECT COUNT(*) FROM Courses WHERE Id = 'CS101'"));
        Assert.Equal(0L, Scalar(check, "SELECT COUNT(*) FROM Courses WHERE ProjectId = 'legacy-workspace'"));
    }

    [Fact]
    public void ProjectTimePreferencesAndRoomAvailability_AreProjectScopedAndRoundTrip()
    {
        var repository = SeedLegacyWorkspace();
        using (var conn = Open())
        using (var command = conn.CreateCommand())
        {
            command.CommandText = @"INSERT INTO Projects (Id, DepartmentId, SemesterId, Name, CreatedAt)
                VALUES ('project-b', 'legacy-department', 'legacy-semester', 'Second', '2026-08-17T00:00:00Z');";
            command.ExecuteNonQuery();
        }
        repository.SaveProfessorTimePreferences("legacy-workspace", "P1", new[]
        {
            new ProfessorTimePreferenceRecord("legacy-workspace", "P1", 0, 1, ProjectInputState.Preferred),
            new ProfessorTimePreferenceRecord("legacy-workspace", "P1", 0, 2, ProjectInputState.Unavailable),
        });
        repository.SaveRoomAvailability("legacy-workspace", "R1", new[]
        {
            new RoomAvailabilityRecord("legacy-workspace", "R1", 0, 1, true),
            new RoomAvailabilityRecord("legacy-workspace", "R1", 0, 2, false, "시설 점검"),
        });
        repository.SaveProfessorTimePreferences("project-b", "P1", new[]
        {
            new ProfessorTimePreferenceRecord("project-b", "P1", 0, 1, ProjectInputState.Discouraged),
        });
        repository.SaveRoomAvailability("project-b", "R1", new[]
        {
            new RoomAvailabilityRecord("project-b", "R1", 0, 1, false, "다른 프로젝트 사유"),
        });

        Assert.Equal(new[] { ProjectInputState.Preferred, ProjectInputState.Unavailable },
            repository.LoadProfessorTimePreferences("legacy-workspace", "P1").Select(row => row.State));
        Assert.Equal(new[] { true, false },
            repository.LoadRoomAvailability("legacy-workspace", "R1").Select(row => row.IsAvailable));
        Assert.Equal("시설 점검", repository.LoadRoomAvailability("legacy-workspace", "R1")[1].UnavailableReason);
        Assert.Equal(ProjectInputState.Discouraged, Assert.Single(repository.LoadProfessorTimePreferences("project-b", "P1")).State);
        Assert.Equal("다른 프로젝트 사유", Assert.Single(repository.LoadRoomAvailability("project-b", "R1")).UnavailableReason);
    }

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        if (Directory.Exists(_tempDir))
            Directory.Delete(_tempDir, recursive: true);
    }

    private SqliteRepository SeedLegacyWorkspace()
    {
        var repository = new SqliteRepository(_dbPath);
        repository.EnsureCreated();
        repository.SaveAll(new AppData(
            new List<Course>
            {
                new() { Id = "CS101", Name = "Data structures", Grade = 2, HoursPerWeek = 2, CourseType = "Major", ProfessorId = "P1" },
            },
            new List<Professor> { new() { Id = "P1", Name = "Professor" } },
            new List<Room> { new() { Id = "R1", Name = "Room" } },
            new List<CrossGroup>(),
            new List<RetakeScenario>()));
        repository.UpsertSavedTimetable(new SavedTimetableRecord(
            "saved-1", "Saved", DateTime.UtcNow,
            new[] { new TimetableAssignmentRow("CS101", 0, 1, "R1", "assignment-1") }));
        return repository;
    }

    private void ResetProjectFoundation()
    {
        using var conn = Open();
        using var command = conn.CreateCommand();
        command.CommandText = @"
DROP TABLE RoomAvailability;
DROP TABLE ProfessorTimePreferences;
DROP TABLE ProjectCourseBlocks;
DROP TABLE ProjectCourseSections;
DROP TABLE ProjectCourses;
DROP TABLE MigrationBackups;
DROP TABLE Projects;
DROP TABLE Departments;
DROP TABLE Semesters;
DROP TABLE SchemaMigrations;
UPDATE Courses SET ProjectId = '';
UPDATE Professors SET ProjectId = '';
UPDATE Rooms SET ProjectId = '';
UPDATE SavedTimetables SET ProjectId = '';";
        command.ExecuteNonQuery();
    }

    private SqliteConnection Open()
    {
        var conn = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = _dbPath }.ToString());
        conn.Open();
        return conn;
    }

    private static long Scalar(SqliteConnection conn, string sql)
    {
        using var command = conn.CreateCommand();
        command.CommandText = sql;
        return (long)command.ExecuteScalar()!;
    }
}
