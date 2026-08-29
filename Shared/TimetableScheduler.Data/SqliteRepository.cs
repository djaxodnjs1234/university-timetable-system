using System.Text.Json;
using Dapper;
using Microsoft.Data.Sqlite;
using TimetableScheduler.Domain;

namespace TimetableScheduler.Data;

public sealed class SqliteRepository
{
    private const int ProjectMigrationVersion = 1;
    private const int ProjectInputNormalizationVersion = 2;
    private const int RoomAvailabilityReasonVersion = 3;
    private const int SchedulingRunPersistenceVersion = 4;
    private const int LoginSchemaCleanupVersion = 5;
    private const int ProjectScopedStorageVersion = 6;
    private const int ProjectAcademicTermVersion = 7;
    private const int LegacyProjectDisplayNameVersion = 8;
    private const string LegacyProjectId = ProjectScope.LegacyProjectId;
    private const string LegacyDepartmentId = "legacy-department";
    private const string LegacySemesterId = "legacy-semester";
    private const string NewProjectDepartmentId = "local-department";
    private const string LegacyProfessorRoomWhitelistColumn = "Allowed" + "RoomsJson";
    private readonly string _connStr;

    public string DbPath { get; }
    public string? LastMigrationBackupPath { get; private set; }

    public SqliteRepository(string dbPath)
    {
        DbPath = dbPath;
        _connStr = new SqliteConnectionStringBuilder { DataSource = dbPath }.ToString();
    }

    public static SqliteRepository OpenNextToExe(string fileName = "timetable.db")
    {
        var dir = AppContext.BaseDirectory;
        return new SqliteRepository(Path.Combine(dir, fileName));
    }

    public void ExportTo(string destPath)
    {
        SqliteConnection.ClearAllPools();
        File.Copy(DbPath, destPath, overwrite: true);
    }

    public void ReplaceWith(string sourcePath)
    {
        SqliteConnection.ClearAllPools();
        File.Copy(sourcePath, DbPath, overwrite: true);
        EnsureCreated();
    }

    public void EnsureCreated()
    {
        var requiresProjectMigration = NeedsProjectMigration();
        var requiresInputNormalization = NeedsMigration(ProjectInputNormalizationVersion);
        var requiresRoomReasonMigration = NeedsMigration(RoomAvailabilityReasonVersion);
        var requiresSchedulingRunMigration = NeedsMigration(SchedulingRunPersistenceVersion);
        var requiresLoginSchemaCleanup = NeedsLoginSchemaCleanup();
        var requiresProjectScopedStorageMigration = NeedsProjectScopedStorageMigration();
        var requiresProjectAcademicTermMigration = NeedsProjectAcademicTermMigration();
        if (requiresProjectMigration)
            LastMigrationBackupPath = CreatePreMigrationBackup();
        else if (requiresInputNormalization || requiresRoomReasonMigration || requiresSchedulingRunMigration || requiresLoginSchemaCleanup || requiresProjectScopedStorageMigration || requiresProjectAcademicTermMigration)
            LastMigrationBackupPath = CreatePreMigrationBackup();

        using var conn = Open();
        conn.Execute(SqliteSchema.CreateAll);
        MigrateCourseUnavailableRooms(conn);
        MigrateSchoolFixedCourseFields(conn);
        MigrateProfessorUnavailableRooms(conn);
        ClearDeprecatedProfessorUnavailableRooms(conn);
        MigrateLegacyProfessorRoomWhitelistRemoved(conn);
        MigrateRoomMetadata(conn);
        MigrateCourseExpectedEnrollment(conn);
        MigrateSavedTimetableSnapshot(conn);
        MigrateSavedTimetableLunchPeriods(conn);
        MigrateSavedManualCrossAssignmentIds(conn);
        if (!IsProjectMigrationApplied(conn) || !HasProjectFoundationSchema(conn))
            MigrateToProjectFoundation(conn, LastMigrationBackupPath);
        if (!IsMigrationApplied(conn, ProjectInputNormalizationVersion))
            MigrateToProjectInputNormalization(conn);
        if (!IsMigrationApplied(conn, RoomAvailabilityReasonVersion))
            MigrateRoomAvailabilityReason(conn);
        if (!IsMigrationApplied(conn, SchedulingRunPersistenceVersion))
            MigrateSchedulingRunPersistence(conn);
        var loginSchemaCleanupApplied = IsMigrationApplied(conn, LoginSchemaCleanupVersion);
        if (requiresLoginSchemaCleanup || !loginSchemaCleanupApplied)
            MigrateRemoveLoginSchemaArtifacts(conn, LastMigrationBackupPath, loginSchemaCleanupApplied);
        if (!IsMigrationApplied(conn, ProjectScopedStorageVersion) || !HasProjectScopedStorageSchema(conn))
            MigrateToProjectScopedStorage(
                conn,
                LastMigrationBackupPath,
                requiresProjectScopedStorageMigration && !requiresProjectMigration);
        if (!IsMigrationApplied(conn, ProjectAcademicTermVersion) || !TableHasColumn(conn, "Projects", "AcademicYear"))
            MigrateProjectAcademicTerm(conn);
        if (!IsMigrationApplied(conn, LegacyProjectDisplayNameVersion))
            MigrateLegacyProjectDisplayName(conn);
        EnsureLastActiveProjectSettingColumn(conn);
    }

    private static void EnsureLastActiveProjectSettingColumn(SqliteConnection conn)
    {
        if (!TableHasColumn(conn, "AppSettings", "LastActiveProjectId"))
            conn.Execute("ALTER TABLE AppSettings ADD COLUMN LastActiveProjectId TEXT NULL");
    }

    public string? LoadLastActiveProjectId()
    {
        using var conn = Open();
        return conn.QueryFirstOrDefault<string?>("SELECT LastActiveProjectId FROM AppSettings WHERE Id = 1");
    }

    public void SaveLastActiveProjectId(string projectId)
    {
        using var conn = Open();
        conn.Execute(@"INSERT INTO AppSettings (Id, SchedulePolicyJson, LastActiveProjectId)
                       VALUES (1, @SchedulePolicyJson, @ProjectId)
                       ON CONFLICT(Id) DO UPDATE SET LastActiveProjectId = excluded.LastActiveProjectId",
            new { SchedulePolicyJson = JsonSerializer.Serialize(SchedulePolicy.Default), ProjectId = projectId });
    }

    private bool NeedsProjectMigration()
    {
        if (!File.Exists(DbPath) || new FileInfo(DbPath).Length == 0)
            return false;

        using var conn = Open();
        var migrationsTableExists = conn.QueryFirstOrDefault<long>(
            "SELECT COUNT(*) FROM sqlite_master WHERE type = 'table' AND name = 'SchemaMigrations'") != 0;
        if (!migrationsTableExists)
            return HasLegacyDataTables(conn);

        var migrationApplied = conn.QueryFirstOrDefault<long>(
            "SELECT COUNT(*) FROM SchemaMigrations WHERE Version = @Version",
            new { Version = ProjectMigrationVersion }) != 0;
        return HasLegacyDataTables(conn)
            && (!migrationApplied || !HasProjectFoundationSchema(conn));
    }

    private bool NeedsProjectScopedStorageMigration()
    {
        if (!File.Exists(DbPath) || new FileInfo(DbPath).Length == 0)
            return false;

        using var conn = Open();
        var migrationsTableExists = conn.QueryFirstOrDefault<long>(
            "SELECT COUNT(*) FROM sqlite_master WHERE type = 'table' AND name = 'SchemaMigrations'") != 0;
        if (!migrationsTableExists)
            return false;

        return !IsMigrationApplied(conn, ProjectScopedStorageVersion)
            || !HasProjectScopedStorageSchema(conn);
    }

    private bool NeedsProjectAcademicTermMigration()
    {
        if (!File.Exists(DbPath) || new FileInfo(DbPath).Length == 0)
            return false;

        using var conn = Open();
        var migrationsTableExists = conn.QueryFirstOrDefault<long>(
            "SELECT COUNT(*) FROM sqlite_master WHERE type = 'table' AND name = 'SchemaMigrations'") != 0;
        if (!migrationsTableExists)
            return false;

        return !IsMigrationApplied(conn, ProjectAcademicTermVersion)
            || !TableHasColumn(conn, "Projects", "AcademicYear");
    }

    private bool NeedsMigration(int version)
    {
        if (!File.Exists(DbPath) || new FileInfo(DbPath).Length == 0)
            return false;

        using var conn = Open();
        return conn.QueryFirstOrDefault<long>(
            "SELECT COUNT(*) FROM sqlite_master WHERE type = 'table' AND name = 'SchemaMigrations'") != 0
            && !IsMigrationApplied(conn, version);
    }

    private bool NeedsLoginSchemaCleanup()
    {
        if (!File.Exists(DbPath) || new FileInfo(DbPath).Length == 0)
            return false;

        using var conn = Open();
        return TableExists(conn, "AppUsers");
    }

    private static bool HasLegacyDataTables(SqliteConnection conn) =>
        conn.QueryFirstOrDefault<long>(
            "SELECT COUNT(*) FROM sqlite_master WHERE type = 'table' AND name IN ('Courses', 'Professors', 'Rooms', 'SavedTimetables')") != 0;

    private string CreatePreMigrationBackup()
    {
        SqliteConnection.ClearAllPools();
        var backupPath = $"{DbPath}.pre-project-migration-{DateTime.UtcNow:yyyyMMddHHmmssfff}.db";
        File.Copy(DbPath, backupPath, overwrite: false);
        return backupPath;
    }

    private static bool IsProjectMigrationApplied(SqliteConnection conn) =>
        conn.QueryFirstOrDefault<long>(
            "SELECT COUNT(*) FROM sqlite_master WHERE type = 'table' AND name = 'SchemaMigrations'") != 0
        && IsMigrationApplied(conn, ProjectMigrationVersion);

    private static bool IsMigrationApplied(SqliteConnection conn, int version) =>
        conn.QueryFirstOrDefault<long>(
            "SELECT COUNT(*) FROM SchemaMigrations WHERE Version = @Version",
            new { Version = version }) != 0;

    private static bool TableExists(SqliteConnection conn, string tableName) =>
        conn.QueryFirstOrDefault<long>(
            "SELECT COUNT(*) FROM sqlite_master WHERE type = 'table' AND name = @TableName",
            new { TableName = tableName }) != 0;

    private static bool HasProjectIdColumns(SqliteConnection conn) =>
        new[] { "Courses", "Professors", "Rooms", "SavedTimetables" }
            .All(tableName => TableHasColumn(conn, tableName, "ProjectId"));

    private static bool HasProjectFoundationSchema(SqliteConnection conn) =>
        new[] { "SchemaMigrations", "MigrationBackups", "Departments", "Semesters", "Projects" }
            .All(tableName => TableExists(conn, tableName))
        && HasProjectIdColumns(conn);

    private static bool TableHasColumn(SqliteConnection conn, string tableName, string columnName) =>
        TableExists(conn, tableName)
        && conn.Query($"PRAGMA table_info({tableName})")
            .Any(row => string.Equals((string)row.name, columnName, StringComparison.OrdinalIgnoreCase));

    private static bool HasProjectScopedStorageSchema(SqliteConnection conn) =>
        HasProjectFoundationSchema(conn)
        && HasPrimaryKey(conn, "Courses", "PRIMARYKEY(ProjectId,Id,Section)")
        && HasPrimaryKey(conn, "Professors", "PRIMARYKEY(ProjectId,Id)")
        && HasPrimaryKey(conn, "Rooms", "PRIMARYKEY(ProjectId,Id)")
        && TableExists(conn, "ProjectCrossGroups")
        && TableExists(conn, "ProjectRetakeScenarios")
        && TableExists(conn, "ProjectSettings");

    private static void MigrateToProjectFoundation(SqliteConnection conn, string? backupPath)
    {
        using var tx = conn.BeginTransaction();
        try
        {
            conn.Execute(SqliteSchema.ProjectMigrationFoundation, transaction: tx);
            AddProjectIdColumn(conn, "Courses", tx);
            AddProjectIdColumn(conn, "Professors", tx);
            AddProjectIdColumn(conn, "Rooms", tx);
            AddProjectIdColumn(conn, "SavedTimetables", tx);

            var createdAt = DateTime.UtcNow.ToString("O");
            conn.Execute("INSERT OR IGNORE INTO Departments (Id, Name) VALUES (@Id, @Name)",
                new { Id = LegacyDepartmentId, Name = "기존 데이터" }, tx);
            conn.Execute("INSERT OR IGNORE INTO Semesters (Id, Name) VALUES (@Id, @Name)",
                new { Id = LegacySemesterId, Name = "이전 데이터" }, tx);
            conn.Execute(@"INSERT OR IGNORE INTO Projects (Id, DepartmentId, SemesterId, Name, AcademicYear, CreatedAt)
                           VALUES (@Id, @DepartmentId, @SemesterId, @Name, @AcademicYear, @CreatedAt)",
                new
                {
                    Id = LegacyProjectId,
                    DepartmentId = LegacyDepartmentId,
                    SemesterId = LegacySemesterId,
                    Name = "기존 데이터 프로젝트",
                    AcademicYear = DateTime.UtcNow.Year,
                    CreatedAt = createdAt,
                }, tx);

            foreach (var table in new[] { "Courses", "Professors", "Rooms", "SavedTimetables" })
                conn.Execute($"UPDATE {table} SET ProjectId = @ProjectId WHERE ProjectId = '' OR ProjectId IS NULL",
                    new { ProjectId = LegacyProjectId }, tx);

            if (!string.IsNullOrWhiteSpace(backupPath))
                conn.Execute(@"INSERT INTO MigrationBackups (Id, CreatedAt, FilePath, SchemaFrom, SchemaTo)
                               VALUES (@Id, @CreatedAt, @FilePath, @SchemaFrom, @SchemaTo)",
                    new
                    {
                        Id = Guid.NewGuid().ToString(),
                        CreatedAt = createdAt,
                        FilePath = backupPath,
                        SchemaFrom = 0,
                        SchemaTo = ProjectMigrationVersion,
                    }, tx);
            conn.Execute("INSERT OR IGNORE INTO SchemaMigrations (Version, AppliedAt) VALUES (@Version, @AppliedAt)",
                new { Version = ProjectMigrationVersion, AppliedAt = createdAt }, tx);
            tx.Commit();
        }
        catch
        {
            tx.Rollback();
            throw;
        }
    }

    private static void AddProjectIdColumn(SqliteConnection conn, string table, SqliteTransaction tx)
    {
        var columns = conn.Query("PRAGMA table_info(" + table + ")", transaction: tx)
            .Select(row => (string)row.name)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        if (!columns.Contains("ProjectId"))
            conn.Execute("ALTER TABLE " + table + " ADD COLUMN ProjectId TEXT NOT NULL DEFAULT 'legacy-workspace'", transaction: tx);
    }

    private static void MigrateToProjectInputNormalization(SqliteConnection conn)
    {
        using var tx = conn.BeginTransaction();
        try
        {
            conn.Execute(SqliteSchema.ProjectInputNormalization, transaction: tx);
            var courses = conn.Query<CourseRow>("SELECT * FROM Courses WHERE ProjectId = @ProjectId",
                new { ProjectId = LegacyProjectId }, tx).ToList();
            foreach (var legacy in courses)
            {
                var courseId = $"{LegacyProjectId}:course:{legacy.Id}";
                var sectionId = $"{courseId}:section:{legacy.Section}";
                conn.Execute(@"INSERT OR IGNORE INTO ProjectCourses
                    (Id, ProjectId, LegacyCourseId, Name, Grade, CourseType, Department)
                    VALUES (@Id, @ProjectId, @LegacyCourseId, @Name, @Grade, @CourseType, @Department)",
                    new { Id = courseId, ProjectId = LegacyProjectId, LegacyCourseId = legacy.Id, legacy.Name, legacy.Grade, legacy.CourseType, legacy.Department }, tx);
                conn.Execute(@"INSERT OR IGNORE INTO ProjectCourseSections
                    (Id, ProjectCourseId, Section, ProfessorId, HoursPerWeek, Enrollment)
                    VALUES (@Id, @ProjectCourseId, @Section, @ProfessorId, @HoursPerWeek, @Enrollment)",
                    new { Id = sectionId, ProjectCourseId = courseId, legacy.Section, legacy.ProfessorId, legacy.HoursPerWeek, Enrollment = legacy.ExpectedEnrollment }, tx);
                var blocks = JsonSerializer.Deserialize<List<int>>(legacy.BlockStructureJson) ?? new List<int>();
                if (blocks.Count == 0 && legacy.HoursPerWeek > 0)
                    blocks.Add(legacy.HoursPerWeek);
                for (var index = 0; index < blocks.Count; index++)
                    conn.Execute(@"INSERT OR IGNORE INTO ProjectCourseBlocks
                        (Id, ProjectCourseSectionId, BlockOrder, PeriodCount)
                        VALUES (@Id, @ProjectCourseSectionId, @BlockOrder, @PeriodCount)",
                        new { Id = $"{sectionId}:block:{index + 1}", ProjectCourseSectionId = sectionId, BlockOrder = index + 1, PeriodCount = blocks[index] }, tx);
            }

            var professors = conn.Query<ProfessorRow>("SELECT * FROM Professors WHERE ProjectId = @ProjectId",
                new { ProjectId = LegacyProjectId }, tx).ToList();
            foreach (var professor in professors)
            {
                foreach (var slot in JsonSerializer.Deserialize<List<TimeSlot>>(professor.UnavailableSlotsJson) ?? new List<TimeSlot>())
                    conn.Execute(@"INSERT OR IGNORE INTO ProfessorTimePreferences (ProjectId, ProfessorId, Day, Period, State)
                                   VALUES (@ProjectId, @ProfessorId, @Day, @Period, 'UNAVAILABLE')",
                        new { ProjectId = LegacyProjectId, ProfessorId = professor.Id, slot.Day, slot.Period }, tx);
            }

            conn.Execute("INSERT INTO SchemaMigrations (Version, AppliedAt) VALUES (@Version, @AppliedAt)",
                new { Version = ProjectInputNormalizationVersion, AppliedAt = DateTime.UtcNow.ToString("O") }, tx);
            tx.Commit();
        }
        catch
        {
            tx.Rollback();
            throw;
        }
    }

    private static void MigrateRoomAvailabilityReason(SqliteConnection conn)
    {
        using var tx = conn.BeginTransaction();
        try
        {
            var columns = conn.Query("PRAGMA table_info(RoomAvailability)", transaction: tx)
                .Select(row => (string)row.name)
                .ToHashSet(StringComparer.OrdinalIgnoreCase);
            if (!columns.Contains("UnavailableReason"))
                conn.Execute("ALTER TABLE RoomAvailability ADD COLUMN UnavailableReason TEXT NULL", transaction: tx);
            conn.Execute("INSERT INTO SchemaMigrations (Version, AppliedAt) VALUES (@Version, @AppliedAt)",
                new { Version = RoomAvailabilityReasonVersion, AppliedAt = DateTime.UtcNow.ToString("O") }, tx);
            tx.Commit();
        }
        catch
        {
            tx.Rollback();
            throw;
        }
    }

    private static void MigrateSchedulingRunPersistence(SqliteConnection conn)
    {
        using var tx = conn.BeginTransaction();
        try
        {
            conn.Execute(SqliteSchema.SchedulingRunPersistence, transaction: tx);
            conn.Execute("INSERT INTO SchemaMigrations (Version, AppliedAt) VALUES (@Version, @AppliedAt)",
                new { Version = SchedulingRunPersistenceVersion, AppliedAt = DateTime.UtcNow.ToString("O") }, tx);
            tx.Commit();
        }
        catch
        {
            tx.Rollback();
            throw;
        }
    }

    private static void MigrateRemoveLoginSchemaArtifacts(
        SqliteConnection conn,
        string? backupPath,
        bool migrationAlreadyApplied)
    {
        var hasLegacyAppUsers = TableExists(conn, "AppUsers");
        using var tx = conn.BeginTransaction();
        try
        {
            if (hasLegacyAppUsers)
                conn.Execute("DROP TABLE AppUsers", transaction: tx);

            var foreignKeyIssues = conn.Query("PRAGMA foreign_key_check", transaction: tx).ToList();
            if (foreignKeyIssues.Count != 0)
                throw new InvalidOperationException("Login schema cleanup produced foreign-key violations.");

            var integrityResult = conn.QueryFirstOrDefault<string>("PRAGMA integrity_check", transaction: tx);
            if (!string.Equals(integrityResult, "ok", StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("Login schema cleanup failed the SQLite integrity check.");

            var appliedAt = DateTime.UtcNow.ToString("O");
            if (hasLegacyAppUsers && !string.IsNullOrWhiteSpace(backupPath))
                conn.Execute(@"INSERT INTO MigrationBackups (Id, CreatedAt, FilePath, SchemaFrom, SchemaTo)
                               VALUES (@Id, @CreatedAt, @FilePath, @SchemaFrom, @SchemaTo)",
                    new
                    {
                        Id = Guid.NewGuid().ToString(),
                        CreatedAt = appliedAt,
                        FilePath = backupPath,
                        SchemaFrom = LoginSchemaCleanupVersion - 1,
                        SchemaTo = LoginSchemaCleanupVersion,
                    }, tx);

            if (!migrationAlreadyApplied)
                conn.Execute("INSERT INTO SchemaMigrations (Version, AppliedAt) VALUES (@Version, @AppliedAt)",
                    new { Version = LoginSchemaCleanupVersion, AppliedAt = appliedAt }, tx);
            tx.Commit();
        }
        catch
        {
            tx.Rollback();
            throw;
        }
    }

    private static void MigrateCourseUnavailableRooms(SqliteConnection conn)
    {
        var columns = conn.Query("PRAGMA table_info(Courses)")
            .Select(row => (string)row.name);
        if (columns.Contains("UnavailableRoomsJson")) return;
        conn.Execute("ALTER TABLE Courses ADD COLUMN UnavailableRoomsJson TEXT NOT NULL DEFAULT '[]'");
    }

    private static void MigrateSchoolFixedCourseFields(SqliteConnection conn)
    {
        var columns = conn.Query("PRAGMA table_info(Courses)")
            .Select(row => (string)row.name)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        if (!columns.Contains("IsSchoolFixed"))
            conn.Execute("ALTER TABLE Courses ADD COLUMN IsSchoolFixed INTEGER NOT NULL DEFAULT 0");
        if (!columns.Contains("SchoolFixedTargetGrade"))
            conn.Execute("ALTER TABLE Courses ADD COLUMN SchoolFixedTargetGrade INTEGER NOT NULL DEFAULT 0");
    }

    private static void MigrateSavedTimetableSnapshot(SqliteConnection conn)
    {
        var columns = conn.Query("PRAGMA table_info(SavedTimetables)")
            .Select(row => (string)row.name);
        if (columns.Contains("SnapshotJson")) return;
        conn.Execute("ALTER TABLE SavedTimetables ADD COLUMN SnapshotJson TEXT");
    }

    private static void MigrateSavedTimetableLunchPeriods(SqliteConnection conn)
    {
        var columns = conn.Query("PRAGMA table_info(SavedTimetables)")
            .Select(row => (string)row.name)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        if (columns.Contains("LunchPeriodsJson")) return;
        conn.Execute("ALTER TABLE SavedTimetables ADD COLUMN LunchPeriodsJson TEXT");
    }

    private static void MigrateSavedManualCrossAssignmentIds(SqliteConnection conn)
    {
        var columns = conn.Query("PRAGMA table_info(SavedTimetableManualCrossLinks)")
            .Select(row => (string)row.name)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        if (!columns.Contains("SourceAssignmentId"))
            conn.Execute("ALTER TABLE SavedTimetableManualCrossLinks ADD COLUMN SourceAssignmentId TEXT");
        if (!columns.Contains("TargetAssignmentId"))
            conn.Execute("ALTER TABLE SavedTimetableManualCrossLinks ADD COLUMN TargetAssignmentId TEXT");
    }

    private static void MigrateProfessorUnavailableRooms(SqliteConnection conn)
    {
        var columns = conn.Query("PRAGMA table_info(Professors)")
            .Select(row => (string)row.name);
        if (columns.Contains("UnavailableRoomsJson")) return;
        conn.Execute("ALTER TABLE Professors ADD COLUMN UnavailableRoomsJson TEXT NOT NULL DEFAULT '[]'");
    }

    private static void ClearDeprecatedProfessorUnavailableRooms(SqliteConnection conn)
    {
        var columns = conn.Query("PRAGMA table_info(Professors)")
            .Select(row => (string)row.name)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        if (!columns.Contains("UnavailableRoomsJson")) return;

        conn.Execute("UPDATE Professors SET UnavailableRoomsJson = '[]' WHERE UnavailableRoomsJson <> '[]'");
    }

    private static void MigrateLegacyProfessorRoomWhitelistRemoved(SqliteConnection conn)
    {
        var columns = conn.Query("PRAGMA table_info(Professors)")
            .Select(row => (string)row.name)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        if (!columns.Contains(LegacyProfessorRoomWhitelistColumn)) return;

        conn.Execute("CREATE TABLE Professors_v2 (" +
            "Id TEXT PRIMARY KEY, Name TEXT NOT NULL, " +
            "UnavailableSlotsJson TEXT NOT NULL, " +
            "UnavailableRoomsJson TEXT NOT NULL DEFAULT '[]')");
        conn.Execute(@"INSERT OR REPLACE INTO Professors_v2
            (Id, Name, UnavailableSlotsJson, UnavailableRoomsJson)
            SELECT Id, Name, UnavailableSlotsJson, UnavailableRoomsJson
            FROM Professors");
        conn.Execute("DROP TABLE Professors");
        conn.Execute("ALTER TABLE Professors_v2 RENAME TO Professors");
    }

    private static void MigrateRoomMetadata(SqliteConnection conn)
    {
        var columns = conn.Query("PRAGMA table_info(Rooms)")
            .Select(row => (string)row.name)
            .ToHashSet();
        if (!columns.Contains("IsLab"))
            conn.Execute("ALTER TABLE Rooms ADD COLUMN IsLab INTEGER NOT NULL DEFAULT 0");
        if (!columns.Contains("Capacity"))
            conn.Execute("ALTER TABLE Rooms ADD COLUMN Capacity INTEGER NOT NULL DEFAULT 0");
        if (!columns.Contains("IsImportedFromExcel"))
            conn.Execute("ALTER TABLE Rooms ADD COLUMN IsImportedFromExcel INTEGER NOT NULL DEFAULT 0");
    }

    private static void MigrateCourseExpectedEnrollment(SqliteConnection conn)
    {
        var columns = conn.Query("PRAGMA table_info(Courses)")
            .Select(row => (string)row.name)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        if (!columns.Contains("ExpectedEnrollment"))
            conn.Execute("ALTER TABLE Courses ADD COLUMN ExpectedEnrollment INTEGER NULL");
    }

    private static void MigrateToProjectScopedStorage(
        SqliteConnection conn,
        string? backupPath,
        bool recordBackup)
    {
        using var tx = conn.BeginTransaction();
        try
        {
            RecreateCoursesWithProjectScopedKey(conn, tx);
            RecreateProfessorsWithProjectScopedKey(conn, tx);
            RecreateRoomsWithProjectScopedKey(conn, tx);
            conn.Execute(SqliteSchema.ProjectScopedStorage, transaction: tx);
            conn.Execute(@"INSERT OR IGNORE INTO ProjectCrossGroups (ProjectId, Id, BaseIdsJson)
                           SELECT @ProjectId, Id, BaseIdsJson FROM CrossGroups",
                new { ProjectId = LegacyProjectId }, tx);
            conn.Execute(@"INSERT OR IGNORE INTO ProjectRetakeScenarios (ProjectId, CurrentGrade, RetakeBaseId)
                           SELECT @ProjectId, CurrentGrade, RetakeBaseId FROM RetakeScenarios",
                new { ProjectId = LegacyProjectId }, tx);
            conn.Execute(@"INSERT OR IGNORE INTO ProjectSettings (ProjectId, SchedulePolicyJson)
                           SELECT @ProjectId, SchedulePolicyJson FROM AppSettings WHERE Id = 1",
                new { ProjectId = LegacyProjectId }, tx);

            var foreignKeyIssues = conn.Query("PRAGMA foreign_key_check", transaction: tx).ToList();
            if (foreignKeyIssues.Count != 0)
                throw new InvalidOperationException("Project storage migration produced foreign-key violations.");

            var integrityResult = conn.QueryFirstOrDefault<string>("PRAGMA integrity_check", transaction: tx);
            if (!string.Equals(integrityResult, "ok", StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("Project storage migration failed the SQLite integrity check.");

            var appliedAt = DateTime.UtcNow.ToString("O");
            if (recordBackup && !string.IsNullOrWhiteSpace(backupPath))
                conn.Execute(@"INSERT INTO MigrationBackups (Id, CreatedAt, FilePath, SchemaFrom, SchemaTo)
                               VALUES (@Id, @CreatedAt, @FilePath, @SchemaFrom, @SchemaTo)",
                    new
                    {
                        Id = Guid.NewGuid().ToString(),
                        CreatedAt = appliedAt,
                        FilePath = backupPath,
                        SchemaFrom = ProjectScopedStorageVersion - 1,
                        SchemaTo = ProjectScopedStorageVersion,
                    }, tx);

            conn.Execute("INSERT OR IGNORE INTO SchemaMigrations (Version, AppliedAt) VALUES (@Version, @AppliedAt)",
                new { Version = ProjectScopedStorageVersion, AppliedAt = appliedAt }, tx);
            tx.Commit();
        }
        catch
        {
            tx.Rollback();
            throw;
        }
    }

    private static void MigrateProjectAcademicTerm(SqliteConnection conn)
    {
        using var tx = conn.BeginTransaction();
        try
        {
            var columns = conn.Query("PRAGMA table_info(Projects)", transaction: tx)
                .Select(row => (string)row.name)
                .ToHashSet(StringComparer.OrdinalIgnoreCase);
            if (!columns.Contains("AcademicYear"))
                conn.Execute("ALTER TABLE Projects ADD COLUMN AcademicYear INTEGER NOT NULL DEFAULT 0", transaction: tx);

            conn.Execute(@"UPDATE Projects
                           SET AcademicYear = CASE
                               WHEN CAST(substr(CreatedAt, 1, 4) AS INTEGER) > 0
                                   THEN CAST(substr(CreatedAt, 1, 4) AS INTEGER)
                               ELSE @CurrentYear
                           END
                           WHERE AcademicYear <= 0",
                new { CurrentYear = DateTime.UtcNow.Year }, tx);
            conn.Execute("INSERT OR IGNORE INTO SchemaMigrations (Version, AppliedAt) VALUES (@Version, @AppliedAt)",
                new { Version = ProjectAcademicTermVersion, AppliedAt = DateTime.UtcNow.ToString("O") }, tx);
            tx.Commit();
        }
        catch
        {
            tx.Rollback();
            throw;
        }
    }

    private static void MigrateLegacyProjectDisplayName(SqliteConnection conn)
    {
        using var tx = conn.BeginTransaction();
        try
        {
            conn.Execute(@"UPDATE Projects
                           SET Name = '기존 데이터 프로젝트'
                           WHERE Id = @ProjectId AND Name = 'Migrated legacy workspace'",
                new { ProjectId = LegacyProjectId }, tx);
            conn.Execute(@"UPDATE Departments
                           SET Name = '기존 데이터'
                           WHERE Id = @DepartmentId AND Name = 'Migrated legacy department'",
                new { DepartmentId = LegacyDepartmentId }, tx);
            conn.Execute(@"UPDATE Semesters
                           SET Name = '이전 데이터'
                           WHERE Id = @SemesterId AND Name = 'Migrated legacy semester'",
                new { SemesterId = LegacySemesterId }, tx);
            conn.Execute("INSERT OR IGNORE INTO SchemaMigrations (Version, AppliedAt) VALUES (@Version, @AppliedAt)",
                new { Version = LegacyProjectDisplayNameVersion, AppliedAt = DateTime.UtcNow.ToString("O") }, tx);
            tx.Commit();
        }
        catch
        {
            tx.Rollback();
            throw;
        }
    }

    private static void RecreateCoursesWithProjectScopedKey(SqliteConnection conn, SqliteTransaction tx)
    {
        if (HasPrimaryKey(conn, "Courses", "PRIMARYKEY(ProjectId,Id,Section)", tx))
            return;

        conn.Execute("CREATE TABLE Courses_v3 (" +
            "ProjectId TEXT NOT NULL, Id TEXT NOT NULL, Name TEXT NOT NULL, Grade INTEGER NOT NULL," +
            "HoursPerWeek INTEGER NOT NULL, CourseType TEXT NOT NULL, ProfessorId TEXT NOT NULL," +
            "ExpectedEnrollment INTEGER NULL, Section INTEGER NOT NULL DEFAULT 1, Department TEXT NOT NULL," +
            "FixedRoomsJson TEXT NOT NULL, UnavailableRoomsJson TEXT NOT NULL DEFAULT '[]'," +
            "BlockStructureJson TEXT NOT NULL, IsFixed INTEGER NOT NULL, FixedSlotsJson TEXT NOT NULL," +
            "IsSchoolFixed INTEGER NOT NULL DEFAULT 0, SchoolFixedTargetGrade INTEGER NOT NULL DEFAULT 0," +
            "CoteachProfsJson TEXT NOT NULL, PRIMARY KEY (ProjectId, Id, Section))", transaction: tx);
        conn.Execute(@"INSERT INTO Courses_v3
            (ProjectId,Id,Name,Grade,HoursPerWeek,CourseType,ProfessorId,ExpectedEnrollment,Section,Department,
             FixedRoomsJson,UnavailableRoomsJson,BlockStructureJson,IsFixed,FixedSlotsJson,
             IsSchoolFixed,SchoolFixedTargetGrade,CoteachProfsJson)
            SELECT ProjectId,Id,Name,Grade,HoursPerWeek,CourseType,ProfessorId,ExpectedEnrollment,Section,Department,
                   FixedRoomsJson,UnavailableRoomsJson,BlockStructureJson,IsFixed,FixedSlotsJson,
                   IsSchoolFixed,SchoolFixedTargetGrade,CoteachProfsJson
            FROM Courses", transaction: tx);
        conn.Execute("DROP TABLE Courses", transaction: tx);
        conn.Execute("ALTER TABLE Courses_v3 RENAME TO Courses", transaction: tx);
    }

    private static void RecreateProfessorsWithProjectScopedKey(SqliteConnection conn, SqliteTransaction tx)
    {
        if (HasPrimaryKey(conn, "Professors", "PRIMARYKEY(ProjectId,Id)", tx))
            return;

        conn.Execute("CREATE TABLE Professors_v3 (" +
            "ProjectId TEXT NOT NULL, Id TEXT NOT NULL, Name TEXT NOT NULL, " +
            "UnavailableSlotsJson TEXT NOT NULL, UnavailableRoomsJson TEXT NOT NULL DEFAULT '[]', " +
            "PRIMARY KEY (ProjectId, Id))", transaction: tx);
        conn.Execute(@"INSERT INTO Professors_v3
            (ProjectId, Id, Name, UnavailableSlotsJson, UnavailableRoomsJson)
            SELECT ProjectId, Id, Name, UnavailableSlotsJson, UnavailableRoomsJson
            FROM Professors", transaction: tx);
        conn.Execute("DROP TABLE Professors", transaction: tx);
        conn.Execute("ALTER TABLE Professors_v3 RENAME TO Professors", transaction: tx);
    }

    private static void RecreateRoomsWithProjectScopedKey(SqliteConnection conn, SqliteTransaction tx)
    {
        if (HasPrimaryKey(conn, "Rooms", "PRIMARYKEY(ProjectId,Id)", tx))
            return;

        conn.Execute("CREATE TABLE Rooms_v2 (" +
            "ProjectId TEXT NOT NULL, Id TEXT NOT NULL, Name TEXT NOT NULL, " +
            "IsLab INTEGER NOT NULL DEFAULT 0, Capacity INTEGER NOT NULL DEFAULT 0, " +
            "IsImportedFromExcel INTEGER NOT NULL DEFAULT 0, PRIMARY KEY (ProjectId, Id))", transaction: tx);
        conn.Execute(@"INSERT INTO Rooms_v2
            (ProjectId, Id, Name, IsLab, Capacity, IsImportedFromExcel)
            SELECT ProjectId, Id, Name, IsLab, Capacity, IsImportedFromExcel
            FROM Rooms", transaction: tx);
        conn.Execute("DROP TABLE Rooms", transaction: tx);
        conn.Execute("ALTER TABLE Rooms_v2 RENAME TO Rooms", transaction: tx);
    }

    private static bool HasPrimaryKey(
        SqliteConnection conn,
        string tableName,
        string normalizedPrimaryKey,
        SqliteTransaction? transaction = null)
    {
        var ddl = conn.QueryFirstOrDefault<string>(
            "SELECT sql FROM sqlite_master WHERE type = 'table' AND name = @TableName",
            new { TableName = tableName }, transaction);
        var normalizedDdl = string.Concat((ddl ?? string.Empty).Where(character => !char.IsWhiteSpace(character)));
        return normalizedDdl.Contains(normalizedPrimaryKey, StringComparison.OrdinalIgnoreCase);
    }

    public IReadOnlyList<ProjectRecord> LoadProjects()
    {
        using var conn = Open();
        return conn.Query<ProjectDbRow>(@"SELECT projects.Id, projects.Name, projects.DepartmentId, projects.SemesterId,
                                                 projects.AcademicYear, projects.CreatedAt, departments.Name AS DepartmentName,
                                                 semesters.Name AS SemesterName
                                          FROM Projects projects
                                          JOIN Departments departments ON departments.Id = projects.DepartmentId
                                          JOIN Semesters semesters ON semesters.Id = projects.SemesterId
                                          WHERE projects.Id <> @LegacyProjectId
                                             OR EXISTS (SELECT 1 FROM Courses WHERE ProjectId = projects.Id)
                                             OR EXISTS (SELECT 1 FROM Professors WHERE ProjectId = projects.Id)
                                             OR EXISTS (SELECT 1 FROM Rooms WHERE ProjectId = projects.Id)
                                             OR EXISTS (SELECT 1 FROM SavedTimetables WHERE ProjectId = projects.Id)
                                             OR EXISTS (SELECT 1 FROM ProjectCrossGroups WHERE ProjectId = projects.Id)
                                             OR EXISTS (SELECT 1 FROM ProjectRetakeScenarios WHERE ProjectId = projects.Id)
                                             OR EXISTS (SELECT 1 FROM ProfessorTimePreferences WHERE ProjectId = projects.Id)
                                             OR EXISTS (SELECT 1 FROM RoomAvailability WHERE ProjectId = projects.Id)
                                          ORDER BY projects.CreatedAt DESC, projects.Name",
                new { LegacyProjectId })
            .Select(row => row.ToRecord())
            .ToList();
    }

    public bool ProjectExists(string projectId)
    {
        using var conn = Open();
        return ProjectExists(conn, projectId);
    }

    public ProjectRecord CreateProject(string name) =>
        CreateProject(name, DateTime.Now.Year, "미지정 학기");

    public ProjectRecord CreateProject(string name, int academicYear, string semesterName)
    {
        var normalizedSemesterName = NormalizeAcademicTerm(academicYear, semesterName);
        var semesterId = $"local-semester:{normalizedSemesterName}";
        using var conn = Open();
        using var tx = conn.BeginTransaction();
        try
        {
            conn.Execute("INSERT OR IGNORE INTO Departments (Id, Name) VALUES (@Id, @Name)",
                new { Id = NewProjectDepartmentId, Name = "로컬 작업공간" }, tx);
            conn.Execute("INSERT OR IGNORE INTO Semesters (Id, Name) VALUES (@Id, @Name)",
                new { Id = semesterId, Name = normalizedSemesterName }, tx);
            var project = InsertProject(conn, tx, name, NewProjectDepartmentId, semesterId,
                "로컬 작업공간", normalizedSemesterName, academicYear);
            tx.Commit();
            return project;
        }
        catch
        {
            tx.Rollback();
            throw;
        }
    }

    public ProjectRecord UpdateProject(string projectId, string name, int academicYear, string semesterName)
    {
        var normalizedName = name?.Trim() ?? "";
        if (string.IsNullOrWhiteSpace(normalizedName)) throw new ArgumentException("프로젝트명을 입력하세요.", nameof(name));
        var normalizedSemester = NormalizeAcademicTerm(academicYear, semesterName);
        var semesterId = $"local-semester:{normalizedSemester}";
        using var conn = Open();
        using var tx = conn.BeginTransaction();
        if (!ProjectExists(conn, projectId, tx)) throw new InvalidOperationException("프로젝트를 찾을 수 없습니다.");
        var duplicate = conn.QueryFirstOrDefault<long>("SELECT COUNT(*) FROM Projects WHERE Id <> @ProjectId AND lower(Name) = lower(@Name)", new { ProjectId = projectId, Name = normalizedName });
        if (duplicate > 0) throw new InvalidOperationException("같은 프로젝트명이 이미 있습니다. 다른 프로젝트명을 입력하세요.");
        conn.Execute("INSERT OR IGNORE INTO Semesters (Id, Name) VALUES (@Id, @Name)", new { Id = semesterId, Name = normalizedSemester }, tx);
        conn.Execute("UPDATE Projects SET Name=@Name, AcademicYear=@AcademicYear, SemesterId=@SemesterId WHERE Id=@ProjectId", new { ProjectId = projectId, Name = normalizedName, AcademicYear = academicYear, SemesterId = semesterId }, tx);
        tx.Commit();
        return LoadProjects().Single(project => project.Id == projectId);
    }

    public void DeleteProject(string projectId)
    {
        if (string.IsNullOrWhiteSpace(projectId))
            throw new ArgumentException("삭제할 프로젝트를 선택하세요.", nameof(projectId));

        using var conn = Open();
        using var tx = conn.BeginTransaction();
        try
        {
            if (!ProjectExists(conn, projectId, tx))
                throw new InvalidOperationException("삭제할 프로젝트를 찾을 수 없습니다.");

            conn.Execute(@"DELETE FROM TimetableVersionAssignments WHERE TimetableVersionId IN (
                               SELECT versions.Id FROM TimetableVersions versions
                               JOIN SavedTimetables timetables ON timetables.Id = versions.SavedTimetableId
                               WHERE timetables.ProjectId = @ProjectId);
                           DELETE FROM FinalizedTimetables WHERE ProjectId = @ProjectId;
                           DELETE FROM TimetableVersions WHERE SavedTimetableId IN (
                               SELECT Id FROM SavedTimetables WHERE ProjectId = @ProjectId);
                           DELETE FROM SavedTimetableActivities WHERE SavedTimetableId IN (
                               SELECT Id FROM SavedTimetables WHERE ProjectId = @ProjectId);
                           DELETE FROM SavedTimetableManualCrossLinks WHERE SavedTimetableId IN (
                               SELECT Id FROM SavedTimetables WHERE ProjectId = @ProjectId);
                           DELETE FROM SavedTimetables WHERE ProjectId = @ProjectId;
                           DELETE FROM SchedulingCandidateAssignments WHERE CandidateId IN (
                               SELECT candidates.Id FROM SchedulingCandidates candidates
                               JOIN SchedulingRuns runs ON runs.Id = candidates.RunId
                               WHERE runs.ProjectId = @ProjectId);
                           DELETE FROM SchedulingCandidates WHERE RunId IN (
                               SELECT Id FROM SchedulingRuns WHERE ProjectId = @ProjectId);
                           DELETE FROM SchedulingRunLogs WHERE RunId IN (
                               SELECT Id FROM SchedulingRuns WHERE ProjectId = @ProjectId);
                           DELETE FROM SchedulingRuns WHERE ProjectId = @ProjectId;
                           DELETE FROM ProfessorTimePreferences WHERE ProjectId = @ProjectId;
                           DELETE FROM RoomAvailability WHERE ProjectId = @ProjectId;
                           DELETE FROM ProjectCourseBlocks WHERE ProjectCourseSectionId IN (
                               SELECT sections.Id FROM ProjectCourseSections sections
                               JOIN ProjectCourses courses ON courses.Id = sections.ProjectCourseId
                               WHERE courses.ProjectId = @ProjectId);
                           DELETE FROM ProjectCourseSections WHERE ProjectCourseId IN (
                               SELECT Id FROM ProjectCourses WHERE ProjectId = @ProjectId);
                           DELETE FROM ProjectCourses WHERE ProjectId = @ProjectId;
                           DELETE FROM ProjectCrossGroups WHERE ProjectId = @ProjectId;
                           DELETE FROM ProjectRetakeScenarios WHERE ProjectId = @ProjectId;
                           DELETE FROM ProjectSettings WHERE ProjectId = @ProjectId;
                           DELETE FROM Courses WHERE ProjectId = @ProjectId;
                           DELETE FROM Professors WHERE ProjectId = @ProjectId;
                           DELETE FROM Rooms WHERE ProjectId = @ProjectId;
                           DELETE FROM Projects WHERE Id = @ProjectId;
                           UPDATE AppSettings SET LastActiveProjectId = NULL WHERE LastActiveProjectId = @ProjectId;",
                new { ProjectId = projectId }, tx);
            tx.Commit();
        }
        catch
        {
            tx.Rollback();
            throw;
        }
    }

    public ProjectRecord CloneProject(
        string sourceProjectId,
        string name,
        int? academicYear = null,
        string? semesterName = null)
    {
        if (string.IsNullOrWhiteSpace(sourceProjectId))
            throw new ArgumentException("복제할 원본 프로젝트를 선택하세요.", nameof(sourceProjectId));

        var sourceData = LoadAll(sourceProjectId);
        using var conn = Open();
        using var tx = conn.BeginTransaction();
        try
        {
            var source = conn.QueryFirstOrDefault<ProjectDbRow>(@"SELECT projects.Id, projects.Name, projects.DepartmentId,
                                                                         projects.SemesterId, projects.AcademicYear, projects.CreatedAt,
                                                                         departments.Name AS DepartmentName,
                                                                         semesters.Name AS SemesterName
                                                                  FROM Projects projects
                                                                  JOIN Departments departments ON departments.Id = projects.DepartmentId
                                                                  JOIN Semesters semesters ON semesters.Id = projects.SemesterId
                                                                  WHERE projects.Id = @ProjectId",
                new { ProjectId = sourceProjectId }, tx)
                ?? throw new InvalidOperationException("복제할 원본 프로젝트를 찾을 수 없습니다.");
            var destinationYear = academicYear ?? source.AcademicYear;
            var destinationSemester = NormalizeAcademicTerm(destinationYear, semesterName ?? source.SemesterName);
            var destinationSemesterId = $"local-semester:{destinationSemester}";
            conn.Execute("INSERT OR IGNORE INTO Semesters (Id, Name) VALUES (@Id, @Name)",
                new { Id = destinationSemesterId, Name = destinationSemester }, tx);
            var project = InsertProject(conn, tx, name, source.DepartmentId, destinationSemesterId,
                source.DepartmentName, destinationSemester, destinationYear);

            SaveAll(conn, tx, sourceData, project.Id);
            conn.Execute(@"INSERT INTO ProfessorTimePreferences (ProjectId, ProfessorId, Day, Period, State)
                           SELECT @DestinationProjectId, ProfessorId, Day, Period, State
                           FROM ProfessorTimePreferences
                           WHERE ProjectId = @SourceProjectId",
                new { DestinationProjectId = project.Id, SourceProjectId = sourceProjectId }, tx);
            conn.Execute(@"INSERT INTO RoomAvailability (ProjectId, RoomId, Day, Period, IsAvailable, UnavailableReason)
                           SELECT @DestinationProjectId, RoomId, Day, Period, IsAvailable, UnavailableReason
                           FROM RoomAvailability
                           WHERE ProjectId = @SourceProjectId",
                new { DestinationProjectId = project.Id, SourceProjectId = sourceProjectId }, tx);
            CloneProjectTimetablesAndRuns(conn, tx, sourceProjectId, project.Id);
            tx.Commit();
            return project;
        }
        catch
        {
            tx.Rollback();
            throw;
        }
    }

    private static void CloneProjectTimetablesAndRuns(
        SqliteConnection conn,
        SqliteTransaction tx,
        string sourceProjectId,
        string destinationProjectId)
    {
        var runIds = new Dictionary<string, string>(StringComparer.Ordinal);
        var candidateIds = new Dictionary<string, string>(StringComparer.Ordinal);
        var timetableIds = new Dictionary<string, string>(StringComparer.Ordinal);
        var versionIds = new Dictionary<string, string>(StringComparer.Ordinal);
        var sourceRuns = conn.Query<dynamic>("SELECT * FROM SchedulingRuns WHERE ProjectId = @ProjectId", new { ProjectId = sourceProjectId }, tx).ToList();

        foreach (var sourceRun in sourceRuns)
        {
            var sourceRunId = (string)sourceRun.Id;
            var destinationRunId = Guid.NewGuid().ToString();
            runIds.Add(sourceRunId, destinationRunId);
            conn.Execute(@"INSERT INTO SchedulingRuns
                (Id, ProjectId, CreatedAt, CompletedAt, Status, CandidateCount, TimeLimitSeconds,
                 DiversityLevel, RandomSeed, ExistingTimetableRetentionRate, PreferenceWeight,
                 SnapshotJson, SelectedCandidateId, SavedTimetableId)
                VALUES (@Id, @ProjectId, @CreatedAt, @CompletedAt, @Status, @CandidateCount,
                 @TimeLimitSeconds, @DiversityLevel, @RandomSeed, @ExistingTimetableRetentionRate,
                 @PreferenceWeight, @SnapshotJson, NULL, NULL)",
                new
                {
                    Id = destinationRunId,
                    ProjectId = destinationProjectId,
                    CreatedAt = (string)sourceRun.CreatedAt,
                    CompletedAt = (string?)sourceRun.CompletedAt,
                    Status = (string)sourceRun.Status,
                    CandidateCount = (long)sourceRun.CandidateCount,
                    TimeLimitSeconds = (long)sourceRun.TimeLimitSeconds,
                    DiversityLevel = (long)sourceRun.DiversityLevel,
                    RandomSeed = (long)sourceRun.RandomSeed,
                    ExistingTimetableRetentionRate = (double)sourceRun.ExistingTimetableRetentionRate,
                    PreferenceWeight = (double)sourceRun.PreferenceWeight,
                    SnapshotJson = (string)sourceRun.SnapshotJson,
                }, tx);

            foreach (var log in conn.Query<dynamic>("SELECT * FROM SchedulingRunLogs WHERE RunId = @RunId", new { RunId = sourceRunId }, tx))
                conn.Execute(@"INSERT INTO SchedulingRunLogs (Id, RunId, CreatedAt, Level, Message, Sequence)
                               VALUES (@Id, @RunId, @CreatedAt, @Level, @Message, @Sequence)",
                    new { Id = Guid.NewGuid().ToString(), RunId = destinationRunId, CreatedAt = (string)log.CreatedAt, Level = (string)log.Level, Message = (string)log.Message, Sequence = (long)log.Sequence }, tx);

            foreach (var candidate in conn.Query<dynamic>("SELECT * FROM SchedulingCandidates WHERE RunId = @RunId", new { RunId = sourceRunId }, tx))
            {
                var sourceCandidateId = (string)candidate.Id;
                var destinationCandidateId = Guid.NewGuid().ToString();
                candidateIds.Add(sourceCandidateId, destinationCandidateId);
                conn.Execute(@"INSERT INTO SchedulingCandidates
                    (Id, RunId, Rank, TotalScore, Sc01, Sc02, Sc03, Sc04, LunchPeriodsJson)
                    VALUES (@Id, @RunId, @Rank, @TotalScore, @Sc01, @Sc02, @Sc03, @Sc04, @LunchPeriodsJson)",
                    new
                    {
                        Id = destinationCandidateId,
                        RunId = destinationRunId,
                        Rank = (long)candidate.Rank,
                        TotalScore = (double)candidate.TotalScore,
                        Sc01 = (double)candidate.Sc01,
                        Sc02 = (double)candidate.Sc02,
                        Sc03 = (double)candidate.Sc03,
                        Sc04 = (double)candidate.Sc04,
                        LunchPeriodsJson = (string)candidate.LunchPeriodsJson,
                    }, tx);
                foreach (var assignment in conn.Query<dynamic>("SELECT * FROM SchedulingCandidateAssignments WHERE CandidateId = @CandidateId", new { CandidateId = sourceCandidateId }, tx))
                    conn.Execute(@"INSERT INTO SchedulingCandidateAssignments
                        (CandidateId, Sequence, CourseId, Day, Period, RoomId, AssignmentId)
                        VALUES (@CandidateId, @Sequence, @CourseId, @Day, @Period, @RoomId, @AssignmentId)",
                        new { CandidateId = destinationCandidateId, Sequence = (long)assignment.Sequence, CourseId = (string)assignment.CourseId, Day = (long)assignment.Day, Period = (long)assignment.Period, RoomId = (string)assignment.RoomId, AssignmentId = (string)assignment.AssignmentId }, tx);
            }
        }

        foreach (var timetable in conn.Query<dynamic>("SELECT * FROM SavedTimetables WHERE ProjectId = @ProjectId", new { ProjectId = sourceProjectId }, tx))
        {
            var sourceTimetableId = (string)timetable.Id;
            var destinationTimetableId = Guid.NewGuid().ToString();
            timetableIds.Add(sourceTimetableId, destinationTimetableId);
            conn.Execute(@"INSERT INTO SavedTimetables
                (Id, ProjectId, Name, CreatedAt, AssignmentsJson, SnapshotJson, LunchPeriodsJson)
                VALUES (@Id, @ProjectId, @Name, @CreatedAt, @AssignmentsJson, @SnapshotJson, @LunchPeriodsJson)",
                new { Id = destinationTimetableId, ProjectId = destinationProjectId, Name = (string)timetable.Name, CreatedAt = (string)timetable.CreatedAt, AssignmentsJson = (string)timetable.AssignmentsJson, SnapshotJson = (string?)timetable.SnapshotJson, LunchPeriodsJson = (string?)timetable.LunchPeriodsJson }, tx);

            foreach (var link in conn.Query<dynamic>("SELECT * FROM SavedTimetableManualCrossLinks WHERE SavedTimetableId = @SavedTimetableId", new { SavedTimetableId = sourceTimetableId }, tx))
                conn.Execute(@"INSERT INTO SavedTimetableManualCrossLinks
                    (Id, SavedTimetableId, SourceCourseId, SourceGrade, SourceSection, SourceDay, SourcePeriod, SourceRoomId,
                     TargetCourseId, TargetGrade, TargetSection, TargetDay, TargetPeriod, TargetRoomId, PolicyType,
                     SourceAssignmentId, TargetAssignmentId, CreatedAt)
                    VALUES (@Id, @SavedTimetableId, @SourceCourseId, @SourceGrade, @SourceSection, @SourceDay, @SourcePeriod, @SourceRoomId,
                     @TargetCourseId, @TargetGrade, @TargetSection, @TargetDay, @TargetPeriod, @TargetRoomId, @PolicyType,
                     @SourceAssignmentId, @TargetAssignmentId, @CreatedAt)",
                    new { Id = Guid.NewGuid().ToString(), SavedTimetableId = destinationTimetableId, SourceCourseId = (string)link.SourceCourseId, SourceGrade = (long)link.SourceGrade, SourceSection = (string?)link.SourceSection, SourceDay = (long)link.SourceDay, SourcePeriod = (long)link.SourcePeriod, SourceRoomId = (string)link.SourceRoomId, TargetCourseId = (string)link.TargetCourseId, TargetGrade = (long)link.TargetGrade, TargetSection = (string?)link.TargetSection, TargetDay = (long)link.TargetDay, TargetPeriod = (long)link.TargetPeriod, TargetRoomId = (string)link.TargetRoomId, PolicyType = (string)link.PolicyType, SourceAssignmentId = (string?)link.SourceAssignmentId, TargetAssignmentId = (string?)link.TargetAssignmentId, CreatedAt = (string)link.CreatedAt }, tx);

            foreach (var activity in conn.Query<dynamic>("SELECT * FROM SavedTimetableActivities WHERE SavedTimetableId = @SavedTimetableId", new { SavedTimetableId = sourceTimetableId }, tx))
                conn.Execute(@"INSERT INTO SavedTimetableActivities (Id, SavedTimetableId, CreatedAt, Category, Description, RouteKey)
                               VALUES (@Id, @SavedTimetableId, @CreatedAt, @Category, @Description, @RouteKey)",
                    new { Id = Guid.NewGuid().ToString(), SavedTimetableId = destinationTimetableId, CreatedAt = (string)activity.CreatedAt, Category = (string)activity.Category, Description = (string)activity.Description, RouteKey = (string?)activity.RouteKey }, tx);
        }

        var sourceFinalizedTimetableId = conn.QueryFirstOrDefault<string>(
            "SELECT SavedTimetableId FROM FinalizedTimetables WHERE ProjectId = @ProjectId",
            new { ProjectId = sourceProjectId }, tx);
        if (!string.IsNullOrWhiteSpace(sourceFinalizedTimetableId)
            && timetableIds.TryGetValue(sourceFinalizedTimetableId, out var destinationFinalizedTimetableId))
        {
            conn.Execute(@"INSERT INTO FinalizedTimetables (ProjectId, SavedTimetableId, FinalizedAt)
                           VALUES (@ProjectId, @SavedTimetableId, @FinalizedAt)",
                new { ProjectId = destinationProjectId, SavedTimetableId = destinationFinalizedTimetableId, FinalizedAt = DateTime.UtcNow.ToString("O") }, tx);
        }

        foreach (var version in conn.Query<dynamic>(@"SELECT versions.* FROM TimetableVersions versions
                                                       JOIN SavedTimetables timetables ON timetables.Id = versions.SavedTimetableId
                                                       WHERE timetables.ProjectId = @ProjectId", new { ProjectId = sourceProjectId }, tx))
        {
            var sourceVersionId = (string)version.Id;
            var destinationVersionId = Guid.NewGuid().ToString();
            if (!timetableIds.TryGetValue((string)version.SavedTimetableId, out var destinationTimetableId)
                || !candidateIds.TryGetValue((string)version.SourceCandidateId, out var destinationCandidateId))
                throw new InvalidOperationException("복제할 시간표 버전의 원본 관계를 찾을 수 없습니다.");
            versionIds.Add(sourceVersionId, destinationVersionId);
            conn.Execute(@"INSERT INTO TimetableVersions (Id, SavedTimetableId, Version, CreatedAt, SourceCandidateId)
                           VALUES (@Id, @SavedTimetableId, @Version, @CreatedAt, @SourceCandidateId)",
                new { Id = destinationVersionId, SavedTimetableId = destinationTimetableId, Version = (long)version.Version, CreatedAt = (string)version.CreatedAt, SourceCandidateId = destinationCandidateId }, tx);
            foreach (var assignment in conn.Query<dynamic>("SELECT * FROM TimetableVersionAssignments WHERE TimetableVersionId = @TimetableVersionId", new { TimetableVersionId = sourceVersionId }, tx))
                conn.Execute(@"INSERT INTO TimetableVersionAssignments
                    (TimetableVersionId, Sequence, CourseId, Day, Period, RoomId, AssignmentId)
                    VALUES (@TimetableVersionId, @Sequence, @CourseId, @Day, @Period, @RoomId, @AssignmentId)",
                    new { TimetableVersionId = destinationVersionId, Sequence = (long)assignment.Sequence, CourseId = (string)assignment.CourseId, Day = (long)assignment.Day, Period = (long)assignment.Period, RoomId = (string)assignment.RoomId, AssignmentId = (string)assignment.AssignmentId }, tx);
        }

        foreach (var sourceRun in sourceRuns)
        {
            var sourceSelectedCandidateId = (string?)sourceRun.SelectedCandidateId;
            var sourceSavedTimetableId = (string?)sourceRun.SavedTimetableId;
            if (!runIds.TryGetValue((string)sourceRun.Id, out var destinationRunId)) continue;
            conn.Execute("UPDATE SchedulingRuns SET SelectedCandidateId = @SelectedCandidateId, SavedTimetableId = @SavedTimetableId WHERE Id = @Id",
                new
                {
                    Id = destinationRunId,
                    SelectedCandidateId = string.IsNullOrWhiteSpace(sourceSelectedCandidateId) ? null : candidateIds.TryGetValue(sourceSelectedCandidateId, out var selectedCandidateId) ? selectedCandidateId : throw new InvalidOperationException("복제할 실행의 후보 관계를 찾을 수 없습니다."),
                    SavedTimetableId = string.IsNullOrWhiteSpace(sourceSavedTimetableId) ? null : timetableIds.TryGetValue(sourceSavedTimetableId, out var savedTimetableId) ? savedTimetableId : throw new InvalidOperationException("복제할 실행의 시간표 관계를 찾을 수 없습니다."),
                }, tx);
        }
    }

    private static ProjectRecord InsertProject(
        SqliteConnection conn,
        SqliteTransaction tx,
        string name,
        string departmentId,
        string semesterId,
        string departmentName,
        string semesterName,
        int academicYear)
    {
        var normalizedName = name?.Trim();
        if (string.IsNullOrWhiteSpace(normalizedName))
            throw new ArgumentException("프로젝트명을 입력하세요.", nameof(name));
        var duplicateProject = conn.QueryFirstOrDefault<string>(
            "SELECT Id FROM Projects WHERE Name = @Name COLLATE NOCASE LIMIT 1",
            new { Name = normalizedName }, tx);
        if (!string.IsNullOrWhiteSpace(duplicateProject))
            throw new InvalidOperationException("같은 프로젝트명이 이미 있습니다. 다른 프로젝트명을 입력하세요.");

        var project = new ProjectRecord(
            Guid.NewGuid().ToString(),
            normalizedName,
            departmentName,
            semesterName,
            DateTime.UtcNow,
            academicYear);
        conn.Execute(@"INSERT INTO Projects (Id, DepartmentId, SemesterId, Name, AcademicYear, CreatedAt)
                       VALUES (@Id, @DepartmentId, @SemesterId, @Name, @AcademicYear, @CreatedAt)",
            new
            {
                project.Id,
                DepartmentId = departmentId,
                SemesterId = semesterId,
                project.Name,
                project.AcademicYear,
                CreatedAt = project.CreatedAt.ToString("O"),
            }, tx);
        return project;
    }

    private static string NormalizeAcademicTerm(int academicYear, string? semesterName)
    {
        if (academicYear is < 2000 or > 2100)
            throw new ArgumentOutOfRangeException(nameof(academicYear), "학년도는 2000년부터 2100년 사이여야 합니다.");

        var normalizedSemesterName = semesterName?.Trim();
        if (string.IsNullOrWhiteSpace(normalizedSemesterName))
            throw new ArgumentException("학기를 선택하세요.", nameof(semesterName));
        return normalizedSemesterName;
    }

    private static bool ProjectExists(SqliteConnection conn, string projectId, SqliteTransaction? transaction = null) =>
        conn.QueryFirstOrDefault<long>("SELECT COUNT(*) FROM Projects WHERE Id = @ProjectId",
            new { ProjectId = projectId }, transaction) != 0;

    public AppData LoadAll(string projectId = LegacyProjectId)
    {
        using var conn = Open();

        var courses = conn.Query<CourseRow>("SELECT * FROM Courses WHERE ProjectId = @ProjectId", new { ProjectId = projectId }).Select(ToCourse).ToList();
        var profs = conn.Query<ProfessorRow>("SELECT * FROM Professors WHERE ProjectId = @ProjectId", new { ProjectId = projectId }).Select(ToProf).ToList();
        var rooms = conn.Query<Room>("SELECT Id, Name, IsLab, Capacity, IsImportedFromExcel FROM Rooms WHERE ProjectId = @ProjectId", new { ProjectId = projectId }).ToList();
        var crosses = conn.Query<CrossRow>("SELECT Id, BaseIdsJson FROM ProjectCrossGroups WHERE ProjectId = @ProjectId",
            new { ProjectId = projectId }).Select(ToCross).ToList();
        var retakes = conn.Query<RetakeScenario>(@"SELECT CurrentGrade, RetakeBaseId
                                                   FROM ProjectRetakeScenarios
                                                   WHERE ProjectId = @ProjectId", new { ProjectId = projectId }).ToList();

        var schedulePolicyJson = conn.QueryFirstOrDefault<string?>(
            "SELECT SchedulePolicyJson FROM ProjectSettings WHERE ProjectId = @ProjectId",
            new { ProjectId = projectId });
        var schedulePolicy = DeserializeSchedulePolicy(schedulePolicyJson);

        return new AppData(courses, profs, rooms, crosses, retakes)
        {
            SchedulePolicy = schedulePolicy,
        };
    }

    public void SaveAll(AppData data, string projectId = LegacyProjectId)
    {
        using var conn = Open();
        if (!ProjectExists(conn, projectId))
            throw new InvalidOperationException("저장할 프로젝트를 찾을 수 없습니다.");
        using var tx = conn.BeginTransaction();
        try
        {
            SaveAll(conn, tx, data, projectId);
            tx.Commit();
        }
        catch
        {
            tx.Rollback();
            throw;
        }
    }

    /// <summary>
    /// Replaces only the project-scoped input data represented by an Excel import.
    /// Time preferences and room availability belong to those inputs, so stale rows
    /// must be removed in the same transaction as the replacement.
    /// </summary>
    public void ReplaceProjectInputFromExcel(AppData data, string projectId)
    {
        using var conn = Open();
        if (!ProjectExists(conn, projectId))
            throw new InvalidOperationException("저장할 프로젝트를 찾을 수 없습니다.");

        using var tx = conn.BeginTransaction();
        try
        {
            conn.Execute("DELETE FROM ProfessorTimePreferences WHERE ProjectId = @ProjectId; " +
                         "DELETE FROM RoomAvailability WHERE ProjectId = @ProjectId;",
                new { ProjectId = projectId }, tx);
            SaveAll(conn, tx, data, projectId);
            tx.Commit();
        }
        catch
        {
            tx.Rollback();
            throw;
        }
    }

    private static void SaveAll(SqliteConnection conn, SqliteTransaction tx, AppData data, string projectId)
    {

        conn.Execute("DELETE FROM Courses WHERE ProjectId = @ProjectId; " +
                     "DELETE FROM Professors WHERE ProjectId = @ProjectId; " +
                     "DELETE FROM Rooms WHERE ProjectId = @ProjectId;",
            new { ProjectId = projectId }, tx);

        foreach (var c in data.Courses)
            conn.Execute(@"INSERT INTO Courses
                (Id,Name,Grade,HoursPerWeek,CourseType,ProfessorId,Section,Department,ProjectId,
                 ExpectedEnrollment,FixedRoomsJson,UnavailableRoomsJson,BlockStructureJson,IsFixed,FixedSlotsJson,
                 IsSchoolFixed,SchoolFixedTargetGrade,CoteachProfsJson)
                VALUES (@Id,@Name,@Grade,@HoursPerWeek,@CourseType,@ProfessorId,@Section,@Department,@ProjectId,
                 @ExpectedEnrollment,@FixedRoomsJson,@UnavailableRoomsJson,@BlockStructureJson,@IsFixed,@FixedSlotsJson,
                 @IsSchoolFixed,@SchoolFixedTargetGrade,@CoteachProfsJson)",
                FromCourse(c, projectId), tx);

        foreach (var p in data.Professors)
            conn.Execute(@"INSERT INTO Professors
                (Id,Name,UnavailableSlotsJson,UnavailableRoomsJson,ProjectId)
                VALUES (@Id,@Name,@UnavailableSlotsJson,@UnavailableRoomsJson,@ProjectId)",
                FromProf(p, projectId), tx);

        foreach (var r in data.Rooms)
            conn.Execute("INSERT INTO Rooms (Id,Name,IsLab,Capacity,IsImportedFromExcel,ProjectId) VALUES (@Id,@Name,@IsLab,@Capacity,@IsImportedFromExcel,@ProjectId)", new { r.Id, r.Name, r.IsLab, r.Capacity, r.IsImportedFromExcel, ProjectId = projectId }, tx);

        SyncProjectCourseStructure(conn, tx, projectId, data.Courses);

        conn.Execute("DELETE FROM ProjectCrossGroups WHERE ProjectId = @ProjectId; " +
                     "DELETE FROM ProjectRetakeScenarios WHERE ProjectId = @ProjectId;",
            new { ProjectId = projectId }, tx);
        foreach (var g in data.CrossGroups)
            conn.Execute(@"INSERT INTO ProjectCrossGroups (ProjectId, Id, BaseIdsJson)
                           VALUES (@ProjectId, @Id, @BaseIdsJson)",
                new { ProjectId = projectId, g.Id, BaseIdsJson = JsonSerializer.Serialize(g.BaseIds) }, tx);

        foreach (var r in data.RetakeScenarios)
            conn.Execute(@"INSERT INTO ProjectRetakeScenarios (ProjectId, CurrentGrade, RetakeBaseId)
                           VALUES (@ProjectId, @CurrentGrade, @RetakeBaseId)",
                new { ProjectId = projectId, r.CurrentGrade, r.RetakeBaseId }, tx);

        conn.Execute(
            @"INSERT INTO ProjectSettings (ProjectId, SchedulePolicyJson)
              VALUES (@ProjectId, @SchedulePolicyJson)
              ON CONFLICT(ProjectId) DO UPDATE SET SchedulePolicyJson = excluded.SchedulePolicyJson",
            new { ProjectId = projectId, SchedulePolicyJson = JsonSerializer.Serialize(data.SchedulePolicy) },
            tx);
    }

    private static SchedulePolicy DeserializeSchedulePolicy(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
            return SchedulePolicy.Default;

        try
        {
            var policy = JsonSerializer.Deserialize<SchedulePolicy>(json);
            return policy != null && Enum.IsDefined(policy.LunchMode)
                ? policy
                : SchedulePolicy.Default;
        }
        catch (JsonException)
        {
            return SchedulePolicy.Default;
        }
    }

    private sealed class SavedTimetableRow
    {
        public string Id { get; set; } = "";
        public string Name { get; set; } = "";
        public string CreatedAt { get; set; } = "";
        public string AssignmentsJson { get; set; } = "[]";
        public string? SnapshotJson { get; set; }
        public string? LunchPeriodsJson { get; set; }
    }

    private sealed class ProjectDbRow
    {
        public string Id { get; set; } = "";
        public string Name { get; set; } = "";
        public string DepartmentId { get; set; } = "";
        public string SemesterId { get; set; } = "";
        public string DepartmentName { get; set; } = "";
        public string SemesterName { get; set; } = "";
        public int AcademicYear { get; set; }
        public string CreatedAt { get; set; } = "";

        public ProjectRecord ToRecord() => new(
            Id,
            Name,
            DepartmentName,
            SemesterName,
            DateTime.Parse(CreatedAt),
            AcademicYear);
    }

    private sealed class SavedManualCrossLinkDbRow
    {
        public string SavedTimetableId { get; set; } = "";
        public string SourceCourseId { get; set; } = "";
        public int SourceGrade { get; set; }
        public string? SourceSection { get; set; }
        public int SourceDay { get; set; }
        public int SourcePeriod { get; set; }
        public string SourceRoomId { get; set; } = "";
        public string TargetCourseId { get; set; } = "";
        public int TargetGrade { get; set; }
        public string? TargetSection { get; set; }
        public int TargetDay { get; set; }
        public int TargetPeriod { get; set; }
        public string TargetRoomId { get; set; } = "";
        public string PolicyType { get; set; } = "";
        public string? SourceAssignmentId { get; set; }
        public string? TargetAssignmentId { get; set; }
    }

    public List<SavedTimetableRecord> LoadSavedTimetables(string projectId = LegacyProjectId)
    {
        using var conn = Open();
        var crossLinks = conn.Query<SavedManualCrossLinkDbRow>(
                @"SELECT links.* FROM SavedTimetableManualCrossLinks links
                  JOIN SavedTimetables timetables ON timetables.Id = links.SavedTimetableId
                  WHERE timetables.ProjectId = @ProjectId",
                new { ProjectId = projectId })
            .GroupBy(r => r.SavedTimetableId)
            .ToDictionary(
                g => g.Key,
                g => (IReadOnlyList<SavedManualCrossLinkRow>)g
                    .Select(r => new SavedManualCrossLinkRow(
                        r.SourceCourseId,
                        r.SourceGrade,
                        r.SourceSection,
                        r.SourceDay,
                        r.SourcePeriod,
                        r.SourceRoomId,
                        r.TargetCourseId,
                        r.TargetGrade,
                        r.TargetSection,
                        r.TargetDay,
                        r.TargetPeriod,
                        r.TargetRoomId,
                        r.PolicyType,
                        r.SourceAssignmentId,
                        r.TargetAssignmentId))
                    .ToList());

        return conn.Query<SavedTimetableRow>(
                "SELECT * FROM SavedTimetables WHERE ProjectId = @ProjectId ORDER BY CreatedAt DESC",
                new { ProjectId = projectId })
            .Select(r => new SavedTimetableRecord(
                r.Id,
                r.Name,
                DateTime.Parse(r.CreatedAt),
                JsonSerializer.Deserialize<List<TimetableAssignmentRow>>(r.AssignmentsJson) ?? new(),
                crossLinks.TryGetValue(r.Id, out var links) ? links : Array.Empty<SavedManualCrossLinkRow>(),
                r.SnapshotJson,
                string.IsNullOrWhiteSpace(r.LunchPeriodsJson)
                    ? null
                    : JsonSerializer.Deserialize<Dictionary<int, int>>(r.LunchPeriodsJson)))
            .ToList();
    }

    public IReadOnlyList<ProfessorTimePreferenceRecord> LoadProfessorTimePreferences(string projectId, string professorId)
    {
        using var conn = Open();
        return conn.Query<ProfessorTimePreferenceRecord>(
            @"SELECT ProjectId, ProfessorId, Day, Period, State
              FROM ProfessorTimePreferences
              WHERE ProjectId = @ProjectId AND ProfessorId = @ProfessorId
              ORDER BY Day, Period", new { ProjectId = projectId, ProfessorId = professorId }).ToList();
    }

    public void SaveProfessorTimePreferences(string projectId, string professorId, IEnumerable<ProfessorTimePreferenceRecord> preferences)
    {
        var rows = preferences.ToList();
        if (rows.Any(row => row.ProjectId != projectId || row.ProfessorId != professorId || !ProjectInputState.IsValid(row.State)))
            throw new ArgumentException("교수 시간 선호 데이터가 올바른 프로젝트, 교수 또는 상태를 사용하지 않습니다.", nameof(preferences));

        using var conn = Open();
        using var tx = conn.BeginTransaction();
        conn.Execute("DELETE FROM ProfessorTimePreferences WHERE ProjectId = @ProjectId AND ProfessorId = @ProfessorId",
            new { ProjectId = projectId, ProfessorId = professorId }, tx);
        foreach (var row in rows)
            conn.Execute(@"INSERT INTO ProfessorTimePreferences (ProjectId, ProfessorId, Day, Period, State)
                           VALUES (@ProjectId, @ProfessorId, @Day, @Period, @State)", row, tx);
        tx.Commit();
    }

    private static void SyncProjectCourseStructure(SqliteConnection conn, SqliteTransaction tx, string projectId, IEnumerable<Course> courses)
    {
        conn.Execute(@"DELETE FROM ProjectCourseBlocks WHERE ProjectCourseSectionId IN (
                           SELECT sections.Id FROM ProjectCourseSections sections
                           JOIN ProjectCourses courses ON courses.Id = sections.ProjectCourseId
                           WHERE courses.ProjectId = @ProjectId);
                       DELETE FROM ProjectCourseSections WHERE ProjectCourseId IN (
                           SELECT Id FROM ProjectCourses WHERE ProjectId = @ProjectId);
                       DELETE FROM ProjectCourses WHERE ProjectId = @ProjectId;", new { ProjectId = projectId }, tx);

        foreach (var course in courses)
        {
            var courseId = $"{projectId}:course:{course.Id}";
            var sectionId = $"{courseId}:section:{course.Section}";
            conn.Execute(@"INSERT INTO ProjectCourses (Id, ProjectId, LegacyCourseId, Name, Grade, CourseType, Department)
                           VALUES (@Id, @ProjectId, @LegacyCourseId, @Name, @Grade, @CourseType, @Department)",
                new { Id = courseId, ProjectId = projectId, LegacyCourseId = course.Id, course.Name, course.Grade, course.CourseType, course.Department }, tx);
            conn.Execute(@"INSERT INTO ProjectCourseSections (Id, ProjectCourseId, Section, ProfessorId, HoursPerWeek, Enrollment)
                           VALUES (@Id, @ProjectCourseId, @Section, @ProfessorId, @HoursPerWeek, @Enrollment)",
                new { Id = sectionId, ProjectCourseId = courseId, course.Section, course.ProfessorId, course.HoursPerWeek, Enrollment = course.ExpectedEnrollment }, tx);
            IReadOnlyList<int> blocks = course.BlockStructure.Count == 0 && course.HoursPerWeek > 0
                ? new[] { course.HoursPerWeek }
                : course.BlockStructure;
            for (var index = 0; index < blocks.Count; index++)
                conn.Execute(@"INSERT INTO ProjectCourseBlocks (Id, ProjectCourseSectionId, BlockOrder, PeriodCount)
                               VALUES (@Id, @ProjectCourseSectionId, @BlockOrder, @PeriodCount)",
                    new { Id = $"{sectionId}:block:{index + 1}", ProjectCourseSectionId = sectionId, BlockOrder = index + 1, PeriodCount = blocks[index] }, tx);
        }
    }

    public IReadOnlyList<RoomAvailabilityRecord> LoadRoomAvailability(string projectId, string roomId)
    {
        using var conn = Open();
        return conn.Query<RoomAvailabilityRow>(
            @"SELECT ProjectId, RoomId, Day, Period, IsAvailable, UnavailableReason
              FROM RoomAvailability
              WHERE ProjectId = @ProjectId AND RoomId = @RoomId
              ORDER BY Day, Period", new { ProjectId = projectId, RoomId = roomId })
            .Select(row => new RoomAvailabilityRecord(row.ProjectId, row.RoomId, row.Day, row.Period, row.IsAvailable != 0, row.UnavailableReason))
            .ToList();
    }

    public void SaveRoomAvailability(string projectId, string roomId, IEnumerable<RoomAvailabilityRecord> availability)
    {
        var rows = availability.ToList();
        if (rows.Any(row => row.ProjectId != projectId || row.RoomId != roomId))
            throw new ArgumentException("강의실 가용시간 데이터가 올바른 프로젝트 또는 강의실을 사용하지 않습니다.", nameof(availability));

        using var conn = Open();
        using var tx = conn.BeginTransaction();
        conn.Execute("DELETE FROM RoomAvailability WHERE ProjectId = @ProjectId AND RoomId = @RoomId",
            new { ProjectId = projectId, RoomId = roomId }, tx);
        foreach (var row in rows)
            conn.Execute(@"INSERT INTO RoomAvailability (ProjectId, RoomId, Day, Period, IsAvailable, UnavailableReason)
                           VALUES (@ProjectId, @RoomId, @Day, @Period, @IsAvailable, @UnavailableReason)", row, tx);
        tx.Commit();
    }

    public void UpsertSavedTimetable(SavedTimetableRecord t, string projectId = LegacyProjectId)
    {
        using var conn = Open();
        using var tx = conn.BeginTransaction();
        var sourceCandidateId = conn.QueryFirstOrDefault<string>(
            "SELECT SourceCandidateId FROM TimetableVersions WHERE SavedTimetableId = @SavedTimetableId ORDER BY Version DESC LIMIT 1",
            new { SavedTimetableId = t.Id }, tx);
        var nextVersion = conn.QueryFirstOrDefault<long?>(
            "SELECT MAX(Version) FROM TimetableVersions WHERE SavedTimetableId = @SavedTimetableId",
            new { SavedTimetableId = t.Id }, tx) ?? 0;
        conn.Execute(
            @"INSERT OR REPLACE INTO SavedTimetables
              (Id, ProjectId, Name, CreatedAt, AssignmentsJson, SnapshotJson, LunchPeriodsJson)
              VALUES (@Id, @ProjectId, @Name, @CreatedAt, @AssignmentsJson, @SnapshotJson, @LunchPeriodsJson)",
            new
            {
                t.Id,
                ProjectId = projectId,
                t.Name,
                CreatedAt = t.CreatedAt.ToString("O"),
                AssignmentsJson = JsonSerializer.Serialize(t.Assignments),
                t.SnapshotJson,
                LunchPeriodsJson = t.LunchPeriodsByDay == null
                    ? null
                    : JsonSerializer.Serialize(t.LunchPeriodsByDay),
            },
            tx);

        conn.Execute("DELETE FROM SavedTimetableManualCrossLinks WHERE SavedTimetableId = @Id", new { t.Id }, tx);

        foreach (var link in t.ManualCrossLinks ?? Array.Empty<SavedManualCrossLinkRow>())
        {
            conn.Execute(
                @"INSERT INTO SavedTimetableManualCrossLinks
                  (Id, SavedTimetableId, SourceCourseId, SourceGrade, SourceSection, SourceDay, SourcePeriod, SourceRoomId,
                   TargetCourseId, TargetGrade, TargetSection, TargetDay, TargetPeriod, TargetRoomId, PolicyType,
                   SourceAssignmentId, TargetAssignmentId, CreatedAt)
                  VALUES
                  (@Id, @SavedTimetableId, @SourceCourseId, @SourceGrade, @SourceSection, @SourceDay, @SourcePeriod, @SourceRoomId,
                   @TargetCourseId, @TargetGrade, @TargetSection, @TargetDay, @TargetPeriod, @TargetRoomId, @PolicyType,
                   @SourceAssignmentId, @TargetAssignmentId, @CreatedAt)",
                new
                {
                    Id = Guid.NewGuid().ToString(),
                    SavedTimetableId = t.Id,
                    link.SourceCourseId,
                    link.SourceGrade,
                    link.SourceSection,
                    link.SourceDay,
                    link.SourcePeriod,
                    link.SourceRoomId,
                    link.TargetCourseId,
                    link.TargetGrade,
                    link.TargetSection,
                    link.TargetDay,
                    link.TargetPeriod,
                    link.TargetRoomId,
                    link.PolicyType,
                    link.SourceAssignmentId,
                    link.TargetAssignmentId,
                    CreatedAt = t.CreatedAt.ToString("O"),
                },
                tx);
        }

        if (!string.IsNullOrWhiteSpace(sourceCandidateId))
        {
            var versionId = Guid.NewGuid().ToString();
            conn.Execute("INSERT INTO TimetableVersions (Id, SavedTimetableId, Version, CreatedAt, SourceCandidateId) VALUES (@Id, @SavedTimetableId, @Version, @CreatedAt, @SourceCandidateId)",
                new { Id = versionId, SavedTimetableId = t.Id, Version = nextVersion + 1, CreatedAt = DateTime.UtcNow.ToString("O"), SourceCandidateId = sourceCandidateId }, tx);
            for (var index = 0; index < t.Assignments.Count; index++)
                conn.Execute("INSERT INTO TimetableVersionAssignments (TimetableVersionId, Sequence, CourseId, Day, Period, RoomId, AssignmentId) VALUES (@TimetableVersionId, @Sequence, @CourseId, @Day, @Period, @RoomId, @AssignmentId)",
                    new { TimetableVersionId = versionId, Sequence = index, t.Assignments[index].CourseId, t.Assignments[index].Day, t.Assignments[index].Period, t.Assignments[index].RoomId, AssignmentId = t.Assignments[index].AssignmentId ?? "" }, tx);
        }

        tx.Commit();
    }

    public void DeleteSavedTimetable(string id, string projectId = LegacyProjectId)
    {
        using var conn = Open();
        using var tx = conn.BeginTransaction();
        conn.Execute("DELETE FROM FinalizedTimetables WHERE ProjectId = @ProjectId AND SavedTimetableId = @Id",
            new { Id = id, ProjectId = projectId }, tx);
        conn.Execute(@"DELETE FROM SavedTimetableActivities WHERE SavedTimetableId IN (
                           SELECT Id FROM SavedTimetables WHERE Id = @Id AND ProjectId = @ProjectId)",
            new { Id = id, ProjectId = projectId }, tx);
        conn.Execute(@"DELETE FROM SavedTimetableManualCrossLinks WHERE SavedTimetableId IN (
                           SELECT Id FROM SavedTimetables WHERE Id = @Id AND ProjectId = @ProjectId)",
            new { Id = id, ProjectId = projectId }, tx);
        conn.Execute("DELETE FROM SavedTimetables WHERE Id = @Id AND ProjectId = @ProjectId",
            new { Id = id, ProjectId = projectId }, tx);
        tx.Commit();
    }

    public string? LoadFinalizedTimetableId(string projectId)
    {
        using var conn = Open();
        return conn.QueryFirstOrDefault<string>(
            "SELECT SavedTimetableId FROM FinalizedTimetables WHERE ProjectId = @ProjectId",
            new { ProjectId = projectId });
    }

    public void FinalizeSavedTimetable(string projectId, string savedTimetableId)
    {
        using var conn = Open();
        using var tx = conn.BeginTransaction();
        var exists = conn.QueryFirstOrDefault<long>(
            "SELECT COUNT(*) FROM SavedTimetables WHERE Id = @Id AND ProjectId = @ProjectId",
            new { Id = savedTimetableId, ProjectId = projectId }, tx);
        if (exists != 1)
            throw new InvalidOperationException("현재 프로젝트의 저장 시간표만 확정할 수 있습니다.");

        var finalizedTimetableId = conn.QueryFirstOrDefault<string>(
            "SELECT SavedTimetableId FROM FinalizedTimetables WHERE ProjectId = @ProjectId",
            new { ProjectId = projectId }, tx);
        if (string.Equals(finalizedTimetableId, savedTimetableId, StringComparison.Ordinal))
        {
            tx.Commit();
            return;
        }
        if (!string.IsNullOrWhiteSpace(finalizedTimetableId))
            throw new InvalidOperationException("이 프로젝트에는 이미 확정된 시간표가 있습니다.");

        conn.Execute(@"INSERT INTO FinalizedTimetables (ProjectId, SavedTimetableId, FinalizedAt)
                       VALUES (@ProjectId, @SavedTimetableId, @FinalizedAt)",
            new { ProjectId = projectId, SavedTimetableId = savedTimetableId, FinalizedAt = DateTime.UtcNow.ToString("O") }, tx);
        tx.Commit();
    }

    public void UnfinalizeSavedTimetable(string projectId, string savedTimetableId)
    {
        using var conn = Open();
        conn.Execute(
            "DELETE FROM FinalizedTimetables WHERE ProjectId = @ProjectId AND SavedTimetableId = @SavedTimetableId",
            new { ProjectId = projectId, SavedTimetableId = savedTimetableId });
    }

    public IReadOnlyList<SavedTimetableActivityRecord> LoadSavedTimetableActivities(string savedTimetableId)
    {
        using var conn = Open();
        return conn.Query<SavedTimetableActivityRow>(
                @"SELECT * FROM SavedTimetableActivities
                  WHERE SavedTimetableId = @SavedTimetableId
                  ORDER BY CreatedAt DESC",
                new { SavedTimetableId = savedTimetableId })
            .Select(row => new SavedTimetableActivityRecord(
                row.Id,
                row.SavedTimetableId,
                DateTime.Parse(row.CreatedAt),
                row.Category,
                row.Description,
                row.RouteKey))
            .ToList();
    }

    public void AddSavedTimetableActivity(SavedTimetableActivityRecord activity)
    {
        using var conn = Open();
        conn.Execute(
            @"INSERT INTO SavedTimetableActivities
              (Id, SavedTimetableId, CreatedAt, Category, Description, RouteKey)
              VALUES
              (@Id, @SavedTimetableId, @CreatedAt, @Category, @Description, @RouteKey)",
            new
            {
                activity.Id,
                activity.SavedTimetableId,
                CreatedAt = activity.CreatedAt.ToString("O"),
                activity.Category,
                activity.Description,
                activity.RouteKey,
            });
    }

    public void CreateSchedulingRun(SchedulingRunRecord run)
    {
        using var conn = Open();
        conn.Execute(@"INSERT INTO SchedulingRuns
            (Id, ProjectId, CreatedAt, CompletedAt, Status, CandidateCount, TimeLimitSeconds,
             DiversityLevel, RandomSeed, ExistingTimetableRetentionRate, PreferenceWeight,
             SnapshotJson, SelectedCandidateId, SavedTimetableId)
            VALUES (@Id, @ProjectId, @CreatedAt, @CompletedAt, @Status, @CandidateCount,
             @TimeLimitSeconds, @DiversityLevel, @RandomSeed, @ExistingTimetableRetentionRate,
             @PreferenceWeight, @SnapshotJson, @SelectedCandidateId, @SavedTimetableId)",
            new
            {
                run.Id, run.ProjectId, CreatedAt = run.CreatedAt.ToString("O"),
                CompletedAt = run.CompletedAt?.ToString("O"), run.Status, run.CandidateCount,
                run.TimeLimitSeconds, run.DiversityLevel, run.RandomSeed,
                run.ExistingTimetableRetentionRate, run.PreferenceWeight, run.SnapshotJson,
                run.SelectedCandidateId, run.SavedTimetableId,
            });
    }

    public void AddSchedulingRunLog(SchedulingRunLogRecord log)
    {
        using var conn = Open();
        conn.Execute(@"INSERT OR IGNORE INTO SchedulingRunLogs
            (Id, RunId, CreatedAt, Level, Message, Sequence)
            VALUES (@Id, @RunId, @CreatedAt, @Level, @Message, @Sequence)",
            new { log.Id, log.RunId, CreatedAt = log.CreatedAt.ToString("O"), log.Level, log.Message, log.Sequence });
    }

    public void CompleteSchedulingRun(
        string runId,
        string status,
        IEnumerable<SchedulingCandidateRecord> candidates,
        IEnumerable<SchedulingCandidateAssignmentRecord> assignments)
    {
        using var conn = Open();
        using var tx = conn.BeginTransaction();
        conn.Execute("DELETE FROM SchedulingCandidateAssignments WHERE CandidateId IN (SELECT Id FROM SchedulingCandidates WHERE RunId = @RunId)", new { RunId = runId }, tx);
        conn.Execute("DELETE FROM SchedulingCandidates WHERE RunId = @RunId", new { RunId = runId }, tx);
        foreach (var candidate in candidates)
            conn.Execute(@"INSERT INTO SchedulingCandidates
                (Id, RunId, Rank, TotalScore, Sc01, Sc02, Sc03, Sc04, LunchPeriodsJson)
                VALUES (@Id, @RunId, @Rank, @TotalScore, @Sc01, @Sc02, @Sc03, @Sc04, @LunchPeriodsJson)", candidate, tx);
        foreach (var assignment in assignments)
            conn.Execute(@"INSERT INTO SchedulingCandidateAssignments
                (CandidateId, Sequence, CourseId, Day, Period, RoomId, AssignmentId)
                VALUES (@CandidateId, @Sequence, @CourseId, @Day, @Period, @RoomId, @AssignmentId)", assignment, tx);
        conn.Execute("UPDATE SchedulingRuns SET Status = @Status, CompletedAt = @CompletedAt WHERE Id = @RunId",
            new { RunId = runId, Status = status, CompletedAt = DateTime.UtcNow.ToString("O") }, tx);
        tx.Commit();
    }

    public SchedulingRunBundle? LoadLatestSchedulingRun(string projectId)
    {
        using var conn = Open();
        var row = conn.QueryFirstOrDefault<dynamic>(@"SELECT * FROM SchedulingRuns
            WHERE ProjectId = @ProjectId
            ORDER BY CASE WHEN Status = 'COMPLETED' THEN 0 ELSE 1 END,
                     COALESCE(CompletedAt, CreatedAt) DESC LIMIT 1", new { ProjectId = projectId });
        if (row is null) return null;
        var run = MapSchedulingRun(row);
        var logs = conn.Query<dynamic>("SELECT * FROM SchedulingRunLogs WHERE RunId = @RunId ORDER BY Sequence", new { RunId = run.Id })
            .Select(r => new SchedulingRunLogRecord((string)r.Id, (string)r.RunId, DateTime.Parse((string)r.CreatedAt), (string)r.Level, (string)r.Message, (int)(long)r.Sequence)).ToList();
        var candidates = conn.Query<dynamic>("SELECT * FROM SchedulingCandidates WHERE RunId = @RunId ORDER BY Rank", new { RunId = run.Id })
            .Select(r => new SchedulingCandidateRecord((string)r.Id, (string)r.RunId, (int)(long)r.Rank,
                (double)r.TotalScore, (double)r.Sc01, (double)r.Sc02, (double)r.Sc03, (double)r.Sc04, (string)r.LunchPeriodsJson)).ToList();
        var assignments = conn.Query<dynamic>(@"SELECT a.* FROM SchedulingCandidateAssignments a
            JOIN SchedulingCandidates c ON c.Id = a.CandidateId WHERE c.RunId = @RunId
            ORDER BY c.Rank, a.Sequence", new { RunId = run.Id })
            .Select(r => new SchedulingCandidateAssignmentRecord((string)r.CandidateId, (int)(long)r.Sequence,
                (string)r.CourseId, (int)(long)r.Day, (int)(long)r.Period, (string)r.RoomId, (string)r.AssignmentId)).ToList();
        return new SchedulingRunBundle(run, logs, candidates, assignments);
    }

    public SchedulingRunBundle? LoadSchedulingRun(string projectId, string runId)
    {
        using var conn = Open();
        var row = conn.QueryFirstOrDefault<dynamic>(@"SELECT * FROM SchedulingRuns
            WHERE Id = @RunId AND ProjectId = @ProjectId", new { RunId = runId, ProjectId = projectId });
        if (row is null) return null;
        var run = MapSchedulingRun(row);
        var logs = conn.Query<dynamic>("SELECT * FROM SchedulingRunLogs WHERE RunId = @RunId ORDER BY Sequence", new { RunId = run.Id })
            .Select(r => new SchedulingRunLogRecord((string)r.Id, (string)r.RunId, DateTime.Parse((string)r.CreatedAt), (string)r.Level, (string)r.Message, (int)(long)r.Sequence)).ToList();
        var candidates = conn.Query<dynamic>("SELECT * FROM SchedulingCandidates WHERE RunId = @RunId ORDER BY Rank", new { RunId = run.Id })
            .Select(r => new SchedulingCandidateRecord((string)r.Id, (string)r.RunId, (int)(long)r.Rank,
                (double)r.TotalScore, (double)r.Sc01, (double)r.Sc02, (double)r.Sc03, (double)r.Sc04, (string)r.LunchPeriodsJson)).ToList();
        var assignments = conn.Query<dynamic>(@"SELECT a.* FROM SchedulingCandidateAssignments a
            JOIN SchedulingCandidates c ON c.Id = a.CandidateId WHERE c.RunId = @RunId
            ORDER BY c.Rank, a.Sequence", new { RunId = run.Id })
            .Select(r => new SchedulingCandidateAssignmentRecord((string)r.CandidateId, (int)(long)r.Sequence,
                (string)r.CourseId, (int)(long)r.Day, (int)(long)r.Period, (string)r.RoomId, (string)r.AssignmentId)).ToList();
        return new SchedulingRunBundle(run, logs, candidates, assignments);
    }

    public SavedTimetableRecord PromoteSchedulingCandidate(string projectId, string runId, string candidateId, string name)
    {
        using var conn = Open();
        using var tx = conn.BeginTransaction();
        var run = conn.QueryFirstOrDefault<dynamic>("SELECT * FROM SchedulingRuns WHERE Id = @RunId AND ProjectId = @ProjectId", new { RunId = runId, ProjectId = projectId }, tx)
            ?? throw new InvalidOperationException("자동 편성 실행 기록을 찾을 수 없습니다.");
        if (!string.IsNullOrWhiteSpace((string?)run.SavedTimetableId))
        {
            tx.Rollback();
            return LoadSavedTimetables(projectId).First(t => t.Id == (string)run.SavedTimetableId);
        }
        var candidate = conn.QueryFirstOrDefault<dynamic>("SELECT * FROM SchedulingCandidates WHERE Id = @CandidateId AND RunId = @RunId", new { CandidateId = candidateId, RunId = runId }, tx)
            ?? throw new InvalidOperationException("선택한 후보를 찾을 수 없습니다.");
        var rows = conn.Query<dynamic>("SELECT * FROM SchedulingCandidateAssignments WHERE CandidateId = @CandidateId ORDER BY Sequence", new { CandidateId = candidateId }, tx)
            .Select(r => new TimetableAssignmentRow((string)r.CourseId, (int)(long)r.Day, (int)(long)r.Period, (string)r.RoomId, (string)r.AssignmentId)).ToList();
        var timetableId = Guid.NewGuid().ToString();
        var versionId = Guid.NewGuid().ToString();
        var createdAt = DateTime.Now;
        conn.Execute(@"INSERT INTO SavedTimetables
            (Id, ProjectId, Name, CreatedAt, AssignmentsJson, SnapshotJson, LunchPeriodsJson)
            VALUES (@Id, @ProjectId, @Name, @CreatedAt, @AssignmentsJson, @SnapshotJson, @LunchPeriodsJson)",
            new { Id = timetableId, ProjectId = projectId, Name = name.Trim(), CreatedAt = createdAt.ToString("O"), AssignmentsJson = JsonSerializer.Serialize(rows), SnapshotJson = (string)run.SnapshotJson, LunchPeriodsJson = (string)candidate.LunchPeriodsJson }, tx);
        conn.Execute(@"INSERT INTO TimetableVersions (Id, SavedTimetableId, Version, CreatedAt, SourceCandidateId)
            VALUES (@Id, @SavedTimetableId, 1, @CreatedAt, @SourceCandidateId)",
            new { Id = versionId, SavedTimetableId = timetableId, CreatedAt = createdAt.ToString("O"), SourceCandidateId = candidateId }, tx);
        for (var index = 0; index < rows.Count; index++)
            conn.Execute(@"INSERT INTO TimetableVersionAssignments
                (TimetableVersionId, Sequence, CourseId, Day, Period, RoomId, AssignmentId)
                VALUES (@TimetableVersionId, @Sequence, @CourseId, @Day, @Period, @RoomId, @AssignmentId)",
                new { TimetableVersionId = versionId, Sequence = index, rows[index].CourseId, rows[index].Day, rows[index].Period, rows[index].RoomId, AssignmentId = rows[index].AssignmentId ?? "" }, tx);
        conn.Execute("UPDATE SchedulingRuns SET SelectedCandidateId = @CandidateId, SavedTimetableId = @TimetableId WHERE Id = @RunId",
            new { CandidateId = candidateId, TimetableId = timetableId, RunId = runId }, tx);
        tx.Commit();
        return new SavedTimetableRecord(timetableId, name.Trim(), createdAt, rows, new List<SavedManualCrossLinkRow>(), (string)run.SnapshotJson,
            JsonSerializer.Deserialize<Dictionary<int, int>>((string)candidate.LunchPeriodsJson));
    }

    public IReadOnlyList<TimetableVersionRecord> LoadTimetableVersions(string savedTimetableId)
    {
        using var conn = Open();
        return conn.Query<dynamic>("SELECT * FROM TimetableVersions WHERE SavedTimetableId = @SavedTimetableId ORDER BY Version", new { SavedTimetableId = savedTimetableId })
            .Select(r => new TimetableVersionRecord((string)r.Id, (string)r.SavedTimetableId, (int)(long)r.Version, DateTime.Parse((string)r.CreatedAt), (string)r.SourceCandidateId)).ToList();
    }


    private static SchedulingRunRecord MapSchedulingRun(dynamic row) => new(
        (string)row.Id, (string)row.ProjectId, DateTime.Parse((string)row.CreatedAt),
        string.IsNullOrWhiteSpace((string?)row.CompletedAt) ? null : DateTime.Parse((string)row.CompletedAt),
        (string)row.Status, (int)(long)row.CandidateCount, (int)(long)row.TimeLimitSeconds,
        (int)(long)row.DiversityLevel, (int)(long)row.RandomSeed,
        (double)row.ExistingTimetableRetentionRate, (double)row.PreferenceWeight,
        (string)row.SnapshotJson, (string?)row.SelectedCandidateId, (string?)row.SavedTimetableId);

    private SqliteConnection Open()
    {
        var conn = new SqliteConnection(_connStr);
        conn.Open();
        return conn;
    }

    // --- row DTOs ---

    private sealed class CourseRow
    {
        public string Id { get; set; } = "";
        public string Name { get; set; } = "";
        public int Grade { get; set; }
        public int HoursPerWeek { get; set; }
        public string CourseType { get; set; } = "";
        public string ProfessorId { get; set; } = "";
        public int? ExpectedEnrollment { get; set; }
        public int Section { get; set; }
        public string Department { get; set; } = "";
        public string FixedRoomsJson { get; set; } = "[]";
        public string UnavailableRoomsJson { get; set; } = "[]";
        public string BlockStructureJson { get; set; } = "[]";
        public long IsFixed { get; set; }
        public string FixedSlotsJson { get; set; } = "[]";
        public long IsSchoolFixed { get; set; }
        public int SchoolFixedTargetGrade { get; set; }
        public string CoteachProfsJson { get; set; } = "[]";
    }

    private sealed class SavedTimetableActivityRow
    {
        public string Id { get; set; } = "";
        public string SavedTimetableId { get; set; } = "";
        public string CreatedAt { get; set; } = "";
        public string Category { get; set; } = "";
        public string Description { get; set; } = "";
        public string? RouteKey { get; set; }
    }

    private sealed class RoomAvailabilityRow
    {
        public string ProjectId { get; set; } = "";
        public string RoomId { get; set; } = "";
        public long Day { get; set; }
        public long Period { get; set; }
        public long IsAvailable { get; set; }
        public string? UnavailableReason { get; set; }
    }

    private sealed class ProfessorRow
    {
        public string Id { get; set; } = "";
        public string Name { get; set; } = "";
        public string UnavailableSlotsJson { get; set; } = "[]";
        public string UnavailableRoomsJson { get; set; } = "[]";
    }

    private sealed class CrossRow
    {
        public string Id { get; set; } = "";
        public string BaseIdsJson { get; set; } = "[]";
    }

    private static Course ToCourse(CourseRow r) => new()
    {
        Id = r.Id,
        Name = r.Name,
        Grade = r.Grade,
        HoursPerWeek = r.HoursPerWeek,
        CourseType = r.CourseType,
        ProfessorId = r.ProfessorId,
        ExpectedEnrollment = r.ExpectedEnrollment,
        Section = r.Section,
        Department = r.Department,
        FixedRooms = JsonSerializer.Deserialize<List<string>>(r.FixedRoomsJson) ?? new(),
        UnavailableRooms = JsonSerializer.Deserialize<List<string>>(r.UnavailableRoomsJson) ?? new(),
        BlockStructure = JsonSerializer.Deserialize<List<int>>(r.BlockStructureJson) ?? new(),
        IsFixed = r.IsFixed != 0,
        FixedSlots = JsonSerializer.Deserialize<List<TimeSlot>>(r.FixedSlotsJson) ?? new(),
        IsSchoolFixed = r.IsSchoolFixed != 0,
        SchoolFixedTargetGrade = r.SchoolFixedTargetGrade,
        CoteachProfs = JsonSerializer.Deserialize<List<string>>(r.CoteachProfsJson) ?? new(),
    };

    private static object FromCourse(Course c, string projectId) => new
    {
        ProjectId = projectId,
        c.Id, c.Name, c.Grade, c.HoursPerWeek, c.CourseType, c.ProfessorId,
        c.Section, c.Department, c.ExpectedEnrollment,
        FixedRoomsJson = JsonSerializer.Serialize(c.FixedRooms),
        UnavailableRoomsJson = JsonSerializer.Serialize(c.UnavailableRooms),
        BlockStructureJson = JsonSerializer.Serialize(c.BlockStructure),
        IsFixed = c.IsFixed ? 1 : 0,
        FixedSlotsJson = JsonSerializer.Serialize(c.FixedSlots),
        IsSchoolFixed = c.IsSchoolFixed ? 1 : 0,
        c.SchoolFixedTargetGrade,
        CoteachProfsJson = JsonSerializer.Serialize(c.CoteachProfs),
    };

    private static Professor ToProf(ProfessorRow r) => new()
    {
        Id = r.Id,
        Name = r.Name,
        UnavailableSlots = JsonSerializer.Deserialize<List<TimeSlot>>(r.UnavailableSlotsJson) ?? new(),
        UnavailableRooms = new(),
    };

    private static object FromProf(Professor p, string projectId) => new
    {
        ProjectId = projectId,
        p.Id, p.Name,
        UnavailableSlotsJson = JsonSerializer.Serialize(p.UnavailableSlots),
        UnavailableRoomsJson = "[]",
    };

    private static CrossGroup ToCross(CrossRow r) => new()
    {
        Id = r.Id,
        BaseIds = JsonSerializer.Deserialize<List<string>>(r.BaseIdsJson) ?? new(),
    };
}
