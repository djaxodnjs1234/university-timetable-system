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
        Assert.Equal(1L, Scalar(conn, "SELECT COUNT(*) FROM SchemaMigrations WHERE Version = 4"));
        Assert.Equal(1L, Scalar(conn, "SELECT COUNT(*) FROM SchemaMigrations WHERE Version = 5"));
        Assert.Equal(1L, Scalar(conn, "SELECT COUNT(*) FROM SchemaMigrations WHERE Version = 6"));
        Assert.Equal(1L, Scalar(conn, "SELECT COUNT(*) FROM SchemaMigrations WHERE Version = 7"));
        Assert.Equal(1L, Scalar(conn, "SELECT COUNT(*) FROM SchemaMigrations WHERE Version = 8"));
        Assert.Equal(1L, Scalar(conn, "SELECT COUNT(*) FROM SchemaMigrations WHERE Version = 9"));
        Assert.Equal(0L, Scalar(conn, "SELECT COUNT(*) FROM sqlite_master WHERE type = 'table' AND name = 'RoomAvailability'"));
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
    public void EnsureCreated_RemovesObsoleteRoomAvailabilityTable()
    {
        var repository = SeedLegacyWorkspace();
        using (var conn = Open())
        using (var command = conn.CreateCommand())
        {
            command.CommandText = @"
DELETE FROM SchemaMigrations WHERE Version = 9;
CREATE TABLE RoomAvailability (
    ProjectId TEXT NOT NULL,
    RoomId TEXT NOT NULL,
    Day INTEGER NOT NULL,
    Period INTEGER NOT NULL,
    IsAvailable INTEGER NOT NULL,
    PRIMARY KEY (ProjectId, RoomId, Day, Period));";
            command.ExecuteNonQuery();
        }

        repository.EnsureCreated();

        using var check = Open();
        Assert.Equal(0L, Scalar(check,
            "SELECT COUNT(*) FROM sqlite_master WHERE type = 'table' AND name = 'RoomAvailability'"));
        Assert.Equal(1L, Scalar(check, "SELECT COUNT(*) FROM SchemaMigrations WHERE Version = 9"));
    }

    [Fact]
    public void EnsureCreated_AddsAcademicYearToExistingProjectsAndPreservesTheirTerm()
    {
        var repository = SeedLegacyWorkspace();
        RecreateProjectsWithoutAcademicYear();

        repository.EnsureCreated();

        var project = Assert.Single(repository.LoadProjects());
        Assert.Equal(2026, project.AcademicYear);
        Assert.Equal("이전 데이터", project.SemesterName);
        using var conn = Open();
        Assert.Equal(1L, Scalar(conn, "SELECT COUNT(*) FROM pragma_table_info('Projects') WHERE name = 'AcademicYear'"));
        Assert.Equal(1L, Scalar(conn, "SELECT COUNT(*) FROM SchemaMigrations WHERE Version = 7"));
    }

    [Fact]
    public void EnsureCreated_HidesEmptyCompatibilityWorkspaceFromProjectList()
    {
        var repository = new SqliteRepository(_dbPath);

        repository.EnsureCreated();

        Assert.Empty(repository.LoadProjects());
        Assert.True(repository.ProjectExists(ProjectScope.LegacyProjectId));
    }

    [Fact]
    public void EnsureCreated_ReplacesLegacyEnglishDisplayNames()
    {
        var repository = SeedLegacyWorkspace();
        using (var conn = Open())
        using (var command = conn.CreateCommand())
        {
            command.CommandText = @"
UPDATE Projects SET Name = 'Migrated legacy workspace' WHERE Id = 'legacy-workspace';
UPDATE Departments SET Name = 'Migrated legacy department' WHERE Id = 'legacy-department';
UPDATE Semesters SET Name = 'Migrated legacy semester' WHERE Id = 'legacy-semester';
DELETE FROM SchemaMigrations WHERE Version = 8;";
            command.ExecuteNonQuery();
        }

        repository.EnsureCreated();

        var project = Assert.Single(repository.LoadProjects());
        Assert.Equal("기존 데이터 프로젝트", project.Name);
        Assert.Equal("이전 데이터", project.SemesterName);
        Assert.Equal("기존 데이터", project.DepartmentName);
    }

    [Fact]
    public void EnsureCreated_MigratesProjectResourcesToProjectScopedKeysWithoutLosingData()
    {
        var repository = SeedLegacyWorkspace();
        RecreateResourcesWithLegacyKeys();

        repository.EnsureCreated();

        Assert.True(File.Exists(repository.LastMigrationBackupPath));
        var data = repository.LoadAll();
        Assert.Single(data.Courses);
        Assert.Single(data.Professors);
        Assert.Single(data.Rooms);

        using var conn = Open();
        Assert.Equal(1L, Scalar(conn, "SELECT COUNT(*) FROM SchemaMigrations WHERE Version = 6"));
        Assert.Contains("PRIMARY KEY (ProjectId, Id, Section)", TableSql(conn, "Courses"));
        Assert.Contains("PRIMARY KEY (ProjectId, Id)", TableSql(conn, "Professors"));
        Assert.Contains("PRIMARY KEY (ProjectId, Id)", TableSql(conn, "Rooms"));
    }

    [Fact]
    public void EnsureCreated_RepairsMissingProjectIdWhenMigrationVersionsAreAlreadyRecorded()
    {
        var repository = SeedLegacyWorkspace();
        RecreateCoursesWithoutProjectId();

        repository.EnsureCreated();

        Assert.True(File.Exists(repository.LastMigrationBackupPath));
        var course = Assert.Single(repository.LoadAll().Courses);
        Assert.Equal("CS101", course.Id);
        using var conn = Open();
        Assert.Equal(1L, Scalar(conn, "SELECT COUNT(*) FROM SchemaMigrations WHERE Version = 1"));
        Assert.Equal(1L, Scalar(conn, "SELECT COUNT(*) FROM SchemaMigrations WHERE Version = 6"));
        Assert.Equal("legacy-workspace", ScalarText(conn,
            "SELECT ProjectId FROM Courses WHERE Id = 'CS101'"));
        Assert.Contains("PRIMARY KEY (ProjectId, Id, Section)", TableSql(conn, "Courses"));
    }

    [Fact]
    public void EnsureCreated_RemovesLegacyAppUsersWithoutLosingCurrentData()
    {
        var repository = SeedLegacyWorkspace();
        using (var conn = Open())
        using (var command = conn.CreateCommand())
        {
            command.CommandText = @"
CREATE TABLE AppUsers (
    Id TEXT PRIMARY KEY,
    Password TEXT NOT NULL,
    DisplayName TEXT NOT NULL,
    CreatedAt TEXT NOT NULL
);
INSERT INTO AppUsers (Id, Password, DisplayName, CreatedAt)
VALUES ('legacy-user', 'legacy-password', 'Legacy User', '2026-08-01T00:00:00Z');
DELETE FROM SchemaMigrations WHERE Version = 5;";
            command.ExecuteNonQuery();
        }

        repository.EnsureCreated();

        Assert.True(File.Exists(repository.LastMigrationBackupPath));
        var data = repository.LoadAll();
        var timetable = Assert.Single(repository.LoadSavedTimetables());
        Assert.Single(data.Courses);
        Assert.Single(data.Professors);
        Assert.Single(data.Rooms);
        Assert.Equal("saved-1", timetable.Id);

        using var check = Open();
        Assert.Equal(0L, Scalar(check, "SELECT COUNT(*) FROM sqlite_master WHERE type = 'table' AND name = 'AppUsers'"));
        Assert.Equal(1L, Scalar(check, "SELECT COUNT(*) FROM SchemaMigrations WHERE Version = 5"));
        Assert.Equal(1L, Scalar(check, "SELECT COUNT(*) FROM MigrationBackups WHERE SchemaFrom = 4 AND SchemaTo = 5"));

        using var backup = Open(repository.LastMigrationBackupPath!);
        Assert.Equal(1L, Scalar(backup, "SELECT COUNT(*) FROM AppUsers WHERE Id = 'legacy-user'"));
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
    public void ProjectTimePreferences_AreProjectScopedAndRoundTrip()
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
        repository.SaveProfessorTimePreferences("project-b", "P1", new[]
        {
            new ProfessorTimePreferenceRecord("project-b", "P1", 0, 1, ProjectInputState.Discouraged),
        });
        Assert.Equal(new[] { ProjectInputState.Preferred, ProjectInputState.Unavailable },
            repository.LoadProfessorTimePreferences("legacy-workspace", "P1").Select(row => row.State));
        Assert.Equal(ProjectInputState.Discouraged, Assert.Single(repository.LoadProfessorTimePreferences("project-b", "P1")).State);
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
DROP TABLE ProfessorTimePreferences;
DROP TABLE ProjectSettings;
DROP TABLE ProjectRetakeScenarios;
DROP TABLE ProjectCrossGroups;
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

    private void RecreateResourcesWithLegacyKeys()
    {
        using var conn = Open();
        using var command = conn.CreateCommand();
        command.CommandText = @"
CREATE TABLE Courses_v5 (
    Id TEXT NOT NULL, Name TEXT NOT NULL, Grade INTEGER NOT NULL, HoursPerWeek INTEGER NOT NULL,
    CourseType TEXT NOT NULL, ProfessorId TEXT NOT NULL, ExpectedEnrollment INTEGER NULL,
    Section INTEGER NOT NULL DEFAULT 1, Department TEXT NOT NULL, FixedRoomsJson TEXT NOT NULL,
    UnavailableRoomsJson TEXT NOT NULL DEFAULT '[]', BlockStructureJson TEXT NOT NULL,
    IsFixed INTEGER NOT NULL, FixedSlotsJson TEXT NOT NULL, IsSchoolFixed INTEGER NOT NULL DEFAULT 0,
    SchoolFixedTargetGrade INTEGER NOT NULL DEFAULT 0, CoteachProfsJson TEXT NOT NULL,
    ProjectId TEXT NOT NULL, PRIMARY KEY (Id, Section)
);
INSERT INTO Courses_v5 SELECT Id, Name, Grade, HoursPerWeek, CourseType, ProfessorId, ExpectedEnrollment,
    Section, Department, FixedRoomsJson, UnavailableRoomsJson, BlockStructureJson, IsFixed, FixedSlotsJson,
    IsSchoolFixed, SchoolFixedTargetGrade, CoteachProfsJson, ProjectId FROM Courses;
DROP TABLE Courses;
ALTER TABLE Courses_v5 RENAME TO Courses;
CREATE TABLE Professors_v5 (
    Id TEXT PRIMARY KEY, Name TEXT NOT NULL, UnavailableSlotsJson TEXT NOT NULL,
    UnavailableRoomsJson TEXT NOT NULL DEFAULT '[]', ProjectId TEXT NOT NULL
);
INSERT INTO Professors_v5 SELECT Id, Name, UnavailableSlotsJson, UnavailableRoomsJson, ProjectId FROM Professors;
DROP TABLE Professors;
ALTER TABLE Professors_v5 RENAME TO Professors;
CREATE TABLE Rooms_v5 (
    Id TEXT PRIMARY KEY, Name TEXT NOT NULL, IsLab INTEGER NOT NULL DEFAULT 0,
    Capacity INTEGER NOT NULL DEFAULT 0, IsImportedFromExcel INTEGER NOT NULL DEFAULT 0,
    ProjectId TEXT NOT NULL
);
INSERT INTO Rooms_v5 SELECT Id, Name, IsLab, Capacity, IsImportedFromExcel, ProjectId FROM Rooms;
DROP TABLE Rooms;
ALTER TABLE Rooms_v5 RENAME TO Rooms;
DELETE FROM SchemaMigrations WHERE Version = 6;";
        command.ExecuteNonQuery();
    }

    private void RecreateProjectsWithoutAcademicYear()
    {
        using var conn = Open();
        using var command = conn.CreateCommand();
        command.CommandText = @"
PRAGMA foreign_keys = OFF;
CREATE TABLE Projects_v6 (
    Id TEXT PRIMARY KEY,
    DepartmentId TEXT NOT NULL,
    SemesterId TEXT NOT NULL,
    Name TEXT NOT NULL,
    CreatedAt TEXT NOT NULL,
    FOREIGN KEY (DepartmentId) REFERENCES Departments(Id),
    FOREIGN KEY (SemesterId) REFERENCES Semesters(Id)
);
INSERT INTO Projects_v6 (Id, DepartmentId, SemesterId, Name, CreatedAt)
SELECT Id, DepartmentId, SemesterId, Name, '2026-08-17T00:00:00Z' FROM Projects;
DROP TABLE Projects;
ALTER TABLE Projects_v6 RENAME TO Projects;
DELETE FROM SchemaMigrations WHERE Version = 7;";
        command.ExecuteNonQuery();
    }

    private void RecreateCoursesWithoutProjectId()
    {
        using var conn = Open();
        using var command = conn.CreateCommand();
        command.CommandText = @"
CREATE TABLE Courses_broken (
    Id TEXT NOT NULL, Name TEXT NOT NULL, Grade INTEGER NOT NULL, HoursPerWeek INTEGER NOT NULL,
    CourseType TEXT NOT NULL, ProfessorId TEXT NOT NULL, ExpectedEnrollment INTEGER NULL,
    Section INTEGER NOT NULL DEFAULT 1, Department TEXT NOT NULL, FixedRoomsJson TEXT NOT NULL,
    UnavailableRoomsJson TEXT NOT NULL DEFAULT '[]', BlockStructureJson TEXT NOT NULL,
    IsFixed INTEGER NOT NULL, FixedSlotsJson TEXT NOT NULL, IsSchoolFixed INTEGER NOT NULL DEFAULT 0,
    SchoolFixedTargetGrade INTEGER NOT NULL DEFAULT 0, CoteachProfsJson TEXT NOT NULL,
    PRIMARY KEY (Id, Section)
);
INSERT INTO Courses_broken
    (Id, Name, Grade, HoursPerWeek, CourseType, ProfessorId, ExpectedEnrollment, Section, Department,
     FixedRoomsJson, UnavailableRoomsJson, BlockStructureJson, IsFixed, FixedSlotsJson,
     IsSchoolFixed, SchoolFixedTargetGrade, CoteachProfsJson)
SELECT Id, Name, Grade, HoursPerWeek, CourseType, ProfessorId, ExpectedEnrollment, Section, Department,
       FixedRoomsJson, UnavailableRoomsJson, BlockStructureJson, IsFixed, FixedSlotsJson,
       IsSchoolFixed, SchoolFixedTargetGrade, CoteachProfsJson
FROM Courses;
DROP TABLE Courses;
ALTER TABLE Courses_broken RENAME TO Courses;";
        command.ExecuteNonQuery();
    }

    private SqliteConnection Open()
    {
        return Open(_dbPath);
    }

    private static SqliteConnection Open(string dbPath)
    {
        var conn = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = dbPath }.ToString());
        conn.Open();
        return conn;
    }

    private static long Scalar(SqliteConnection conn, string sql)
    {
        using var command = conn.CreateCommand();
        command.CommandText = sql;
        return (long)command.ExecuteScalar()!;
    }

    private static string ScalarText(SqliteConnection conn, string sql)
    {
        using var command = conn.CreateCommand();
        command.CommandText = sql;
        return (string)command.ExecuteScalar()!;
    }

    private static string TableSql(SqliteConnection conn, string tableName)
    {
        using var command = conn.CreateCommand();
        command.CommandText = "SELECT sql FROM sqlite_master WHERE type = 'table' AND name = @name";
        command.Parameters.AddWithValue("@name", tableName);
        return (string)command.ExecuteScalar()!;
    }
}
