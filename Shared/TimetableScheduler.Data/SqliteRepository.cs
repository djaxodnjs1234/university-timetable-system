using System.Text.Json;
using System.Security.Cryptography;
using System.Text;
using Dapper;
using Microsoft.Data.Sqlite;
using TimetableScheduler.Domain;

namespace TimetableScheduler.Data;

public sealed record SchoolOnboardingRecord(bool IsCompleted, string SchoolName, string ContactPersonName = "");
public sealed record ProjectBackupInfo(string Id, string Name);

public sealed class SqliteRepository
{
    private const int ProjectMigrationVersion = 1;
    private const int ProjectInputNormalizationVersion = 2;
    private const int SchedulingRunPersistenceVersion = 4;
    private const int LoginSchemaCleanupVersion = 5;
    private const int ProjectScopedStorageVersion = 6;
    private const int ProjectAcademicTermVersion = 7;
    private const int LegacyProjectDisplayNameVersion = 8;
    private const int ObsoleteInputTableRemovalVersion = 9;
    private const int RelationalSchemaVersion = 10;
    private const int UnifiedSchemaVersion = 11;
    // Checksums hash LF-normalized SQL so they do not depend on the checkout's line endings.
    // CRLF variants are still accepted for databases migrated by CRLF-checkout builds.
    private static readonly string UnifiedSchemaChecksum = SchemaChecksum(SqliteSchema.UnifiedSchemaV11);
    private static readonly string LegacyCrlfUnifiedSchemaChecksum = SchemaChecksum(SqliteSchema.UnifiedSchemaV11, "\r\n");
    private const int SavedTimetableActivityCategoriesVersion = 12;
    private static readonly string SavedTimetableActivityCategoriesChecksum = SchemaChecksum(SqliteSchema.SavedTimetableActivityCategoriesV12);
    private static readonly string LegacyCrlfSavedTimetableActivityCategoriesChecksum = SchemaChecksum(SqliteSchema.SavedTimetableActivityCategoriesV12, "\r\n");
    private const int TimetableAssignmentSlotsVersion = 13;
    private static readonly string TimetableAssignmentSlotsChecksum = SchemaChecksum(SqliteSchema.TimetableAssignmentSlotsV13);
    private static readonly string LegacyCrlfTimetableAssignmentSlotsChecksum = SchemaChecksum(SqliteSchema.TimetableAssignmentSlotsV13, "\r\n");
    private const int SchoolOnboardingSettingsVersion = 14;
    private const int SchoolContactSettingsVersion = 15;
    private const int ProfessorTimeStatesVersion = 16;
    private const int ProfessorActiveStatusVersion = 17;
    private const int CourseUnavailableRoomRuleVersion = 18;
    private const int RoomAvailabilityVersion = 19;
    private const int SnapshotSchemaVersion = 1;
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

    public void ExportProjectTo(string destPath, string projectId)
    {
        if (Path.GetFullPath(destPath).Equals(Path.GetFullPath(DbPath), StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("작업 중인 DB를 백업 파일로 덮어쓸 수 없습니다.", nameof(destPath));

        using var source = Open();
        if (!ProjectExists(source, projectId))
            throw new InvalidOperationException("내보낼 프로젝트를 찾을 수 없습니다.");

        var tempPath = Path.Combine(Path.GetTempPath(), $"timetable-project-{Guid.NewGuid():N}.db");
        try
        {
            using (var backup = new SqliteConnection(new SqliteConnectionStringBuilder
                   { DataSource = tempPath, Pooling = false }.ToString()))
            {
                backup.Open();
                source.BackupDatabase(backup);
                backup.Execute("PRAGMA foreign_keys = ON");
                using var tx = backup.BeginTransaction();
                backup.Execute("UPDATE AppSettings SET LastActiveProjectId = @ProjectId WHERE Id = 1",
                    new { ProjectId = projectId }, tx);
                backup.Execute(@"DELETE FROM FinalizedTimetables WHERE ProjectId <> @ProjectId;
                                 DELETE FROM SavedTimetables WHERE ProjectId <> @ProjectId;
                                 DELETE FROM SchedulingRuns WHERE ProjectId <> @ProjectId;
                                 DELETE FROM Projects WHERE Id <> @ProjectId;
                                 DELETE FROM Departments WHERE Id NOT IN (SELECT DepartmentId FROM Projects);
                                 DELETE FROM Semesters WHERE Id NOT IN (SELECT SemesterId FROM Projects);
                                 DELETE FROM MigrationBackups;",
                    new { ProjectId = projectId }, tx);
                tx.Commit();

                if (backup.QueryFirst<string>("PRAGMA integrity_check") != "ok"
                    || backup.Query("PRAGMA foreign_key_check").Any())
                    throw new InvalidOperationException("백업 파일의 데이터 검증에 실패했습니다.");
            }

            File.Copy(tempPath, destPath, overwrite: true);
        }
        finally
        {
            if (File.Exists(tempPath))
                File.Delete(tempPath);
        }
    }

    public ProjectBackupInfo InspectProjectBackup(string sourcePath)
    {
        if (Path.GetFullPath(sourcePath).Equals(Path.GetFullPath(DbPath), StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("작업 중인 DB 파일은 복원 파일로 선택할 수 없습니다.");
        if (!File.Exists(sourcePath))
            throw new FileNotFoundException("백업 파일을 찾을 수 없습니다.", sourcePath);

        using var backup = new SqliteConnection(new SqliteConnectionStringBuilder
        {
            DataSource = sourcePath,
            Mode = SqliteOpenMode.ReadOnly,
            Pooling = false,
        }.ToString());
        backup.Open();
        if (!TableExists(backup, "Projects") || !TableExists(backup, "SchemaMigrations"))
            throw new InvalidOperationException("이 앱에서 만든 프로젝트 백업 파일이 아닙니다.");

        var versions = backup.Query<int>("SELECT Version FROM SchemaMigrations WHERE Version BETWEEN 11 AND 15").ToHashSet();
        if (Enumerable.Range(11, 5).Any(version => !versions.Contains(version)))
            throw new InvalidOperationException("현재 앱과 호환되지 않는 백업 파일입니다.");
        if (backup.QueryFirst<string>("PRAGMA integrity_check") != "ok"
            || backup.Query("PRAGMA foreign_key_check").Any())
            throw new InvalidOperationException("백업 파일의 데이터 검증에 실패했습니다.");

        var projects = backup.Query<ProjectBackupInfo>("SELECT Id, Name FROM Projects").ToList();
        if (projects.Count != 1)
            throw new InvalidOperationException("프로젝트 하나만 담긴 백업 파일을 선택하세요.");
        return projects[0];
    }

    public ProjectBackupInfo RestoreProjectFrom(string sourcePath)
    {
        var project = InspectProjectBackup(sourcePath);
        using var conn = Open();
        conn.Execute("ATTACH DATABASE @Path AS project_backup", new { Path = sourcePath });
        try
        {
            using var tx = conn.BeginTransaction();
            conn.Execute("PRAGMA defer_foreign_keys = ON", transaction: tx);
            if (conn.QueryFirst<long>("SELECT COUNT(*) FROM project_backup.Projects", transaction: tx) != 1
                || conn.QueryFirst<long>("SELECT COUNT(*) FROM project_backup.Projects WHERE Id = @Id",
                    new { project.Id }, tx) != 1)
                throw new InvalidOperationException("복원할 프로젝트를 백업 파일에서 찾을 수 없습니다.");

            var duplicateName = conn.QueryFirstOrDefault<string>(@"SELECT Id FROM Projects
                WHERE NameKey = (SELECT NameKey FROM project_backup.Projects WHERE Id = @Id) AND Id <> @Id",
                new { project.Id }, tx);
            if (duplicateName != null)
                throw new InvalidOperationException("같은 이름의 다른 프로젝트가 있습니다. 기존 프로젝트의 이름을 바꾼 뒤 다시 복원하세요.");

            if (ProjectExists(conn, project.Id, tx))
            {
                conn.Execute(@"DELETE FROM FinalizedTimetables WHERE ProjectId = @Id;
                               DELETE FROM SavedTimetables WHERE ProjectId = @Id;
                               DELETE FROM SchedulingRuns WHERE ProjectId = @Id;
                               DELETE FROM ProjectCourseSectionProfessors WHERE ProjectId = @Id;
                               DELETE FROM ProjectCourseSectionRooms WHERE ProjectId = @Id;
                               DELETE FROM Projects WHERE Id = @Id;", new { project.Id }, tx);
            }

            conn.Execute(@"INSERT OR IGNORE INTO main.Departments
                           SELECT d.* FROM project_backup.Departments d
                           JOIN project_backup.Projects p ON p.DepartmentId = d.Id WHERE p.Id = @Id;
                           INSERT OR IGNORE INTO main.Semesters
                           SELECT s.* FROM project_backup.Semesters s
                           JOIN project_backup.Projects p ON p.SemesterId = s.Id WHERE p.Id = @Id;
                           INSERT INTO main.Projects SELECT * FROM project_backup.Projects WHERE Id = @Id;",
                new { project.Id }, tx);

            foreach (var (table, filter) in new (string Table, string Filter)[]
            {
                ("Professors", "ProjectId = @Id"),
                ("Rooms", "ProjectId = @Id"),
                ("ProjectCourses", "ProjectId = @Id"),
                ("ProjectCourseSections", "ProjectId = @Id"),
                ("ProjectCourseBlocks", "ProjectId = @Id"),
                ("ProjectCourseSectionProfessors", "ProjectId = @Id"),
                ("ProjectCourseSectionRooms", "ProjectId = @Id"),
                ("ProjectCourseSectionFixedSlots", "ProjectId = @Id"),
                ("ProfessorTimePreferences", "ProjectId = @Id"),
                ("ProjectCrossGroups", "ProjectId = @Id"),
                ("ProjectCrossGroupMembers", "ProjectId = @Id"),
                ("ProjectRetakeScenarios", "ProjectId = @Id"),
                ("ProjectSettings", "ProjectId = @Id"),
                ("SchedulingRuns", "ProjectId = @Id"),
                ("SchedulingRunLogs", "RunId IN (SELECT Id FROM project_backup.SchedulingRuns WHERE ProjectId = @Id)"),
                ("SchedulingCandidates", "ProjectId = @Id"),
                ("SchedulingCandidateScores", "CandidateId IN (SELECT Id FROM project_backup.SchedulingCandidates WHERE ProjectId = @Id)"),
                ("SchedulingCandidateAssignments", "ProjectId = @Id"),
                ("SavedTimetables", "ProjectId = @Id"),
                ("TimetableVersions", "ProjectId = @Id"),
                ("TimetableVersionAssignments", "ProjectId = @Id"),
                ("TimetableVersionAssignmentSlots", "ProjectId = @Id"),
                ("TimetableVersionCrossLinks", "TimetableVersionId IN (SELECT Id FROM project_backup.TimetableVersions WHERE ProjectId = @Id)"),
                ("SavedTimetableActivities", "SavedTimetableId IN (SELECT Id FROM project_backup.SavedTimetables WHERE ProjectId = @Id)"),
                ("FinalizedTimetables", "ProjectId = @Id"),
            })
                conn.Execute(table == "Rooms" && !conn.Query<dynamic>("PRAGMA project_backup.table_info(Rooms)")
                        .Any(column => string.Equals((string)column.name, "UnavailableSlotsJson", StringComparison.OrdinalIgnoreCase))
                        ? $@"INSERT INTO main.Rooms
                              (ProjectId,RoomId,Name,IsLab,Capacity,IsImportedFromExcel,UpdatedAt,DeletedAt)
                              SELECT ProjectId,RoomId,Name,IsLab,Capacity,IsImportedFromExcel,UpdatedAt,DeletedAt
                              FROM project_backup.Rooms WHERE {filter}"
                        : table == "ProjectCourseSections" && !conn.Query<dynamic>("PRAGMA project_backup.table_info(ProjectCourseSections)")
                        .Any(column => string.Equals((string)column.name, "UnavailableRoomRule", StringComparison.OrdinalIgnoreCase))
                        ? $@"INSERT INTO main.ProjectCourseSections
                              (ProjectId,CourseSectionId,ProjectCourseId,Section,HoursPerWeek,Enrollment,IsFixed,IsSchoolFixed,SchoolFixedTargetGrade,UpdatedAt,DeletedAt)
                              SELECT ProjectId,CourseSectionId,ProjectCourseId,Section,HoursPerWeek,Enrollment,IsFixed,IsSchoolFixed,SchoolFixedTargetGrade,UpdatedAt,DeletedAt
                              FROM project_backup.ProjectCourseSections WHERE {filter}"
                        : table == "Professors" && !conn.Query<dynamic>("PRAGMA project_backup.table_info(Professors)")
                        .Any(column => string.Equals((string)column.name, "IsActive", StringComparison.OrdinalIgnoreCase))
                        ? $@"INSERT INTO main.Professors (ProjectId,ProfessorId,Name,UpdatedAt,DeletedAt,IsActive)
                              SELECT ProjectId,ProfessorId,Name,UpdatedAt,DeletedAt,1
                              FROM project_backup.Professors WHERE {filter}"
                        : table == "ProfessorTimePreferences"
                        ? $@"INSERT INTO main.ProfessorTimePreferences (ProjectId,ProfessorId,Day,Period,State)
                              SELECT ProjectId,ProfessorId,Day,Period,
                                     CASE WHEN State='UNAVAILABLE' THEN 'UNAVAILABLE' ELSE 'AVAILABLE' END
                              FROM project_backup.ProfessorTimePreferences WHERE {filter}"
                        : $"INSERT INTO main.{table} SELECT * FROM project_backup.{table} WHERE {filter}",
                    new { project.Id }, tx);

            if (conn.Query("PRAGMA foreign_key_check", transaction: tx).Any())
                throw new InvalidOperationException("복원된 프로젝트의 데이터 검증에 실패했습니다.");
            tx.Commit();
        }
        finally
        {
            conn.Execute("DETACH DATABASE project_backup");
        }
        return project;
    }

    public void ReplaceWith(string sourcePath)
    {
        SqliteConnection.ClearAllPools();
        File.Copy(sourcePath, DbPath, overwrite: true);
        EnsureCreated();
    }

    public void EnsureCreated()
    {
        if (IsUnifiedSchemaApplied())
        {
            var requiresActivityCategoryMigration = NeedsMigration(SavedTimetableActivityCategoriesVersion);
            var requiresAssignmentSlotsMigration = NeedsMigration(TimetableAssignmentSlotsVersion);
            var requiresSchoolOnboardingSettingsMigration = NeedsMigration(SchoolOnboardingSettingsVersion);
            var requiresSchoolContactSettingsMigration = NeedsMigration(SchoolContactSettingsVersion);
            var requiresProfessorTimeStatesMigration = NeedsMigration(ProfessorTimeStatesVersion);
            var requiresProfessorActiveStatusMigration = NeedsMigration(ProfessorActiveStatusVersion);
            var requiresCourseUnavailableRoomRuleMigration = NeedsMigration(CourseUnavailableRoomRuleVersion);
            var requiresRoomAvailabilityMigration = NeedsMigration(RoomAvailabilityVersion);
            if (requiresActivityCategoryMigration || requiresAssignmentSlotsMigration || requiresSchoolOnboardingSettingsMigration || requiresSchoolContactSettingsMigration || requiresProfessorTimeStatesMigration || requiresProfessorActiveStatusMigration || requiresCourseUnavailableRoomRuleMigration || requiresRoomAvailabilityMigration)
                LastMigrationBackupPath = CreatePreMigrationBackup();
            using var current = Open();
            current.Execute("PRAGMA journal_mode = WAL");
            ValidateUnifiedSchema(current);
            if (requiresActivityCategoryMigration)
                MigrateSavedTimetableActivityCategories(current);
            if (requiresAssignmentSlotsMigration)
                MigrateTimetableAssignmentSlots(current);
            if (requiresSchoolOnboardingSettingsMigration)
                MigrateSchoolOnboardingSettings(current);
            if (requiresSchoolContactSettingsMigration)
                MigrateSchoolContactSettings(current);
            if (requiresProfessorTimeStatesMigration)
                MigrateProfessorTimeStates(current);
            if (requiresProfessorActiveStatusMigration)
                MigrateProfessorActiveStatus(current);
            if (requiresCourseUnavailableRoomRuleMigration)
                MigrateCourseUnavailableRoomRule(current);
            if (requiresRoomAvailabilityMigration)
                MigrateRoomAvailability(current);
            ValidateUnifiedSchema(current);
            return;
        }
        var requiresProjectMigration = NeedsProjectMigration();
        var requiresInputNormalization = NeedsMigration(ProjectInputNormalizationVersion);
        var requiresSchedulingRunMigration = NeedsMigration(SchedulingRunPersistenceVersion);
        var requiresLoginSchemaCleanup = NeedsLoginSchemaCleanup();
        var requiresProjectScopedStorageMigration = NeedsProjectScopedStorageMigration();
        var requiresProjectAcademicTermMigration = NeedsProjectAcademicTermMigration();
        var requiresObsoleteInputTableRemoval = NeedsMigration(ObsoleteInputTableRemovalVersion);
        var requiresRelationalSchemaMigration = NeedsMigration(RelationalSchemaVersion);
        var requiresUnifiedSchemaMigration = NeedsMigration(UnifiedSchemaVersion);
        if (requiresProjectMigration)
            LastMigrationBackupPath = CreatePreMigrationBackup();
        else if (requiresInputNormalization || requiresSchedulingRunMigration || requiresLoginSchemaCleanup || requiresProjectScopedStorageMigration || requiresProjectAcademicTermMigration || requiresObsoleteInputTableRemoval || requiresRelationalSchemaMigration || requiresUnifiedSchemaMigration)
            LastMigrationBackupPath = CreatePreMigrationBackup();

        using var conn = Open();
        conn.Execute("PRAGMA journal_mode = WAL");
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
        if (!IsMigrationApplied(conn, ObsoleteInputTableRemovalVersion))
            MigrateRemoveObsoleteInputTables(conn);
        if (!IsMigrationApplied(conn, RelationalSchemaVersion))
            MigrateToRelationalSchema(conn);
        EnsureLastActiveProjectSettingColumn(conn);
        conn.Close();
        MigrateToUnifiedSchema();
        using var unified = Open();
        MigrateSavedTimetableActivityCategories(unified);
        MigrateTimetableAssignmentSlots(unified);
        MigrateSchoolOnboardingSettings(unified);
        MigrateSchoolContactSettings(unified);
        MigrateProfessorTimeStates(unified);
        MigrateProfessorActiveStatus(unified);
        MigrateCourseUnavailableRoomRule(unified);
        MigrateRoomAvailability(unified);
        ValidateUnifiedSchema(unified);
    }

    private bool IsUnifiedSchemaApplied()
    {
        if (!File.Exists(DbPath) || new FileInfo(DbPath).Length == 0) return false;
        using var conn = Open();
        if (!TableExists(conn, "SchemaMigrations")) return false;
        return IsMigrationApplied(conn, UnifiedSchemaVersion)
            && TableHasColumn(conn, "ProjectCourses", "ProjectCourseId");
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
        var validProjectId=ProjectExists(conn,projectId)?projectId:null;
        conn.Execute(@"INSERT INTO AppSettings (Id, LastActiveProjectId)
                       VALUES (1, @ProjectId)
                       ON CONFLICT(Id) DO UPDATE SET LastActiveProjectId = excluded.LastActiveProjectId",
            new { ProjectId = validProjectId });
    }

    public SchoolOnboardingRecord LoadSchoolOnboarding()
    {
        using var conn = Open();
        var row = conn.QueryFirstOrDefault<dynamic>(
            "SELECT SchoolOnboardingCompleted, SchoolName, ContactPersonName FROM AppSettings WHERE Id = 1");
        return row is null
            ? new SchoolOnboardingRecord(false, "")
            : new SchoolOnboardingRecord(
                (long)row.SchoolOnboardingCompleted != 0
                && !string.IsNullOrWhiteSpace((string?)row.ContactPersonName),
                NormalizeSchoolOnboardingName((string?)row.SchoolName),
                (string?)row.ContactPersonName ?? "");
    }

    public SchoolOnboardingRecord SaveSchoolOnboarding(string schoolName, string contactPersonName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(contactPersonName);

        using var conn = Open();
        var existing = LoadSchoolOnboarding();
        if (existing.IsCompleted)
            return existing;

        var savedSchoolName = string.IsNullOrWhiteSpace(existing.SchoolName)
            ? NormalizeSchoolOnboardingName(schoolName)
            : existing.SchoolName;
        var savedContactPersonName = contactPersonName.Trim();
        conn.Execute(@"INSERT INTO AppSettings (Id, SchoolOnboardingCompleted, SchoolName, ContactPersonName)
                       VALUES (1, 1, @SchoolName, @ContactPersonName)
                       ON CONFLICT(Id) DO UPDATE SET
                           SchoolOnboardingCompleted = 1,
                           SchoolName = excluded.SchoolName,
                           ContactPersonName = excluded.ContactPersonName",
            new { SchoolName = savedSchoolName, ContactPersonName = savedContactPersonName });
        return new SchoolOnboardingRecord(true, savedSchoolName, savedContactPersonName);
    }

    public bool ShouldImportLegacySchoolName()
    {
        using var conn = Open();
        return conn.QueryFirstOrDefault<string?>("SELECT SchoolName FROM AppSettings WHERE Id = 1") is null;
    }

    public void ResetSchoolOnboarding()
    {
        using var conn = Open();
        conn.Execute(@"INSERT INTO AppSettings (Id, SchoolOnboardingCompleted, SchoolName, ContactPersonName)
                       VALUES (1, 0, '', NULL)
                       ON CONFLICT(Id) DO UPDATE SET
                           SchoolOnboardingCompleted = 0,
                           SchoolName = '',
                           ContactPersonName = NULL");
    }

    public void ImportLegacySchoolName(string schoolName)
    {
        var normalizedSchoolName = NormalizeSchoolOnboardingName(schoolName);
        if (string.IsNullOrWhiteSpace(normalizedSchoolName) || !ShouldImportLegacySchoolName())
            return;

        using var conn = Open();
        conn.Execute(@"INSERT INTO AppSettings (Id, SchoolOnboardingCompleted, SchoolName)
                       VALUES (1, 0, @SchoolName)
                       ON CONFLICT(Id) DO UPDATE SET SchoolName = excluded.SchoolName",
            new { SchoolName = normalizedSchoolName });
    }

    private static string NormalizeSchoolOnboardingName(string? schoolName)
    {
        var normalized = schoolName?.Trim() ?? "";
        return string.Equals(normalized, "a", StringComparison.OrdinalIgnoreCase)
            ? ""
            : normalized;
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

    private static void MigrateRemoveObsoleteInputTables(SqliteConnection conn)
    {
        using var tx = conn.BeginTransaction();
        try
        {
            conn.Execute("DROP TABLE IF EXISTS RoomAvailability", transaction: tx);
            conn.Execute("INSERT INTO SchemaMigrations (Version, AppliedAt) VALUES (@Version, @AppliedAt)",
                new { Version = ObsoleteInputTableRemovalVersion, AppliedAt = DateTime.UtcNow.ToString("O") }, tx);
            tx.Commit();
        }
        catch
        {
            tx.Rollback();
            throw;
        }
    }

    private static void MigrateToRelationalSchema(SqliteConnection conn)
    {
        using var tx = conn.BeginTransaction();
        try
        {
            // Migration 3 was intentionally never released; preserve that fact in
            // metadata instead of silently leaving a gap in the migration history.
            EnsureMigrationMetadataColumns(conn, tx);
            conn.Execute(SqliteSchema.RelationalExtensions, transaction: tx);
            conn.Execute("CREATE UNIQUE INDEX IF NOT EXISTS UQ_SchedulingCandidateAssignments_CandidateAssignment ON SchedulingCandidateAssignments(CandidateId, AssignmentId)", transaction: tx);
            conn.Execute("CREATE UNIQUE INDEX IF NOT EXISTS UQ_TimetableVersionAssignments_VersionAssignment ON TimetableVersionAssignments(TimetableVersionId, AssignmentId)", transaction: tx);
            conn.Execute("CREATE INDEX IF NOT EXISTS IX_ProjectCourseSections_CourseProfessor ON ProjectCourseSections(ProjectCourseId, ProfessorId)", transaction: tx);
            conn.Execute("CREATE INDEX IF NOT EXISTS IX_TimetableVersions_TimetableCreated ON TimetableVersions(SavedTimetableId, CreatedAt DESC)", transaction: tx);
            conn.Execute("CREATE INDEX IF NOT EXISTS IX_SavedTimetables_ProjectCreated ON SavedTimetables(ProjectId, CreatedAt DESC)", transaction: tx);

            var appliedAt = DateTime.UtcNow.ToString("O");
            conn.Execute(@"INSERT OR IGNORE INTO SchemaMigrations (Version, Name, Checksum, AppliedAt)
                           VALUES (3, 'reserved-migration-number', 'not-released', @AppliedAt)", new { AppliedAt = appliedAt }, tx);
            conn.Execute(@"INSERT OR IGNORE INTO SchemaMigrations (Version, Name, Checksum, AppliedAt)
                           VALUES (@Version, 'relational-schema-hardening', @Checksum, @AppliedAt)",
                new { Version = RelationalSchemaVersion, Checksum = "v10-relational-schema-hardening", AppliedAt = appliedAt }, tx);

            var foreignKeyIssues = conn.Query("PRAGMA foreign_key_check", transaction: tx).ToList();
            if (foreignKeyIssues.Count != 0)
                throw new InvalidOperationException("Relational schema migration produced foreign-key violations.");
            if (!string.Equals(conn.QueryFirst<string>("PRAGMA integrity_check", transaction: tx), "ok", StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("Relational schema migration failed the SQLite integrity check.");
            tx.Commit();
        }
        catch
        {
            tx.Rollback();
            throw;
        }
    }

    private static void EnsureMigrationMetadataColumns(SqliteConnection conn, SqliteTransaction tx)
    {
        var columns = conn.Query("PRAGMA table_info(SchemaMigrations)", transaction: tx)
            .Select(row => (string)row.name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        if (!columns.Contains("Name")) conn.Execute("ALTER TABLE SchemaMigrations ADD COLUMN Name TEXT", transaction: tx);
        if (!columns.Contains("Checksum")) conn.Execute("ALTER TABLE SchemaMigrations ADD COLUMN Checksum TEXT", transaction: tx);
        conn.Execute("UPDATE SchemaMigrations SET Name = COALESCE(Name, 'legacy-migration-' || Version), Checksum = COALESCE(Checksum, 'legacy-unverified')", transaction: tx);
    }

    private void MigrateToUnifiedSchema()
    {
        using var conn = Open();
        conn.Execute("PRAGMA foreign_keys = OFF");
        using var tx = conn.BeginTransaction();
        try
        {
            var now = DateTime.UtcNow.ToString("O");
            conn.Execute(SqliteSchema.UnifiedSchemaV11, transaction: tx);
            CopyUnifiedFoundation(conn, tx, now);
            CopyUnifiedInputData(conn, tx, now);
            CopyUnifiedSchedulingData(conn, tx);
            CopyUnifiedTimetables(conn, tx, now);

            conn.Execute(@"INSERT INTO SchemaMigrations_v11 (Version, Name, Checksum, AppliedAt, AppVersion)
                           SELECT Version, COALESCE(Name, 'legacy-migration-' || Version),
                                  COALESCE(Checksum, 'legacy-unverified'), AppliedAt, NULL
                           FROM SchemaMigrations;
                           INSERT INTO SchemaMigrations_v11 (Version, Name, Checksum, AppliedAt, AppVersion)
                           VALUES (@Version, 'unified-relational-storage', @Checksum, @AppliedAt, NULL)",
                new { Version = UnifiedSchemaVersion, Checksum = UnifiedSchemaChecksum, AppliedAt = now }, tx);

            var oldTables = conn.Query<string>(@"SELECT name FROM sqlite_master
                WHERE type='table' AND name NOT LIKE 'sqlite_%' AND name NOT LIKE '%_v11'", transaction: tx).ToList();
            foreach (var table in oldTables)
                conn.Execute($"DROP TABLE [{table}]", transaction: tx);

            foreach (var table in UnifiedTableNames)
                conn.Execute($"ALTER TABLE [{table}_v11] RENAME TO [{table}]", transaction: tx);

            tx.Commit();
        }
        catch
        {
            tx.Rollback();
            throw;
        }
        finally
        {
            conn.Execute("PRAGMA foreign_keys = ON");
        }

        ValidateUnifiedSchema(conn);
    }

    private static readonly string[] UnifiedTableNames =
    {
        "SchemaMigrations", "MigrationBackups", "Departments", "Semesters", "Projects", "Professors", "Rooms",
        "ProjectCourses", "ProjectCourseSections", "ProjectCourseBlocks", "ProjectCourseSectionProfessors",
        "ProjectCourseSectionRooms", "ProjectCourseSectionFixedSlots", "ProfessorTimePreferences",
        "ProjectCrossGroups", "ProjectCrossGroupMembers", "ProjectRetakeScenarios", "ProjectSettings", "AppSettings",
        "SchedulingRuns", "SchedulingRunLogs", "SchedulingCandidates", "SchedulingCandidateScores",
        "SchedulingCandidateAssignments", "SavedTimetables", "TimetableVersions", "TimetableVersionAssignments",
        "TimetableVersionCrossLinks", "SavedTimetableActivities", "FinalizedTimetables",
    };

    private static void CopyUnifiedFoundation(SqliteConnection conn, SqliteTransaction tx, string now)
    {
        conn.Execute(@"INSERT INTO Departments_v11 SELECT Id, Name, @Now FROM Departments;
                       INSERT INTO Semesters_v11 SELECT Id, Name, @Now FROM Semesters;
                       INSERT INTO Projects_v11 (Id,DepartmentId,SemesterId,Name,NameKey,AcademicYear,CreatedAt,UpdatedAt)
                       SELECT Id,DepartmentId,SemesterId,Name,lower(trim(Name)),AcademicYear,CreatedAt,@Now FROM Projects;
                       INSERT INTO MigrationBackups_v11 SELECT Id,CreatedAt,FilePath,SchemaFrom,SchemaTo FROM MigrationBackups;
                       INSERT INTO Professors_v11 (ProjectId,ProfessorId,Name,UpdatedAt,DeletedAt)
                       SELECT ProjectId,Id,Name,@Now,NULL FROM Professors;
                       INSERT INTO Rooms_v11 (ProjectId,RoomId,Name,IsLab,Capacity,IsImportedFromExcel,UpdatedAt,DeletedAt)
                       SELECT ProjectId,Id,Name,CASE WHEN IsLab<>0 THEN 1 ELSE 0 END,
                              CASE WHEN Capacity>0 THEN Capacity ELSE NULL END,
                              CASE WHEN IsImportedFromExcel<>0 THEN 1 ELSE 0 END,@Now,NULL FROM Rooms;
                       INSERT INTO AppSettings_v11 (Id,LastActiveProjectId)
                       SELECT 1, CASE WHEN EXISTS(SELECT 1 FROM Projects p WHERE p.Id=a.LastActiveProjectId) THEN a.LastActiveProjectId ELSE NULL END
                       FROM AppSettings a WHERE a.Id=1;
                       INSERT OR IGNORE INTO AppSettings_v11 (Id,LastActiveProjectId) VALUES (1,NULL)", new { Now = now }, tx);
    }

    private static void CopyUnifiedInputData(SqliteConnection conn, SqliteTransaction tx, string now)
    {
        conn.Execute(@"INSERT INTO ProjectCourses_v11 (ProjectId,ProjectCourseId,CourseCode,Name,Grade,CourseType,Department,UpdatedAt,DeletedAt)
                       SELECT ProjectId,Id,LegacyCourseId,Name,CASE WHEN Grade BETWEEN 1 AND 6 THEN Grade ELSE 1 END,CourseType,Department,@Now,NULL
                       FROM ProjectCourses;
                       INSERT INTO ProjectCourseSections_v11
                           (ProjectId,CourseSectionId,ProjectCourseId,Section,HoursPerWeek,Enrollment,IsFixed,IsSchoolFixed,SchoolFixedTargetGrade,UpdatedAt,DeletedAt)
                       SELECT pc.ProjectId,pcs.Id,pcs.ProjectCourseId,pcs.Section,
                              CASE WHEN pcs.HoursPerWeek>0 THEN pcs.HoursPerWeek ELSE 1 END,
                              CASE WHEN pcs.Enrollment>=0 THEN pcs.Enrollment ELSE NULL END,
                              CASE WHEN COALESCE(c.IsFixed,0)<>0 THEN 1 ELSE 0 END,
                              CASE WHEN COALESCE(c.IsSchoolFixed,0)<>0 THEN 1 ELSE 0 END,
                              CASE WHEN c.SchoolFixedTargetGrade BETWEEN 1 AND 6 THEN c.SchoolFixedTargetGrade ELSE NULL END,@Now,NULL
                       FROM ProjectCourseSections pcs JOIN ProjectCourses pc ON pc.Id=pcs.ProjectCourseId
                       LEFT JOIN Courses c ON c.ProjectId=pc.ProjectId AND c.Id=pc.LegacyCourseId AND c.Section=pcs.Section;
                       INSERT INTO ProjectCourseBlocks_v11 (ProjectId,CourseBlockId,CourseSectionId,BlockOrder,PeriodCount,UpdatedAt,DeletedAt)
                       SELECT pc.ProjectId,pcb.Id,pcb.ProjectCourseSectionId,pcb.BlockOrder,
                              CASE WHEN pcb.PeriodCount>0 THEN pcb.PeriodCount ELSE 1 END,@Now,NULL
                       FROM ProjectCourseBlocks pcb JOIN ProjectCourseSections pcs ON pcs.Id=pcb.ProjectCourseSectionId
                       JOIN ProjectCourses pc ON pc.Id=pcs.ProjectCourseId;
                       INSERT INTO ProfessorTimePreferences_v11 (ProjectId,ProfessorId,Day,Period,State)
                       SELECT p.ProjectId,p.ProfessorId,p.Day,p.Period,p.State FROM ProfessorTimePreferences p
                       WHERE p.Day BETWEEN 0 AND 6 AND p.Period BETWEEN 1 AND 24
                         AND EXISTS(SELECT 1 FROM Professors_v11 x WHERE x.ProjectId=p.ProjectId AND x.ProfessorId=p.ProfessorId);
                       INSERT INTO ProjectRetakeScenarios_v11 SELECT ProjectId,CurrentGrade,RetakeBaseId
                       FROM ProjectRetakeScenarios WHERE CurrentGrade BETWEEN 1 AND 6;
                       INSERT INTO ProjectSettings_v11 (ProjectId,SchedulePolicyJson,UpdatedAt)
                       SELECT ProjectId,SchedulePolicyJson,@Now FROM ProjectSettings", new { Now = now }, tx);

        foreach (var row in conn.Query<dynamic>(@"SELECT c.*, pc.Id AS ProjectCourseId, pcs.Id AS CourseSectionId
                FROM Courses c JOIN ProjectCourses pc ON pc.ProjectId=c.ProjectId AND pc.LegacyCourseId=c.Id
                JOIN ProjectCourseSections pcs ON pcs.ProjectCourseId=pc.Id AND pcs.Section=c.Section", transaction: tx))
        {
            var projectId = (string)row.ProjectId;
            var sectionId = (string)row.CourseSectionId;
            AddProfessorLink(conn, tx, projectId, sectionId, (string)row.ProfessorId, true);
            foreach (var id in DeserializeList<string>((string)row.CoteachProfsJson)) AddProfessorLink(conn, tx, projectId, sectionId, id, false);
            foreach (var id in DeserializeList<string>((string)row.FixedRoomsJson)) AddRoomLink(conn, tx, projectId, sectionId, id, "FIXED");
            foreach (var id in DeserializeList<string>((string)row.UnavailableRoomsJson)) AddRoomLink(conn, tx, projectId, sectionId, id, "UNAVAILABLE");
            foreach (var slot in DeserializeList<TimeSlot>((string)row.FixedSlotsJson))
                if (slot.Day is >= 0 and <= 6 && slot.Period is >= 1 and <= 24)
                    conn.Execute("INSERT OR IGNORE INTO ProjectCourseSectionFixedSlots_v11 VALUES (@ProjectId,@SectionId,@Day,@Period)",
                        new { ProjectId = projectId, SectionId = sectionId, slot.Day, slot.Period }, tx);
        }

        foreach (var group in conn.Query<dynamic>("SELECT ProjectId,Id,BaseIdsJson FROM ProjectCrossGroups", transaction: tx))
        {
            conn.Execute("INSERT INTO ProjectCrossGroups_v11 VALUES (@ProjectId,@Id,@Now)", new { ProjectId=(string)group.ProjectId, Id=(string)group.Id, Now=now }, tx);
            foreach (var baseId in DeserializeList<string>((string)group.BaseIdsJson).Distinct(StringComparer.Ordinal))
                conn.Execute("INSERT OR IGNORE INTO ProjectCrossGroupMembers_v11 VALUES (@ProjectId,@Id,@BaseId)", new { ProjectId=(string)group.ProjectId, Id=(string)group.Id, BaseId=baseId }, tx);
        }
    }

    private static List<T> DeserializeList<T>(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return new();
        try { return JsonSerializer.Deserialize<List<T>>(json) ?? new(); }
        catch (JsonException) { return new(); }
    }

    private static void AddProfessorLink(SqliteConnection conn, SqliteTransaction tx, string projectId, string sectionId, string? professorId, bool primary)
    {
        if (string.IsNullOrWhiteSpace(professorId)) return;
        if (conn.QueryFirst<long>("SELECT COUNT(*) FROM Professors_v11 WHERE ProjectId=@ProjectId AND ProfessorId=@ProfessorId", new { ProjectId=projectId, ProfessorId=professorId }, tx)==0) return;
        conn.Execute("INSERT OR IGNORE INTO ProjectCourseSectionProfessors_v11 VALUES (@ProjectId,@SectionId,@ProfessorId,@Primary)", new { ProjectId=projectId, SectionId=sectionId, ProfessorId=professorId, Primary=primary?1:0 }, tx);
    }

    private static void AddRoomLink(SqliteConnection conn, SqliteTransaction tx, string projectId, string sectionId, string? roomId, string relationType)
    {
        if (string.IsNullOrWhiteSpace(roomId)) return;
        if (conn.QueryFirst<long>("SELECT COUNT(*) FROM Rooms_v11 WHERE ProjectId=@ProjectId AND RoomId=@RoomId", new { ProjectId=projectId, RoomId=roomId }, tx)==0) return;
        conn.Execute("INSERT OR IGNORE INTO ProjectCourseSectionRooms_v11 VALUES (@ProjectId,@SectionId,@RoomId,@Type)", new { ProjectId=projectId, SectionId=sectionId, RoomId=roomId, Type=relationType }, tx);
    }

    private static void CopyUnifiedSchedulingData(SqliteConnection conn, SqliteTransaction tx)
    {
        conn.Execute(@"INSERT INTO SchedulingRuns_v11
                           (Id,ProjectId,CreatedAt,CompletedAt,Status,CandidateCount,TimeLimitSeconds,DiversityLevel,RandomSeed,
                            ExistingTimetableRetentionRate,PreferenceWeight,SnapshotJson,SnapshotSchemaVersion,SelectedCandidateId,SavedTimetableId)
                       SELECT Id,ProjectId,CreatedAt,CompletedAt,
                              CASE WHEN Status IN ('PENDING','RUNNING','COMPLETED','FAILED','CANCELLED') THEN Status ELSE 'FAILED' END,
                              CASE WHEN CandidateCount>0 THEN CandidateCount ELSE 1 END,
                              CASE WHEN TimeLimitSeconds>0 THEN TimeLimitSeconds ELSE 1 END,
                              CASE WHEN DiversityLevel>=0 THEN DiversityLevel ELSE 0 END,RandomSeed,
                              CASE WHEN ExistingTimetableRetentionRate>1 THEN min(1,ExistingTimetableRetentionRate/100.0) ELSE max(0,ExistingTimetableRetentionRate) END,max(0,PreferenceWeight),SnapshotJson,1,
                              CASE WHEN EXISTS(SELECT 1 FROM SchedulingCandidates c WHERE c.Id=SchedulingRuns.SelectedCandidateId AND c.RunId=SchedulingRuns.Id) THEN SelectedCandidateId ELSE NULL END,
                              CASE WHEN EXISTS(SELECT 1 FROM SavedTimetables s WHERE s.Id=SchedulingRuns.SavedTimetableId AND s.ProjectId=SchedulingRuns.ProjectId) THEN SavedTimetableId ELSE NULL END
                       FROM SchedulingRuns;
                       INSERT INTO SchedulingRunLogs_v11
                       SELECT Id,RunId,CreatedAt,CASE WHEN Level IN ('TRACE','DEBUG','INFO','WARNING','ERROR','CRITICAL') THEN Level ELSE 'INFO' END,
                              Message,CASE WHEN Sequence>=0 THEN Sequence ELSE 0 END FROM SchedulingRunLogs;
                       INSERT INTO SchedulingCandidates_v11 (Id,ProjectId,RunId,Rank,TotalScore,LunchPeriodsJson)
                       SELECT c.Id,r.ProjectId,c.RunId,CASE WHEN c.Rank>0 THEN c.Rank ELSE 1 END,c.TotalScore,c.LunchPeriodsJson
                       FROM SchedulingCandidates c JOIN SchedulingRuns r ON r.Id=c.RunId;
                       INSERT INTO SchedulingCandidateScores_v11
                       SELECT Id,'SC01',Sc01 FROM SchedulingCandidates UNION ALL SELECT Id,'SC02',Sc02 FROM SchedulingCandidates
                       UNION ALL SELECT Id,'SC03',Sc03 FROM SchedulingCandidates UNION ALL SELECT Id,'SC04',Sc04 FROM SchedulingCandidates", transaction: tx);

        foreach (var row in conn.Query<dynamic>(@"SELECT a.*,r.ProjectId FROM SchedulingCandidateAssignments a
                JOIN SchedulingCandidates c ON c.Id=a.CandidateId JOIN SchedulingRuns r ON r.Id=c.RunId
                ORDER BY a.CandidateId,a.Sequence", transaction: tx))
        {
            var projectId=(string)row.ProjectId;
            var refs=ResolveAssignmentReferences(conn,tx,projectId,(string)row.CourseId,(string)row.RoomId,(string)row.AssignmentId);
            var assignmentId=NormalizeAssignmentId((string?)row.AssignmentId,(string)row.CourseId,(long)row.Sequence);
            conn.Execute(@"INSERT INTO SchedulingCandidateAssignments_v11
                (CandidateId,AssignmentId,Sequence,ProjectId,CourseSectionId,CourseBlockId,Day,Period,RoomId)
                VALUES (@CandidateId,@AssignmentId,@Sequence,@ProjectId,@SectionId,@BlockId,@Day,@Period,@RoomId)",
                new { CandidateId=(string)row.CandidateId, AssignmentId=assignmentId, Sequence=(long)row.Sequence, ProjectId=projectId,
                    refs.SectionId, refs.BlockId, Day=(long)row.Day, Period=(long)row.Period, refs.RoomId },tx);
        }
    }

    private static void CopyUnifiedTimetables(SqliteConnection conn, SqliteTransaction tx, string now)
    {
        conn.Execute(@"INSERT INTO SavedTimetables_v11 (Id,ProjectId,Name,NameKey,CreatedAt,UpdatedAt,CurrentVersionId)
                       SELECT s.Id,s.ProjectId,s.Name,
                              lower(trim(s.Name)) || CASE WHEN (SELECT COUNT(*) FROM SavedTimetables x WHERE x.ProjectId=s.ProjectId AND lower(trim(x.Name))=lower(trim(s.Name)))>1 THEN ':'||s.Id ELSE '' END,
                              s.CreatedAt,@Now,NULL FROM SavedTimetables s;
                       INSERT INTO TimetableVersions_v11
                           (Id,ProjectId,SavedTimetableId,Version,CreatedAt,SourceCandidateId,SnapshotJson,SnapshotSchemaVersion,LunchPeriodsJson)
                       SELECT v.Id,s.ProjectId,v.SavedTimetableId,v.Version,v.CreatedAt,
                              CASE WHEN EXISTS(SELECT 1 FROM SchedulingCandidates_v11 c WHERE c.Id=v.SourceCandidateId AND c.ProjectId=s.ProjectId) THEN v.SourceCandidateId ELSE NULL END,
                              s.SnapshotJson,1,s.LunchPeriodsJson
                       FROM TimetableVersions v JOIN SavedTimetables s ON s.Id=v.SavedTimetableId", new { Now=now },tx);

        foreach (var saved in conn.Query<dynamic>("SELECT * FROM SavedTimetables",transaction:tx))
        {
            var savedId=(string)saved.Id;
            var latest=conn.QueryFirstOrDefault<string>("SELECT Id FROM TimetableVersions_v11 WHERE SavedTimetableId=@Id ORDER BY Version DESC LIMIT 1",new { Id=savedId },tx);
            if (string.IsNullOrWhiteSpace(latest))
            {
                latest=$"{savedId}:migrated-version:1";
                conn.Execute(@"INSERT INTO TimetableVersions_v11
                    (Id,ProjectId,SavedTimetableId,Version,CreatedAt,SourceCandidateId,SnapshotJson,SnapshotSchemaVersion,LunchPeriodsJson)
                    VALUES (@VersionId,@ProjectId,@SavedId,1,@CreatedAt,NULL,@Snapshot,1,@Lunch)",
                    new { VersionId=latest,ProjectId=(string)saved.ProjectId,SavedId=savedId,CreatedAt=(string)saved.CreatedAt,Snapshot=(string?)saved.SnapshotJson,Lunch=(string?)saved.LunchPeriodsJson },tx);
            }
            conn.Execute("UPDATE SavedTimetables_v11 SET CurrentVersionId=@VersionId WHERE Id=@SavedId",new { VersionId=latest,SavedId=savedId },tx);
        }

        foreach (var row in conn.Query<dynamic>(@"SELECT a.*,s.ProjectId FROM TimetableVersionAssignments a
                JOIN TimetableVersions v ON v.Id=a.TimetableVersionId JOIN SavedTimetables s ON s.Id=v.SavedTimetableId
                ORDER BY a.TimetableVersionId,a.Sequence",transaction:tx))
            InsertVersionAssignment(conn,tx,(string)row.TimetableVersionId,(string)row.ProjectId,(long)row.Sequence,
                (string)row.CourseId,(long)row.Day,(long)row.Period,(string)row.RoomId,(string?)row.AssignmentId);

        foreach (var saved in conn.Query<dynamic>("SELECT * FROM SavedTimetables",transaction:tx))
        {
            var versionId=conn.QueryFirst<string>("SELECT CurrentVersionId FROM SavedTimetables_v11 WHERE Id=@Id",new { Id=(string)saved.Id },tx);
            if (conn.QueryFirst<long>("SELECT COUNT(*) FROM TimetableVersionAssignments_v11 WHERE TimetableVersionId=@Id",new { Id=versionId },tx)>0) continue;
            var rows=DeserializeList<TimetableAssignmentRow>((string)saved.AssignmentsJson);
            for(var i=0;i<rows.Count;i++) InsertVersionAssignment(conn,tx,versionId,(string)saved.ProjectId,i,rows[i].CourseId,rows[i].Day,rows[i].Period,rows[i].RoomId,rows[i].AssignmentId);
        }

        CopyUnifiedCrossLinks(conn,tx,now);
        conn.Execute(@"INSERT INTO SavedTimetableActivities_v11 (Id,SavedTimetableId,CreatedAt,Category,Description,RouteKey)
                       SELECT Id,SavedTimetableId,CreatedAt,
                              CASE WHEN Category IN ('CREATED','EDITED','FINALIZED','UNFINALIZED','EXPORTED','RESTORED','INFO','저장','편집','수동 편집','확정','내보내기','복원','정보') THEN Category ELSE 'INFO' END,
                              Description,RouteKey FROM SavedTimetableActivities;
                       INSERT INTO FinalizedTimetables_v11 (ProjectId,TimetableVersionId,FinalizedAt)
                       SELECT f.ProjectId,s.CurrentVersionId,f.FinalizedAt FROM FinalizedTimetables f
                       JOIN SavedTimetables_v11 s ON s.Id=f.SavedTimetableId WHERE s.CurrentVersionId IS NOT NULL",transaction:tx);
    }

    private static void InsertVersionAssignment(SqliteConnection conn,SqliteTransaction tx,string versionId,string projectId,long sequence,string courseId,long day,long period,string roomId,string? assignmentId)
    {
        var refs=ResolveAssignmentReferences(conn,tx,projectId,courseId,roomId,assignmentId);
        conn.Execute(@"INSERT OR IGNORE INTO TimetableVersionAssignments_v11
            (TimetableVersionId,AssignmentId,Sequence,ProjectId,CourseSectionId,CourseBlockId,Day,Period,RoomId)
            VALUES (@VersionId,@AssignmentId,@Sequence,@ProjectId,@SectionId,@BlockId,@Day,@Period,@RoomId)",
            new { VersionId=versionId,AssignmentId=NormalizeAssignmentId(assignmentId,courseId,sequence),Sequence=sequence,ProjectId=projectId,
                refs.SectionId,refs.BlockId,Day=day,Period=period,refs.RoomId },tx);
    }

    private static void CopyUnifiedCrossLinks(SqliteConnection conn,SqliteTransaction tx,string now)
    {
        foreach(var link in conn.Query<dynamic>("SELECT * FROM SavedTimetableManualCrossLinks",transaction:tx))
        {
            var versionId=conn.QueryFirstOrDefault<string>("SELECT CurrentVersionId FROM SavedTimetables_v11 WHERE Id=@Id",new { Id=(string)link.SavedTimetableId },tx);
            if(string.IsNullOrWhiteSpace(versionId)) continue;
            var a=ResolveLegacyCrossAssignment(conn,tx,versionId,(string?)link.SourceAssignmentId,(string)link.SourceCourseId,(long)link.SourceDay,(long)link.SourcePeriod,(string)link.SourceRoomId);
            var b=ResolveLegacyCrossAssignment(conn,tx,versionId,(string?)link.TargetAssignmentId,(string)link.TargetCourseId,(long)link.TargetDay,(long)link.TargetPeriod,(string)link.TargetRoomId);
            if(string.IsNullOrWhiteSpace(a)||string.IsNullOrWhiteSpace(b)) continue;
            var first=string.CompareOrdinal(a,b)<0?a:b; var second=first==a?b:a;
            conn.Execute("INSERT OR IGNORE INTO TimetableVersionCrossLinks_v11 VALUES (@VersionId,@A,@B,@Now)",new { VersionId=versionId,A=first,B=second,Now=now },tx);
        }
    }

    private static string? ResolveLegacyCrossAssignment(SqliteConnection conn,SqliteTransaction tx,string versionId,string? assignmentId,string courseId,long day,long period,string roomId)
    {
        if(!string.IsNullOrWhiteSpace(assignmentId) && conn.QueryFirst<long>("SELECT COUNT(*) FROM TimetableVersionAssignments_v11 WHERE TimetableVersionId=@V AND AssignmentId=@A",new { V=versionId,A=assignmentId },tx)>0) return assignmentId;
        return conn.QueryFirstOrDefault<string>(@"SELECT a.AssignmentId FROM TimetableVersionAssignments_v11 a
            JOIN ProjectCourseSections_v11 s ON s.ProjectId=a.ProjectId AND s.CourseSectionId=a.CourseSectionId
            JOIN ProjectCourses_v11 c ON c.ProjectId=s.ProjectId AND c.ProjectCourseId=s.ProjectCourseId
            WHERE a.TimetableVersionId=@V AND c.CourseCode=@C AND a.Day=@D AND a.Period=@P AND a.RoomId=@R LIMIT 1",
            new { V=versionId,C=courseId,D=day,P=period,R=roomId },tx);
    }

    private static (string SectionId,string? BlockId,string RoomId) ResolveAssignmentReferences(
        SqliteConnection conn,SqliteTransaction tx,string projectId,string courseId,string roomId,string? assignmentId)
    {
        var sections=conn.Query<dynamic>(@"SELECT s.CourseSectionId,s.Section,p.ProfessorId
            FROM ProjectCourseSections_v11 s JOIN ProjectCourses_v11 c ON c.ProjectId=s.ProjectId AND c.ProjectCourseId=s.ProjectCourseId
            LEFT JOIN ProjectCourseSectionProfessors_v11 p ON p.ProjectId=s.ProjectId AND p.CourseSectionId=s.CourseSectionId AND p.IsPrimary=1
            WHERE c.ProjectId=@ProjectId AND c.CourseCode=@CourseId ORDER BY s.Section",
            new { ProjectId=projectId,CourseId=courseId },tx).ToList();
        dynamic? selected=null;
        var parts=assignmentId?.Split('\u001f');
        if(parts is { Length: >=7 } && parts[0]=="occ" && int.TryParse(parts[2],out var sectionNumber))
            selected=sections.FirstOrDefault(s=>(long)s.Section==sectionNumber && ((string?)s.ProfessorId??"")==parts[3]);
        selected ??= sections.FirstOrDefault();
        if(selected is null)
        {
            var projectCourseId=$"{projectId}:course:{courseId}";
            var sectionId=$"{projectCourseId}:section:1";
            conn.Execute(@"INSERT OR IGNORE INTO ProjectCourses_v11
                (ProjectId,ProjectCourseId,CourseCode,Name,Grade,CourseType,Department,UpdatedAt,DeletedAt)
                VALUES (@P,@C,@L,@L,1,'UNKNOWN','',@Now,NULL)",new { P=projectId,C=projectCourseId,L=courseId,Now=DateTime.UtcNow.ToString("O") },tx);
            conn.Execute(@"INSERT OR IGNORE INTO ProjectCourseSections_v11
                (ProjectId,CourseSectionId,ProjectCourseId,Section,HoursPerWeek,Enrollment,IsFixed,IsSchoolFixed,SchoolFixedTargetGrade,UpdatedAt,DeletedAt)
                VALUES (@P,@S,@C,1,1,NULL,0,0,NULL,@Now,NULL)",new { P=projectId,S=sectionId,C=projectCourseId,Now=DateTime.UtcNow.ToString("O") },tx);
            selected=new { CourseSectionId=sectionId };
        }
        var resolvedSection=(string)selected.CourseSectionId;
        var blocks=conn.Query<string>("SELECT CourseBlockId FROM ProjectCourseBlocks_v11 WHERE ProjectId=@P AND CourseSectionId=@S AND DeletedAt IS NULL ORDER BY BlockOrder",new { P=projectId,S=resolvedSection },tx).ToList();
        var blockId=blocks.Count==1?blocks[0]:null;
        var resolvedRoom=string.IsNullOrWhiteSpace(roomId)?"UNASSIGNED":roomId.Trim();
        conn.Execute(@"INSERT OR IGNORE INTO Rooms_v11 (ProjectId,RoomId,Name,IsLab,Capacity,IsImportedFromExcel,UpdatedAt,DeletedAt)
                      VALUES (@P,@R,@R,0,NULL,0,@Now,NULL)",new { P=projectId,R=resolvedRoom,Now=DateTime.UtcNow.ToString("O") },tx);
        return (resolvedSection,blockId,resolvedRoom);
    }

    private static string NormalizeAssignmentId(string? assignmentId,string courseId,long sequence) =>
        string.IsNullOrWhiteSpace(assignmentId) ? $"legacy\u001f{courseId}\u001f{sequence}" : assignmentId;

    private static string SchemaChecksum(string sql, string newline = "\n") =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(sql.ReplaceLineEndings(newline))));

    private static bool ChecksumMatches(string? applied, string checksum, string legacyCrlfChecksum) =>
        string.Equals(applied, checksum, StringComparison.Ordinal)
        || string.Equals(applied, legacyCrlfChecksum, StringComparison.Ordinal);

    private static void ValidateUnifiedSchema(SqliteConnection conn)
    {
        conn.Execute("PRAGMA foreign_keys = ON");
        var appliedChecksum = conn.QueryFirstOrDefault<string>(
            "SELECT Checksum FROM SchemaMigrations WHERE Version=@Version",
            new { Version = UnifiedSchemaVersion });
        if (!ChecksumMatches(appliedChecksum, UnifiedSchemaChecksum, LegacyCrlfUnifiedSchemaChecksum))
            throw new InvalidOperationException("The applied unified database migration checksum does not match this application version.");
        if (IsMigrationApplied(conn, SavedTimetableActivityCategoriesVersion))
        {
            var activityChecksum = conn.QueryFirstOrDefault<string>(
                "SELECT Checksum FROM SchemaMigrations WHERE Version=@Version",
                new { Version = SavedTimetableActivityCategoriesVersion });
            if (!ChecksumMatches(activityChecksum, SavedTimetableActivityCategoriesChecksum, LegacyCrlfSavedTimetableActivityCategoriesChecksum))
                throw new InvalidOperationException("The applied saved-timetable activity migration checksum does not match this application version.");
        }
        if (IsMigrationApplied(conn, TimetableAssignmentSlotsVersion))
        {
            var assignmentSlotsChecksum = conn.QueryFirstOrDefault<string>(
                "SELECT Checksum FROM SchemaMigrations WHERE Version=@Version",
                new { Version = TimetableAssignmentSlotsVersion });
            if (!ChecksumMatches(assignmentSlotsChecksum, TimetableAssignmentSlotsChecksum, LegacyCrlfTimetableAssignmentSlotsChecksum))
                throw new InvalidOperationException("The applied timetable assignment-slot migration checksum does not match this application version.");
        }
        conn.Execute(@"DROP TABLE IF EXISTS RoomAvailability; DROP TABLE IF EXISTS AppUsers;
            DROP TABLE IF EXISTS Courses; DROP TABLE IF EXISTS CrossGroups; DROP TABLE IF EXISTS RetakeScenarios;
            DROP TABLE IF EXISTS SavedTimetableManualCrossLinks;
            UPDATE Projects SET Name='기존 데이터 프로젝트',NameKey=lower('기존 데이터 프로젝트'),UpdatedAt=@Now
              WHERE Id=@LegacyProjectId AND Name='Migrated legacy workspace';
            UPDATE Departments SET Name='기존 데이터',UpdatedAt=@Now WHERE Id=@LegacyDepartmentId AND Name IN ('Legacy data','Migrated legacy department');
            UPDATE Semesters SET Name='이전 데이터',UpdatedAt=@Now WHERE Id=@LegacySemesterId AND Name IN ('Legacy term','Migrated legacy semester');",
            new { Now=DateTime.UtcNow.ToString("O"),LegacyProjectId,LegacyDepartmentId,LegacySemesterId });
        var issues=conn.Query("PRAGMA foreign_key_check").ToList();
        if(issues.Count!=0) throw new InvalidOperationException("Unified database schema contains foreign-key violations.");
        if(!string.Equals(conn.QueryFirst<string>("PRAGMA integrity_check"),"ok",StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Unified database schema failed SQLite integrity validation.");
        var foreignKeys=conn.QueryFirst<long>("PRAGMA foreign_keys");
        if(foreignKeys!=1) throw new InvalidOperationException("SQLite foreign-key enforcement is disabled.");
    }

    private static void MigrateSavedTimetableActivityCategories(SqliteConnection conn)
    {
        if (IsMigrationApplied(conn, SavedTimetableActivityCategoriesVersion))
            return;

        using var tx = conn.BeginTransaction();
        try
        {
            conn.Execute(SqliteSchema.SavedTimetableActivityCategoriesV12, transaction: tx);
            conn.Execute(@"INSERT INTO SchemaMigrations(Version,Name,Checksum,AppliedAt,AppVersion)
                           VALUES(@Version,'saved-timetable-activity-categories',@Checksum,@AppliedAt,NULL)",
                new
                {
                    Version = SavedTimetableActivityCategoriesVersion,
                    Checksum = SavedTimetableActivityCategoriesChecksum,
                    AppliedAt = DateTime.UtcNow.ToString("O"),
                }, tx);
            tx.Commit();
        }
        catch
        {
            tx.Rollback();
            throw;
        }
    }

    private static void MigrateTimetableAssignmentSlots(SqliteConnection conn)
    {
        if (IsMigrationApplied(conn, TimetableAssignmentSlotsVersion))
            return;

        using var tx = conn.BeginTransaction();
        try
        {
            conn.Execute(SqliteSchema.TimetableAssignmentSlotsV13, transaction: tx);
            conn.Execute(@"INSERT INTO SchemaMigrations(Version,Name,Checksum,AppliedAt,AppVersion)
                           VALUES(@Version,'timetable-assignment-slots',@Checksum,@AppliedAt,NULL)",
                new
                {
                    Version = TimetableAssignmentSlotsVersion,
                    Checksum = TimetableAssignmentSlotsChecksum,
                    AppliedAt = DateTime.UtcNow.ToString("O"),
                }, tx);
            tx.Commit();
        }
        catch
        {
            tx.Rollback();
            throw;
        }
    }

    private static void MigrateSchoolOnboardingSettings(SqliteConnection conn)
    {
        if (IsMigrationApplied(conn, SchoolOnboardingSettingsVersion))
            return;

        using var tx = conn.BeginTransaction();
        try
        {
            conn.Execute(SqliteSchema.SchoolOnboardingSettingsV14, transaction: tx);
            conn.Execute(@"INSERT INTO SchemaMigrations(Version,Name,Checksum,AppliedAt,AppVersion)
                           VALUES(@Version,'school-onboarding-settings','v14-school-onboarding-settings',@AppliedAt,NULL)",
                new { Version = SchoolOnboardingSettingsVersion, AppliedAt = DateTime.UtcNow.ToString("O") }, tx);
            tx.Commit();
        }
        catch
        {
            tx.Rollback();
            throw;
        }
    }

    private static void MigrateSchoolContactSettings(SqliteConnection conn)
    {
        if (IsMigrationApplied(conn, SchoolContactSettingsVersion))
            return;

        using var tx = conn.BeginTransaction();
        try
        {
            conn.Execute(SqliteSchema.SchoolContactSettingsV15, transaction: tx);
            conn.Execute(@"INSERT INTO SchemaMigrations(Version,Name,Checksum,AppliedAt,AppVersion)
                           VALUES(@Version,'school-contact-settings','v15-school-contact-settings',@AppliedAt,NULL)",
                new { Version = SchoolContactSettingsVersion, AppliedAt = DateTime.UtcNow.ToString("O") }, tx);
            tx.Commit();
        }
        catch
        {
            tx.Rollback();
            throw;
        }
    }

    private static void MigrateProfessorTimeStates(SqliteConnection conn)
    {
        if (IsMigrationApplied(conn, ProfessorTimeStatesVersion))
            return;

        using var tx = conn.BeginTransaction();
        conn.Execute(@"CREATE TABLE ProfessorTimePreferences_v16 (
                           ProjectId TEXT NOT NULL, ProfessorId TEXT NOT NULL,
                           Day INTEGER NOT NULL CHECK (Day BETWEEN 0 AND 6),
                           Period INTEGER NOT NULL CHECK (Period BETWEEN 1 AND 24),
                           State TEXT NOT NULL CHECK (State IN ('AVAILABLE','UNAVAILABLE')),
                           PRIMARY KEY (ProjectId, ProfessorId, Day, Period),
                           FOREIGN KEY (ProjectId, ProfessorId) REFERENCES Professors(ProjectId, ProfessorId) ON DELETE CASCADE
                       );
                       INSERT INTO ProfessorTimePreferences_v16 (ProjectId,ProfessorId,Day,Period,State)
                       SELECT ProjectId,ProfessorId,Day,Period,
                              CASE WHEN State='UNAVAILABLE' THEN 'UNAVAILABLE' ELSE 'AVAILABLE' END
                       FROM ProfessorTimePreferences;
                       DROP TABLE ProfessorTimePreferences;
                       ALTER TABLE ProfessorTimePreferences_v16 RENAME TO ProfessorTimePreferences;
                       INSERT INTO SchemaMigrations(Version,Name,Checksum,AppliedAt,AppVersion)
                       VALUES(@Version,'professor-time-states','v16-professor-time-states',@AppliedAt,NULL)",
            new { Version = ProfessorTimeStatesVersion, AppliedAt = DateTime.UtcNow.ToString("O") }, tx);
        tx.Commit();
    }

    private static void MigrateProfessorActiveStatus(SqliteConnection conn)
    {
        if (IsMigrationApplied(conn, ProfessorActiveStatusVersion))
            return;

        using var tx = conn.BeginTransaction();
        conn.Execute(@"ALTER TABLE Professors ADD COLUMN IsActive INTEGER NOT NULL DEFAULT 1 CHECK (IsActive IN (0,1));
                       INSERT INTO SchemaMigrations(Version,Name,Checksum,AppliedAt,AppVersion)
                       VALUES(@Version,'professor-active-status','v17-professor-active-status',@AppliedAt,NULL)",
            new { Version = ProfessorActiveStatusVersion, AppliedAt = DateTime.UtcNow.ToString("O") }, tx);
        tx.Commit();
    }

    private static void MigrateCourseUnavailableRoomRule(SqliteConnection conn)
    {
        if (IsMigrationApplied(conn, CourseUnavailableRoomRuleVersion))
            return;

        using var tx = conn.BeginTransaction();
        conn.Execute(@"ALTER TABLE ProjectCourseSections ADD COLUMN UnavailableRoomRule INTEGER NOT NULL DEFAULT 0 CHECK (UnavailableRoomRule IN (0,1,2));
                       INSERT INTO SchemaMigrations(Version,Name,Checksum,AppliedAt,AppVersion)
                       VALUES(@Version,'course-unavailable-room-rule','v18-course-unavailable-room-rule',@AppliedAt,NULL)",
            new { Version = CourseUnavailableRoomRuleVersion, AppliedAt = DateTime.UtcNow.ToString("O") }, tx);
        tx.Commit();
    }

    private static void MigrateRoomAvailability(SqliteConnection conn)
    {
        if (IsMigrationApplied(conn, RoomAvailabilityVersion)) return;

        using var tx = conn.BeginTransaction();
        conn.Execute(@"ALTER TABLE Rooms ADD COLUMN UnavailableSlotsJson TEXT NOT NULL DEFAULT '[]';
                       INSERT INTO SchemaMigrations(Version,Name,Checksum,AppliedAt,AppVersion)
                       VALUES(@Version,'room-availability','v19-room-availability',@AppliedAt,NULL)",
            new { Version = RoomAvailabilityVersion, AppliedAt = DateTime.UtcNow.ToString("O") }, tx);
        tx.Commit();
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
                                             OR EXISTS (SELECT 1 FROM ProjectCourses WHERE ProjectId = projects.Id)
                                             OR EXISTS (SELECT 1 FROM Professors WHERE ProjectId = projects.Id)
                                             OR EXISTS (SELECT 1 FROM Rooms WHERE ProjectId = projects.Id)
                                             OR EXISTS (SELECT 1 FROM SavedTimetables WHERE ProjectId = projects.Id)
                                             OR EXISTS (SELECT 1 FROM ProjectCrossGroups WHERE ProjectId = projects.Id)
                                             OR EXISTS (SELECT 1 FROM ProjectRetakeScenarios WHERE ProjectId = projects.Id)
                                             OR EXISTS (SELECT 1 FROM ProfessorTimePreferences WHERE ProjectId = projects.Id)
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
            conn.Execute("INSERT OR IGNORE INTO Departments (Id, Name, UpdatedAt) VALUES (@Id, @Name, @Now)",
                new { Id = NewProjectDepartmentId, Name = "로컬 작업공간", Now=DateTime.UtcNow.ToString("O") }, tx);
            conn.Execute("INSERT OR IGNORE INTO Semesters (Id, Name, UpdatedAt) VALUES (@Id, @Name, @Now)",
                new { Id = semesterId, Name = normalizedSemesterName, Now=DateTime.UtcNow.ToString("O") }, tx);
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
        var duplicate = conn.QueryFirstOrDefault<long>("SELECT COUNT(*) FROM Projects WHERE Id<>@ProjectId AND NameKey=@NameKey", new { ProjectId = projectId, NameKey=NameKey(normalizedName) });
        if (duplicate > 0) throw new InvalidOperationException("같은 프로젝트명이 이미 있습니다. 다른 프로젝트명을 입력하세요.");
        conn.Execute("INSERT OR IGNORE INTO Semesters (Id, Name, UpdatedAt) VALUES (@Id, @Name, @Now)", new { Id = semesterId, Name = normalizedSemester, Now=DateTime.UtcNow.ToString("O") }, tx);
        conn.Execute("UPDATE Projects SET Name=@Name,NameKey=@NameKey,AcademicYear=@AcademicYear,SemesterId=@SemesterId,UpdatedAt=@Now WHERE Id=@ProjectId", new { ProjectId = projectId, Name = normalizedName, NameKey=NameKey(normalizedName), AcademicYear = academicYear, SemesterId = semesterId, Now=DateTime.UtcNow.ToString("O") }, tx);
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

            conn.Execute(@"DELETE FROM FinalizedTimetables WHERE ProjectId=@ProjectId;
                           DELETE FROM SavedTimetables WHERE ProjectId=@ProjectId;
                           DELETE FROM SchedulingRuns WHERE ProjectId=@ProjectId;
                           DELETE FROM Projects WHERE Id=@ProjectId;",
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
            CloneUnifiedProjectHistory(conn, tx, sourceProjectId, project.Id);
            tx.Commit();
            return project;
        }
        catch
        {
            tx.Rollback();
            throw;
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
            "SELECT Id FROM Projects WHERE NameKey=@NameKey LIMIT 1",
            new { NameKey=NameKey(normalizedName) }, tx);
        if (!string.IsNullOrWhiteSpace(duplicateProject))
            throw new InvalidOperationException("같은 프로젝트명이 이미 있습니다. 다른 프로젝트명을 입력하세요.");

        var project = new ProjectRecord(
            Guid.NewGuid().ToString(),
            normalizedName,
            departmentName,
            semesterName,
            DateTime.UtcNow,
            academicYear);
        conn.Execute(@"INSERT INTO Projects(Id,DepartmentId,SemesterId,Name,NameKey,AcademicYear,CreatedAt,UpdatedAt)
                       VALUES(@Id,@DepartmentId,@SemesterId,@Name,@NameKey,@AcademicYear,@CreatedAt,@CreatedAt)",
            new
            {
                project.Id,
                DepartmentId = departmentId,
                SemesterId = semesterId,
                project.Name,
                NameKey=NameKey(project.Name),
                project.AcademicYear,
                CreatedAt = project.CreatedAt.ToString("O"),
            }, tx);
        return project;
    }

    private static void CloneUnifiedProjectHistory(SqliteConnection conn,SqliteTransaction tx,string sourceProjectId,string destinationProjectId)
    {
        var runMap=new Dictionary<string,string>(StringComparer.Ordinal);var candidateMap=new Dictionary<string,string>(StringComparer.Ordinal);
        var savedMap=new Dictionary<string,string>(StringComparer.Ordinal);var versionMap=new Dictionary<string,string>(StringComparer.Ordinal);
        foreach(var run in conn.Query<dynamic>("SELECT * FROM SchedulingRuns WHERE ProjectId=@P",new { P=sourceProjectId },tx))
        {
            var id=Guid.NewGuid().ToString();runMap[(string)run.Id]=id;
            conn.Execute(@"INSERT INTO SchedulingRuns(Id,ProjectId,CreatedAt,CompletedAt,Status,CandidateCount,TimeLimitSeconds,DiversityLevel,RandomSeed,
                ExistingTimetableRetentionRate,PreferenceWeight,SnapshotJson,SnapshotSchemaVersion,SelectedCandidateId,SavedTimetableId)
                VALUES(@Id,@P,@Created,@Completed,@Status,@Count,@Limit,@Diversity,@Seed,@Retention,@Weight,@Snapshot,@Schema,NULL,NULL)",new { Id=id,P=destinationProjectId,
                    Created=(string)run.CreatedAt,Completed=(string?)run.CompletedAt,Status=(string)run.Status,Count=(long)run.CandidateCount,Limit=(long)run.TimeLimitSeconds,
                    Diversity=(long)run.DiversityLevel,Seed=(long)run.RandomSeed,Retention=(double)run.ExistingTimetableRetentionRate,Weight=(double)run.PreferenceWeight,
                    Snapshot=(string)run.SnapshotJson,Schema=(long)run.SnapshotSchemaVersion },tx);
            foreach(var log in conn.Query<dynamic>("SELECT * FROM SchedulingRunLogs WHERE RunId=@Id",new { Id=(string)run.Id },tx))
                conn.Execute("INSERT INTO SchedulingRunLogs VALUES(@Id,@Run,@Created,@Level,@Message,@Sequence)",new { Id=Guid.NewGuid().ToString(),Run=id,Created=(string)log.CreatedAt,Level=(string)log.Level,Message=(string)log.Message,Sequence=(long)log.Sequence },tx);
            foreach(var candidate in conn.Query<dynamic>("SELECT * FROM SchedulingCandidates WHERE RunId=@Id",new { Id=(string)run.Id },tx))
            {
                var cid=Guid.NewGuid().ToString();candidateMap[(string)candidate.Id]=cid;
                conn.Execute(@"INSERT INTO SchedulingCandidates(Id,ProjectId,RunId,Rank,TotalScore,LunchPeriodsJson)
                    VALUES(@Id,@Project,@Run,@Rank,@Total,@Lunch)",new { Id=cid,Project=destinationProjectId,Run=id,Rank=(long)candidate.Rank,Total=(double)candidate.TotalScore,Lunch=(string)candidate.LunchPeriodsJson },tx);
                conn.Execute("INSERT INTO SchedulingCandidateScores SELECT @NewId,Metric,Score FROM SchedulingCandidateScores WHERE CandidateId=@OldId",new { NewId=cid,OldId=(string)candidate.Id },tx);
                foreach(var a in conn.Query<dynamic>("SELECT * FROM SchedulingCandidateAssignments WHERE CandidateId=@Id",new { Id=(string)candidate.Id },tx))
                {
                    var refs=MapClonedAssignmentReferences(conn,tx,sourceProjectId,destinationProjectId,(string)a.CourseSectionId,(string?)a.CourseBlockId,(string)a.RoomId);
                    conn.Execute(@"INSERT INTO SchedulingCandidateAssignments VALUES(@Candidate,@Assignment,@Sequence,@Project,@Section,@Block,@Day,@Period,@Room)",new { Candidate=cid,Assignment=(string)a.AssignmentId,Sequence=(long)a.Sequence,Project=destinationProjectId,refs.Section,refs.Block,Day=(long)a.Day,Period=(long)a.Period,refs.Room },tx);
                }
            }
        }
        foreach(var saved in conn.Query<dynamic>("SELECT * FROM SavedTimetables WHERE ProjectId=@P",new { P=sourceProjectId },tx))
        {
            var sid=Guid.NewGuid().ToString();savedMap[(string)saved.Id]=sid;
            conn.Execute(@"INSERT INTO SavedTimetables(Id,ProjectId,Name,NameKey,CreatedAt,UpdatedAt,CurrentVersionId)
                VALUES(@Id,@P,@Name,@Key,@Created,@Updated,NULL)",new { Id=sid,P=destinationProjectId,Name=(string)saved.Name,Key=NameKey((string)saved.Name),Created=(string)saved.CreatedAt,Updated=(string)saved.UpdatedAt },tx);
            foreach(var version in conn.Query<dynamic>("SELECT * FROM TimetableVersions WHERE SavedTimetableId=@Id ORDER BY Version",new { Id=(string)saved.Id },tx))
            {
                var vid=Guid.NewGuid().ToString();versionMap[(string)version.Id]=vid;
                var source=(string?)version.SourceCandidateId;var mappedSource=!string.IsNullOrWhiteSpace(source)&&candidateMap.TryGetValue(source,out var c)?c:null;
                conn.Execute(@"INSERT INTO TimetableVersions(Id,ProjectId,SavedTimetableId,Version,CreatedAt,SourceCandidateId,SnapshotJson,SnapshotSchemaVersion,LunchPeriodsJson)
                    VALUES(@Id,@Project,@Saved,@Version,@Created,@Source,@Snapshot,@Schema,@Lunch)",new { Id=vid,Project=destinationProjectId,Saved=sid,Version=(long)version.Version,Created=(string)version.CreatedAt,Source=mappedSource,Snapshot=(string?)version.SnapshotJson,Schema=(long)version.SnapshotSchemaVersion,Lunch=(string?)version.LunchPeriodsJson },tx);
                foreach(var a in conn.Query<dynamic>("SELECT * FROM TimetableVersionAssignments WHERE TimetableVersionId=@Id",new { Id=(string)version.Id },tx))
                {
                    var refs=MapClonedAssignmentReferences(conn,tx,sourceProjectId,destinationProjectId,(string)a.CourseSectionId,(string?)a.CourseBlockId,(string)a.RoomId);
                    conn.Execute(@"INSERT INTO TimetableVersionAssignments
                        (TimetableVersionId,AssignmentId,Sequence,ProjectId,CourseSectionId,CourseBlockId,Day,Period,RoomId)
                        VALUES(@V,@A,@Sequence,@P,@S,@B,@Day,@Period,@R)",new { V=vid,A=(string)a.AssignmentId,Sequence=(long)a.Sequence,P=destinationProjectId,S=refs.Section,B=refs.Block,Day=(long)a.Day,Period=(long)a.Period,R=refs.Room },tx);
                    foreach(var slot in conn.Query<dynamic>(@"SELECT * FROM TimetableVersionAssignmentSlots
                        WHERE TimetableVersionId=@V AND AssignmentId=@A ORDER BY SlotSequence",new { V=(string)version.Id,A=(string)a.AssignmentId },tx))
                        conn.Execute(@"INSERT INTO TimetableVersionAssignmentSlots
                            (TimetableVersionId,AssignmentId,SlotSequence,ProjectId,Day,Period,RoomId)
                            VALUES(@V,@A,@Sequence,@P,@Day,@Period,@Room)",new { V=vid,A=(string)a.AssignmentId,Sequence=(long)slot.SlotSequence,P=destinationProjectId,Day=(long)slot.Day,Period=(long)slot.Period,Room=(string)slot.RoomId },tx);
                }
                conn.Execute("INSERT INTO TimetableVersionCrossLinks SELECT @NewId,AssignmentAId,AssignmentBId,CreatedAt FROM TimetableVersionCrossLinks WHERE TimetableVersionId=@OldId",new { NewId=vid,OldId=(string)version.Id },tx);
            }
            var current=(string?)saved.CurrentVersionId;if(!string.IsNullOrWhiteSpace(current)&&versionMap.TryGetValue(current,out var mapped)) conn.Execute("UPDATE SavedTimetables SET CurrentVersionId=@V WHERE Id=@Id",new { V=mapped,Id=sid },tx);
            conn.Execute("INSERT INTO SavedTimetableActivities SELECT lower(hex(randomblob(16))),@NewId,CreatedAt,Category,Description,RouteKey FROM SavedTimetableActivities WHERE SavedTimetableId=@OldId",new { NewId=sid,OldId=(string)saved.Id },tx);
        }
        foreach(var pair in runMap)
        {
            var old=conn.QueryFirst<dynamic>("SELECT SelectedCandidateId,SavedTimetableId FROM SchedulingRuns WHERE Id=@Id",new { Id=pair.Key },tx);
            var selected=(string?)old.SelectedCandidateId;var saved=(string?)old.SavedTimetableId;
            conn.Execute("UPDATE SchedulingRuns SET SelectedCandidateId=@C,SavedTimetableId=@S WHERE Id=@Id",new { C=!string.IsNullOrWhiteSpace(selected)&&candidateMap.TryGetValue(selected,out var mc)?mc:null,S=!string.IsNullOrWhiteSpace(saved)&&savedMap.TryGetValue(saved,out var ms)?ms:null,Id=pair.Value },tx);
        }
        var finalized=conn.QueryFirstOrDefault<string>("SELECT TimetableVersionId FROM FinalizedTimetables WHERE ProjectId=@P",new { P=sourceProjectId },tx);
        if(!string.IsNullOrWhiteSpace(finalized)&&versionMap.TryGetValue(finalized,out var fv)) conn.Execute("INSERT INTO FinalizedTimetables VALUES(@P,@V,@Now)",new { P=destinationProjectId,V=fv,Now=DateTime.UtcNow.ToString("O") },tx);
    }

    private static (string Section,string? Block,string Room) MapClonedAssignmentReferences(SqliteConnection conn,SqliteTransaction tx,string sourceProjectId,string destinationProjectId,string sourceSectionId,string? sourceBlockId,string roomId)
    {
        var source=conn.QueryFirst<dynamic>(@"SELECT c.CourseCode,s.Section FROM ProjectCourseSections s JOIN ProjectCourses c ON c.ProjectId=s.ProjectId AND c.ProjectCourseId=s.ProjectCourseId WHERE s.ProjectId=@P AND s.CourseSectionId=@S",new { P=sourceProjectId,S=sourceSectionId },tx);
        var section=conn.QueryFirst<string>(@"SELECT s.CourseSectionId FROM ProjectCourseSections s JOIN ProjectCourses c ON c.ProjectId=s.ProjectId AND c.ProjectCourseId=s.ProjectCourseId WHERE s.ProjectId=@P AND c.CourseCode=@C AND s.Section=@Section",new { P=destinationProjectId,C=(string)source.CourseCode,Section=(long)source.Section },tx);
        string? block=null;if(!string.IsNullOrWhiteSpace(sourceBlockId))
        {
            var order=conn.QueryFirstOrDefault<long?>("SELECT BlockOrder FROM ProjectCourseBlocks WHERE ProjectId=@P AND CourseBlockId=@B",new { P=sourceProjectId,B=sourceBlockId },tx);
            if(order.HasValue) block=conn.QueryFirstOrDefault<string>("SELECT CourseBlockId FROM ProjectCourseBlocks WHERE ProjectId=@P AND CourseSectionId=@S AND BlockOrder=@O",new { P=destinationProjectId,S=section,O=order.Value },tx);
        }
        return(section,block,roomId);
    }

    private static string NameKey(string name) => name.Trim().ToLowerInvariant();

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

        var courses = LoadNormalizedCourses(conn, projectId);
        var profs = conn.Query<dynamic>("SELECT ProfessorId,Name,IsActive FROM Professors WHERE ProjectId=@ProjectId AND DeletedAt IS NULL",new { ProjectId=projectId })
            .Select(p=>new Professor { Id=(string)p.ProfessorId,Name=(string)p.Name,IsActive=(long)p.IsActive!=0,
                UnavailableSlots=conn.Query<TimeSlot>("SELECT Day,Period FROM ProfessorTimePreferences WHERE ProjectId=@P AND ProfessorId=@Id AND State='UNAVAILABLE'",new { P=projectId,Id=(string)p.ProfessorId }).ToList() }).ToList();
        var rooms = conn.Query<dynamic>("SELECT RoomId AS Id,Name,IsLab,COALESCE(Capacity,0) AS Capacity,IsImportedFromExcel,UnavailableSlotsJson FROM Rooms WHERE ProjectId=@ProjectId AND DeletedAt IS NULL",new { ProjectId=projectId })
            .Select(row => new Room { Id=(string)row.Id, Name=(string)row.Name, IsLab=(long)row.IsLab!=0,
                Capacity=(int)(long)row.Capacity, IsImportedFromExcel=(long)row.IsImportedFromExcel!=0,
                UnavailableSlots=DeserializeList<TimeSlot>((string)row.UnavailableSlotsJson) }).ToList();
        var crosses = conn.Query<dynamic>("SELECT CrossGroupId FROM ProjectCrossGroups WHERE ProjectId=@ProjectId",new { ProjectId=projectId })
            .Select(g=>new CrossGroup { Id=(string)g.CrossGroupId,BaseIds=conn.Query<string>("SELECT BaseCourseId FROM ProjectCrossGroupMembers WHERE ProjectId=@P AND CrossGroupId=@Id",new { P=projectId,Id=(string)g.CrossGroupId }).ToList() }).ToList();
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
    /// Professor time preferences belong to those inputs, so stale rows must be
    /// removed in the same transaction as the replacement.
    /// </summary>
    public void ReplaceProjectInputFromExcel(AppData data, string projectId)
    {
        using var conn = Open();
        if (!ProjectExists(conn, projectId))
            throw new InvalidOperationException("저장할 프로젝트를 찾을 수 없습니다.");

        using var tx = conn.BeginTransaction();
        try
        {
            conn.Execute("DELETE FROM ProfessorTimePreferences WHERE ProjectId = @ProjectId;",
                new { ProjectId = projectId }, tx);
            SaveAll(conn, tx, data, projectId);
            foreach (var professor in data.Professors)
            {
                for (var day = 0; day < 5; day++)
                {
                    for (var period = 1; period <= 9; period++)
                    {
                        conn.Execute(@"INSERT INTO ProfessorTimePreferences (ProjectId, ProfessorId, Day, Period, State)
                                       VALUES (@ProjectId, @ProfessorId, @Day, @Period, @State)",
                            new
                            {
                                ProjectId = projectId,
                                ProfessorId = professor.Id,
                                Day = day,
                                Period = period,
                                State = ProjectInputState.Available,
                            }, tx);
                    }
                }
            }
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
        if(data.Courses.GroupBy(c=>(c.Id,c.Section)).Any(g=>g.Count()>1))
            throw new InvalidOperationException("같은 과목과 분반이 중복되었습니다.");
        var now=DateTime.UtcNow.ToString("O");
        conn.Execute(@"UPDATE Professors SET DeletedAt=@Now,UpdatedAt=@Now WHERE ProjectId=@ProjectId;
                       UPDATE Rooms SET DeletedAt=@Now,UpdatedAt=@Now WHERE ProjectId=@ProjectId;
                       UPDATE ProjectCourses SET DeletedAt=@Now,UpdatedAt=@Now WHERE ProjectId=@ProjectId;
                       UPDATE ProjectCourseSections SET DeletedAt=@Now,UpdatedAt=@Now WHERE ProjectId=@ProjectId;
                       UPDATE ProjectCourseBlocks SET DeletedAt=@Now,UpdatedAt=@Now WHERE ProjectId=@ProjectId;",new { ProjectId=projectId,Now=now },tx);
        foreach(var p in data.Professors)
            conn.Execute(@"INSERT INTO Professors(ProjectId,ProfessorId,Name,IsActive,UpdatedAt,DeletedAt) VALUES(@P,@Id,@Name,@IsActive,@Now,NULL)
                ON CONFLICT(ProjectId,ProfessorId) DO UPDATE SET Name=excluded.Name,IsActive=excluded.IsActive,UpdatedAt=excluded.UpdatedAt,DeletedAt=NULL",
                new { P=projectId,p.Id,p.Name,IsActive=p.IsActive?1:0,Now=now },tx);
        foreach(var r in data.Rooms)
            conn.Execute(@"INSERT INTO Rooms(ProjectId,RoomId,Name,IsLab,Capacity,IsImportedFromExcel,UnavailableSlotsJson,UpdatedAt,DeletedAt)
                VALUES(@P,@Id,@Name,@Lab,@Capacity,@Imported,@UnavailableSlotsJson,@Now,NULL)
                ON CONFLICT(ProjectId,RoomId) DO UPDATE SET Name=excluded.Name,IsLab=excluded.IsLab,Capacity=excluded.Capacity,
                    IsImportedFromExcel=excluded.IsImportedFromExcel,UnavailableSlotsJson=excluded.UnavailableSlotsJson,UpdatedAt=excluded.UpdatedAt,DeletedAt=NULL",
                new { P=projectId,r.Id,r.Name,Lab=r.IsLab?1:0,Capacity=r.Capacity>0?r.Capacity:(int?)null,Imported=r.IsImportedFromExcel?1:0,
                    UnavailableSlotsJson=JsonSerializer.Serialize(r.UnavailableSlots),Now=now },tx);
        conn.Execute(@"DELETE FROM ProfessorTimePreferences WHERE ProjectId=@P AND ProfessorId IN
            (SELECT ProfessorId FROM Professors WHERE ProjectId=@P AND DeletedAt IS NOT NULL)",new { P=projectId },tx);
        SyncProjectCourseStructure(conn, tx, projectId, data.Courses);
        conn.Execute("DELETE FROM ProjectCrossGroups WHERE ProjectId=@ProjectId; DELETE FROM ProjectRetakeScenarios WHERE ProjectId=@ProjectId",new { ProjectId=projectId },tx);
        foreach (var g in data.CrossGroups)
        {
            conn.Execute("INSERT INTO ProjectCrossGroups(ProjectId,CrossGroupId,UpdatedAt) VALUES(@P,@Id,@Now)",new { P=projectId,g.Id,Now=now },tx);
            foreach(var baseId in g.BaseIds.Distinct(StringComparer.Ordinal))
                conn.Execute("INSERT INTO ProjectCrossGroupMembers(ProjectId,CrossGroupId,BaseCourseId) VALUES(@P,@Id,@BaseId)",new { P=projectId,g.Id,BaseId=baseId },tx);
        }

        foreach (var r in data.RetakeScenarios)
            conn.Execute(@"INSERT INTO ProjectRetakeScenarios (ProjectId, CurrentGrade, RetakeBaseId)
                           VALUES (@ProjectId, @CurrentGrade, @RetakeBaseId)",
                new { ProjectId = projectId, r.CurrentGrade, r.RetakeBaseId }, tx);

        conn.Execute(
            @"INSERT INTO ProjectSettings(ProjectId,SchedulePolicyJson,UpdatedAt) VALUES(@ProjectId,@SchedulePolicyJson,@Now)
              ON CONFLICT(ProjectId) DO UPDATE SET SchedulePolicyJson=excluded.SchedulePolicyJson,UpdatedAt=excluded.UpdatedAt",
            new { ProjectId = projectId, SchedulePolicyJson = JsonSerializer.Serialize(data.SchedulePolicy),Now=now },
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
                ? policy with
                {
                    AcademicLevels = AcademicLevels.Normalize(policy.AcademicLevels).ToList(),
                    NextAcademicLevelId = Math.Max(
                        policy.NextAcademicLevelId,
                        AcademicLevels.GradeValues(policy.AcademicLevels).DefaultIfEmpty(5).Max() + 1),
                }
                : SchedulePolicy.Default;
        }
        catch (JsonException)
        {
            return SchedulePolicy.Default;
        }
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

    public List<SavedTimetableRecord> LoadSavedTimetables(string projectId = LegacyProjectId)
    {
        using var conn = Open();
        return conn.Query<dynamic>(@"SELECT s.*,v.SnapshotJson,v.SnapshotSchemaVersion,v.LunchPeriodsJson FROM SavedTimetables s
                LEFT JOIN TimetableVersions v ON v.Id=s.CurrentVersionId WHERE s.ProjectId=@P ORDER BY s.UpdatedAt DESC,s.CreatedAt DESC",new { P=projectId })
            .Select(s=>
            {
                var versionId=(string?)s.CurrentVersionId;
                var assignments=string.IsNullOrWhiteSpace(versionId)?new List<TimetableAssignmentRow>():LoadVersionAssignmentRows(conn,versionId!);
                return new SavedTimetableRecord((string)s.Id,(string)s.Name,DateTime.Parse((string)s.CreatedAt),assignments,
                    string.IsNullOrWhiteSpace(versionId)?Array.Empty<SavedManualCrossLinkRow>():LoadVersionCrossLinks(conn,versionId!),
                    ReadSnapshot((string?)s.SnapshotJson,(long?)s.SnapshotSchemaVersion),string.IsNullOrWhiteSpace((string?)s.LunchPeriodsJson)?null:JsonSerializer.Deserialize<Dictionary<int,int>>((string)s.LunchPeriodsJson),
                    DateTime.Parse((string)s.UpdatedAt));
            }).ToList();
    }

    private static List<TimetableAssignmentRow> LoadVersionAssignmentRows(SqliteConnection conn,string versionId) =>
        conn.Query<dynamic>(@"SELECT a.AssignmentId,slot.Day,slot.Period,slot.RoomId,c.CourseCode
            FROM TimetableVersionAssignments a JOIN ProjectCourseSections s ON s.ProjectId=a.ProjectId AND s.CourseSectionId=a.CourseSectionId
            JOIN ProjectCourses c ON c.ProjectId=s.ProjectId AND c.ProjectCourseId=s.ProjectCourseId
            JOIN TimetableVersionAssignmentSlots slot ON slot.TimetableVersionId=a.TimetableVersionId AND slot.AssignmentId=a.AssignmentId
            WHERE a.TimetableVersionId=@V ORDER BY slot.SlotSequence",new { V=versionId })
        .Select(a=>new TimetableAssignmentRow((string)a.CourseCode,(int)(long)a.Day,(int)(long)a.Period,(string)a.RoomId,(string)a.AssignmentId)).ToList();

    private static IReadOnlyList<SavedManualCrossLinkRow> LoadVersionCrossLinks(SqliteConnection conn,string versionId)
    {
        return conn.Query<dynamic>(@"SELECT x.AssignmentAId,x.AssignmentBId,
            aslot.Day AS ADay,aslot.Period AS APeriod,aslot.RoomId AS ARoom,ca.CourseCode AS ACourse,ca.Grade AS AGrade,sa.Section AS ASection,
            bslot.Day AS BDay,bslot.Period AS BPeriod,bslot.RoomId AS BRoom,cb.CourseCode AS BCourse,cb.Grade AS BGrade,sb.Section AS BSection
            FROM TimetableVersionCrossLinks x
            JOIN TimetableVersionAssignments aa ON aa.TimetableVersionId=x.TimetableVersionId AND aa.AssignmentId=x.AssignmentAId
            JOIN TimetableVersionAssignmentSlots aslot ON aslot.TimetableVersionId=aa.TimetableVersionId AND aslot.AssignmentId=aa.AssignmentId
                AND aslot.SlotSequence=(SELECT MIN(s.SlotSequence) FROM TimetableVersionAssignmentSlots s WHERE s.TimetableVersionId=aa.TimetableVersionId AND s.AssignmentId=aa.AssignmentId)
            JOIN ProjectCourseSections sa ON sa.ProjectId=aa.ProjectId AND sa.CourseSectionId=aa.CourseSectionId
            JOIN ProjectCourses ca ON ca.ProjectId=sa.ProjectId AND ca.ProjectCourseId=sa.ProjectCourseId
            JOIN TimetableVersionAssignments ab ON ab.TimetableVersionId=x.TimetableVersionId AND ab.AssignmentId=x.AssignmentBId
            JOIN TimetableVersionAssignmentSlots bslot ON bslot.TimetableVersionId=ab.TimetableVersionId AND bslot.AssignmentId=ab.AssignmentId
                AND bslot.SlotSequence=(SELECT MIN(s.SlotSequence) FROM TimetableVersionAssignmentSlots s WHERE s.TimetableVersionId=ab.TimetableVersionId AND s.AssignmentId=ab.AssignmentId)
            JOIN ProjectCourseSections sb ON sb.ProjectId=ab.ProjectId AND sb.CourseSectionId=ab.CourseSectionId
            JOIN ProjectCourses cb ON cb.ProjectId=sb.ProjectId AND cb.ProjectCourseId=sb.ProjectCourseId
            WHERE x.TimetableVersionId=@V",new { V=versionId }).Select(x=>new SavedManualCrossLinkRow(
                (string)x.ACourse,(int)(long)x.AGrade,((long)x.ASection).ToString(),(int)(long)x.ADay,(int)(long)x.APeriod,(string)x.ARoom,
                (string)x.BCourse,(int)(long)x.BGrade,((long)x.BSection).ToString(),(int)(long)x.BDay,(int)(long)x.BPeriod,(string)x.BRoom,
                "HC11_ONLY_EXCEPTION",(string)x.AssignmentAId,(string)x.AssignmentBId)).ToList();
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
            throw new ArgumentException("교수 시간 데이터가 올바른 프로젝트, 교수 또는 상태를 사용하지 않습니다.", nameof(preferences));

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
        var now=DateTime.UtcNow.ToString("O");
        foreach (var course in courses)
        {
            var courseId = $"{projectId}:course:{course.Id}";
            var sectionId = $"{courseId}:section:{course.Section}";
            conn.Execute(@"INSERT INTO ProjectCourses(ProjectId,ProjectCourseId,CourseCode,Name,Grade,CourseType,Department,UpdatedAt,DeletedAt)
                VALUES(@P,@Id,@Legacy,@Name,@Grade,@Type,@Department,@Now,NULL)
                ON CONFLICT(ProjectId,ProjectCourseId) DO UPDATE SET Name=excluded.Name,Grade=excluded.Grade,CourseType=excluded.CourseType,
                    Department=excluded.Department,UpdatedAt=excluded.UpdatedAt,DeletedAt=NULL",
                new { P=projectId,Id=courseId,Legacy=course.Id,course.Name,Grade=Math.Clamp(course.Grade,1,6),Type=course.CourseType,course.Department,Now=now },tx);
            conn.Execute(@"INSERT INTO ProjectCourseSections(ProjectId,CourseSectionId,ProjectCourseId,Section,HoursPerWeek,Enrollment,IsFixed,IsSchoolFixed,SchoolFixedTargetGrade,UnavailableRoomRule,UpdatedAt,DeletedAt)
                VALUES(@P,@Id,@CourseId,@Section,@Hours,@Enrollment,@Fixed,@SchoolFixed,@Target,@UnavailableRoomRule,@Now,NULL)
                ON CONFLICT(ProjectId,CourseSectionId) DO UPDATE SET HoursPerWeek=excluded.HoursPerWeek,Enrollment=excluded.Enrollment,
                    IsFixed=excluded.IsFixed,IsSchoolFixed=excluded.IsSchoolFixed,SchoolFixedTargetGrade=excluded.SchoolFixedTargetGrade,
                    UnavailableRoomRule=excluded.UnavailableRoomRule,UpdatedAt=excluded.UpdatedAt,DeletedAt=NULL",
                new { P=projectId,Id=sectionId,CourseId=courseId,course.Section,Hours=Math.Max(1,course.HoursPerWeek),Enrollment=course.ExpectedEnrollment,
                    Fixed=course.IsFixed?1:0,SchoolFixed=course.IsSchoolFixed?1:0,Target=course.SchoolFixedTargetGrade is >=1 and <=6?course.SchoolFixedTargetGrade:(int?)null,
                    UnavailableRoomRule=(int)course.UnavailableRoomRule,Now=now },tx);
            conn.Execute("DELETE FROM ProjectCourseSectionProfessors WHERE ProjectId=@P AND CourseSectionId=@S; DELETE FROM ProjectCourseSectionRooms WHERE ProjectId=@P AND CourseSectionId=@S; DELETE FROM ProjectCourseSectionFixedSlots WHERE ProjectId=@P AND CourseSectionId=@S",new { P=projectId,S=sectionId },tx);
            AddCurrentProfessorLink(conn,tx,projectId,sectionId,course.ProfessorId,true);
            foreach(var id in course.CoteachProfs.Distinct(StringComparer.Ordinal)) AddCurrentProfessorLink(conn,tx,projectId,sectionId,id,false);
            foreach(var id in course.FixedRooms.Distinct(StringComparer.Ordinal)) AddCurrentRoomLink(conn,tx,projectId,sectionId,id,"FIXED");
            foreach(var id in course.UnavailableRooms.Distinct(StringComparer.Ordinal)) AddCurrentRoomLink(conn,tx,projectId,sectionId,id,"UNAVAILABLE");
            foreach(var slot in course.FixedSlots.Distinct()) if(slot.Day is >=0 and <=6 && slot.Period is >=1 and <=24)
                conn.Execute("INSERT INTO ProjectCourseSectionFixedSlots VALUES(@P,@S,@D,@Period)",new { P=projectId,S=sectionId,D=slot.Day,slot.Period },tx);
            IReadOnlyList<int> blocks = course.BlockStructure.Count == 0 && course.HoursPerWeek > 0
                ? new[] { course.HoursPerWeek }
                : course.BlockStructure;
            for (var index = 0; index < blocks.Count; index++)
                conn.Execute(@"INSERT INTO ProjectCourseBlocks(ProjectId,CourseBlockId,CourseSectionId,BlockOrder,PeriodCount,UpdatedAt,DeletedAt)
                    VALUES(@P,@Id,@S,@Order,@Count,@Now,NULL) ON CONFLICT(ProjectId,CourseBlockId) DO UPDATE SET
                    CourseSectionId=excluded.CourseSectionId,BlockOrder=excluded.BlockOrder,PeriodCount=excluded.PeriodCount,UpdatedAt=excluded.UpdatedAt,DeletedAt=NULL",
                    new { P=projectId,Id=$"{sectionId}:block:{index+1}",S=sectionId,Order=index+1,Count=Math.Max(1,blocks[index]),Now=now },tx);
        }
    }

    private static List<Course> LoadNormalizedCourses(SqliteConnection conn,string projectId)
    {
        return conn.Query<dynamic>(@"SELECT c.CourseCode,c.Name,c.Grade,c.CourseType,c.Department,s.CourseSectionId,s.Section,
                s.HoursPerWeek,s.Enrollment,s.IsFixed,s.IsSchoolFixed,s.SchoolFixedTargetGrade,s.UnavailableRoomRule
            FROM ProjectCourses c JOIN ProjectCourseSections s ON s.ProjectId=c.ProjectId AND s.ProjectCourseId=c.ProjectCourseId
            WHERE c.ProjectId=@P AND c.DeletedAt IS NULL AND s.DeletedAt IS NULL ORDER BY c.CourseCode,s.Section",new { P=projectId })
            .Select(r=>
            {
                var sid=(string)r.CourseSectionId;
                return new Course { Id=(string)r.CourseCode,Name=(string)r.Name,Grade=(int)(long)r.Grade,CourseType=(string)r.CourseType,
                    Department=(string)r.Department,Section=(int)(long)r.Section,HoursPerWeek=(int)(long)r.HoursPerWeek,
                    ExpectedEnrollment=(int?)(long?)r.Enrollment,IsFixed=(long)r.IsFixed!=0,IsSchoolFixed=(long)r.IsSchoolFixed!=0,
                    SchoolFixedTargetGrade=(int?)((long?)r.SchoolFixedTargetGrade)??0,
                    UnavailableRoomRule=(CourseUnavailableRoomRule)(long)r.UnavailableRoomRule,
                    ProfessorId=conn.QueryFirstOrDefault<string>("SELECT ProfessorId FROM ProjectCourseSectionProfessors WHERE ProjectId=@P AND CourseSectionId=@S AND IsPrimary=1",new { P=projectId,S=sid })??"",
                    CoteachProfs=conn.Query<string>("SELECT ProfessorId FROM ProjectCourseSectionProfessors WHERE ProjectId=@P AND CourseSectionId=@S AND IsPrimary=0",new { P=projectId,S=sid }).ToList(),
                    FixedRooms=conn.Query<string>("SELECT RoomId FROM ProjectCourseSectionRooms WHERE ProjectId=@P AND CourseSectionId=@S AND RelationType='FIXED'",new { P=projectId,S=sid }).ToList(),
                    UnavailableRooms=conn.Query<string>("SELECT RoomId FROM ProjectCourseSectionRooms WHERE ProjectId=@P AND CourseSectionId=@S AND RelationType='UNAVAILABLE'",new { P=projectId,S=sid }).ToList(),
                    FixedSlots=conn.Query<TimeSlot>("SELECT Day,Period FROM ProjectCourseSectionFixedSlots WHERE ProjectId=@P AND CourseSectionId=@S ORDER BY Day,Period",new { P=projectId,S=sid }).ToList(),
                    BlockStructure=conn.Query<int>("SELECT PeriodCount FROM ProjectCourseBlocks WHERE ProjectId=@P AND CourseSectionId=@S AND DeletedAt IS NULL ORDER BY BlockOrder",new { P=projectId,S=sid }).ToList() };
            }).ToList();
    }

    private static void AddCurrentProfessorLink(SqliteConnection conn,SqliteTransaction tx,string projectId,string sectionId,string? professorId,bool primary)
    {
        if(string.IsNullOrWhiteSpace(professorId) || conn.QueryFirst<long>("SELECT COUNT(*) FROM Professors WHERE ProjectId=@P AND ProfessorId=@Id AND DeletedAt IS NULL AND IsActive=1",new { P=projectId,Id=professorId },tx)==0)return;
        conn.Execute("INSERT OR IGNORE INTO ProjectCourseSectionProfessors VALUES(@P,@S,@Id,@Primary)",new { P=projectId,S=sectionId,Id=professorId,Primary=primary?1:0 },tx);
    }

    private static void AddCurrentRoomLink(SqliteConnection conn,SqliteTransaction tx,string projectId,string sectionId,string? roomId,string type)
    {
        if(string.IsNullOrWhiteSpace(roomId) || conn.QueryFirst<long>("SELECT COUNT(*) FROM Rooms WHERE ProjectId=@P AND RoomId=@Id AND DeletedAt IS NULL",new { P=projectId,Id=roomId },tx)==0)return;
        conn.Execute("INSERT OR IGNORE INTO ProjectCourseSectionRooms VALUES(@P,@S,@Id,@Type)",new { P=projectId,S=sectionId,Id=roomId,Type=type },tx);
    }

    private static void InsertCurrentVersionAssignment(SqliteConnection conn,SqliteTransaction tx,string versionId,string projectId,int sequence,TimetableAssignmentRow row)
    {
        var refs=ResolveCurrentAssignmentReferences(conn,tx,projectId,row.CourseId,row.RoomId,row.AssignmentId);
        var assignmentId=NormalizeAssignmentId(row.AssignmentId,row.CourseId,sequence);
        var existing=conn.QueryFirstOrDefault<dynamic>(@"SELECT CourseSectionId,CourseBlockId FROM TimetableVersionAssignments
            WHERE TimetableVersionId=@V AND AssignmentId=@A",new { V=versionId,A=assignmentId },tx);
        if(existing is null)
        {
            conn.Execute(@"INSERT INTO TimetableVersionAssignments(TimetableVersionId,AssignmentId,Sequence,ProjectId,CourseSectionId,CourseBlockId,Day,Period,RoomId)
                VALUES(@V,@A,@Sequence,@P,@S,@B,@Day,@Period,@Room)",new { V=versionId,A=assignmentId,Sequence=sequence,
                    P=projectId,S=refs.SectionId,B=refs.BlockId,row.Day,row.Period,Room=refs.RoomId },tx);
        }
        else if(!string.Equals((string)existing.CourseSectionId,refs.SectionId,StringComparison.Ordinal)
            || !string.Equals((string?)existing.CourseBlockId,refs.BlockId,StringComparison.Ordinal))
        {
            throw new InvalidOperationException($"배정 ID '{assignmentId}'가 서로 다른 수업 블록에 사용되었습니다.");
        }
        conn.Execute(@"INSERT INTO TimetableVersionAssignmentSlots(TimetableVersionId,AssignmentId,SlotSequence,ProjectId,Day,Period,RoomId)
            VALUES(@V,@A,@Sequence,@P,@Day,@Period,@Room)",new { V=versionId,A=assignmentId,Sequence=sequence,P=projectId,row.Day,row.Period,Room=refs.RoomId },tx);
    }

    private static (string SectionId,string? BlockId,string RoomId) ResolveCurrentAssignmentReferences(SqliteConnection conn,SqliteTransaction tx,string projectId,string courseId,string roomId,string? assignmentId)
    {
        var sections=conn.Query<dynamic>(@"SELECT s.CourseSectionId,s.Section,p.ProfessorId FROM ProjectCourseSections s
            JOIN ProjectCourses c ON c.ProjectId=s.ProjectId AND c.ProjectCourseId=s.ProjectCourseId
            LEFT JOIN ProjectCourseSectionProfessors p ON p.ProjectId=s.ProjectId AND p.CourseSectionId=s.CourseSectionId AND p.IsPrimary=1
            WHERE c.ProjectId=@P AND c.CourseCode=@C ORDER BY s.DeletedAt IS NOT NULL,s.Section",new { P=projectId,C=courseId },tx).ToList();
        dynamic? selected=null;var parts=assignmentId?.Split('\u001f');
        if(parts is { Length:>=7 }&&parts[0]=="occ"&&int.TryParse(parts[2],out var section)) selected=sections.FirstOrDefault(s=>(long)s.Section==section&&((string?)s.ProfessorId??"")==parts[3]);
        selected??=sections.FirstOrDefault();
        if(selected is null)
        {
            var now=DateTime.UtcNow.ToString("O");var cid=$"{projectId}:snapshot-course:{courseId}";var placeholderSectionId=$"{cid}:section:1";
            conn.Execute(@"INSERT OR IGNORE INTO ProjectCourses(ProjectId,ProjectCourseId,CourseCode,Name,Grade,CourseType,Department,UpdatedAt,DeletedAt)
                VALUES(@P,@C,@Legacy,@Legacy,1,'SNAPSHOT','',@Now,@Now)",new { P=projectId,C=cid,Legacy=courseId,Now=now },tx);
            conn.Execute(@"INSERT OR IGNORE INTO ProjectCourseSections(ProjectId,CourseSectionId,ProjectCourseId,Section,HoursPerWeek,Enrollment,IsFixed,IsSchoolFixed,SchoolFixedTargetGrade,UpdatedAt,DeletedAt)
                VALUES(@P,@S,@C,1,1,NULL,0,0,NULL,@Now,@Now)",new { P=projectId,S=placeholderSectionId,C=cid,Now=now },tx);
            selected=new { CourseSectionId=placeholderSectionId };
        }
        var sid=(string)selected.CourseSectionId;
        var blocks=conn.Query<string>("SELECT CourseBlockId FROM ProjectCourseBlocks WHERE ProjectId=@P AND CourseSectionId=@S AND DeletedAt IS NULL ORDER BY BlockOrder",new { P=projectId,S=sid },tx).ToList();
        var resolvedRoom=string.IsNullOrWhiteSpace(roomId)?"UNASSIGNED":roomId.Trim();
        conn.Execute(@"INSERT OR IGNORE INTO Rooms(ProjectId,RoomId,Name,IsLab,Capacity,IsImportedFromExcel,UpdatedAt,DeletedAt)
            VALUES(@P,@R,@R,0,NULL,0,@Now,@Now)",new { P=projectId,R=resolvedRoom,Now=DateTime.UtcNow.ToString("O") },tx);
        return(sid,blocks.Count==1?blocks[0]:null,resolvedRoom);
    }



    public SavedTimetableRecord UpsertSavedTimetable(SavedTimetableRecord t, string projectId = LegacyProjectId)
    {
        using var conn = Open();
        using var tx = conn.BeginTransaction();
        var existing = conn.QueryFirstOrDefault<dynamic>(
            "SELECT CreatedAt,UpdatedAt,CurrentVersionId FROM SavedTimetables WHERE Id=@Id AND ProjectId=@ProjectId",
            new { t.Id, ProjectId = projectId }, tx);
        var createdAt = existing is null ? t.CreatedAt : DateTime.Parse((string)existing.CreatedAt);
        var isUnchanged = existing is not null && CurrentSnapshotMatches(conn, tx, (string?)existing.CurrentVersionId, t);
        var updatedAt = existing is null
            ? (t.UpdatedAt == default ? createdAt : t.UpdatedAt)
            : isUnchanged
                ? DateTime.Parse((string)existing.UpdatedAt)
                : DateTime.Now;

        if (isUnchanged)
        {
            conn.Execute(@"UPDATE SavedTimetables SET Name=@Name,NameKey=@NameKey WHERE Id=@Id AND ProjectId=@ProjectId",
                new { t.Id, ProjectId = projectId, t.Name, NameKey = NameKey(t.Name) }, tx);
            tx.Commit();
            return t with { CreatedAt = createdAt, UpdatedAt = updatedAt };
        }

        var sourceCandidateId = conn.QueryFirstOrDefault<string>(
            "SELECT SourceCandidateId FROM TimetableVersions WHERE SavedTimetableId = @SavedTimetableId ORDER BY Version DESC LIMIT 1",
            new { SavedTimetableId = t.Id }, tx);
        var nextVersion = conn.QueryFirstOrDefault<long?>(
            "SELECT MAX(Version) FROM TimetableVersions WHERE SavedTimetableId = @SavedTimetableId",
            new { SavedTimetableId = t.Id }, tx) ?? 0;
        var now=updatedAt.ToString("O");
        conn.Execute(@"INSERT INTO SavedTimetables(Id,ProjectId,Name,NameKey,CreatedAt,UpdatedAt,CurrentVersionId)
            VALUES(@Id,@P,@Name,@NameKey,@Created,@Now,NULL)
            ON CONFLICT(Id) DO UPDATE SET Name=excluded.Name,NameKey=excluded.NameKey,UpdatedAt=excluded.UpdatedAt",
            new { t.Id,P=projectId,t.Name,NameKey=NameKey(t.Name),Created=createdAt.ToString("O"),Now=now },tx);
        var versionId=Guid.NewGuid().ToString();
        conn.Execute(@"INSERT INTO TimetableVersions(Id,ProjectId,SavedTimetableId,Version,CreatedAt,SourceCandidateId,SnapshotJson,SnapshotSchemaVersion,LunchPeriodsJson)
            VALUES(@Id,@ProjectId,@Saved,@Version,@Now,@Source,@Snapshot,@Schema,@Lunch)",new { Id=versionId,ProjectId=projectId,Saved=t.Id,Version=nextVersion+1,Now=now,
                Source=sourceCandidateId,Snapshot=t.SnapshotJson,Schema=SnapshotSchemaVersion,Lunch=t.LunchPeriodsByDay==null?null:JsonSerializer.Serialize(t.LunchPeriodsByDay) },tx);
        for(var index=0;index<t.Assignments.Count;index++) InsertCurrentVersionAssignment(conn,tx,versionId,projectId,index,t.Assignments[index]);
        foreach(var link in t.ManualCrossLinks??Array.Empty<SavedManualCrossLinkRow>())
        {
            var a=link.SourceAssignmentId; var b=link.TargetAssignmentId;
            if(string.IsNullOrWhiteSpace(a)||string.IsNullOrWhiteSpace(b)) continue;
            var expectedCount=a==b?1:2;
            if(conn.QueryFirst<long>("SELECT COUNT(*) FROM TimetableVersionAssignments WHERE TimetableVersionId=@V AND AssignmentId IN (@A,@B)",new { V=versionId,A=a,B=b },tx)!=expectedCount) continue;
            var first=string.CompareOrdinal(a,b)<0?a:b;var second=first==a?b:a;
            conn.Execute("INSERT OR IGNORE INTO TimetableVersionCrossLinks VALUES(@V,@A,@B,@Now)",new { V=versionId,A=first,B=second,Now=now },tx);
        }
        conn.Execute("UPDATE SavedTimetables SET CurrentVersionId=@V WHERE Id=@Id",new { V=versionId,t.Id },tx);

        tx.Commit();
        return t with { CreatedAt = createdAt, UpdatedAt = updatedAt };
    }

    private static bool CurrentSnapshotMatches(
        SqliteConnection conn,
        SqliteTransaction tx,
        string? versionId,
        SavedTimetableRecord candidate)
    {
        if (string.IsNullOrWhiteSpace(versionId))
            return false;

        var current = conn.QueryFirst<dynamic>(
            "SELECT SnapshotJson,LunchPeriodsJson FROM TimetableVersions WHERE Id=@Id",
            new { Id = versionId }, tx);
        if (!string.Equals((string?)current.SnapshotJson, candidate.SnapshotJson, StringComparison.Ordinal))
            return false;

        var savedAssignments = LoadVersionAssignmentRows(conn, versionId)
            .OrderBy(row => row.AssignmentId)
            .ThenBy(row => row.Day)
            .ThenBy(row => row.Period)
            .ThenBy(row => row.RoomId)
            .ToList();
        var candidateAssignments = candidate.Assignments
            .OrderBy(row => row.AssignmentId)
            .ThenBy(row => row.Day)
            .ThenBy(row => row.Period)
            .ThenBy(row => row.RoomId)
            .ToList();
        if (!savedAssignments.SequenceEqual(candidateAssignments))
            return false;

        var savedLinks = LoadVersionCrossLinks(conn, versionId)
            .OrderBy(link => link.SourceAssignmentId)
            .ThenBy(link => link.TargetAssignmentId)
            .ToList();
        var candidateLinks = (candidate.ManualCrossLinks ?? Array.Empty<SavedManualCrossLinkRow>())
            .OrderBy(link => link.SourceAssignmentId)
            .ThenBy(link => link.TargetAssignmentId)
            .ToList();
        if (!savedLinks.SequenceEqual(candidateLinks))
            return false;

        var savedLunch = string.IsNullOrWhiteSpace((string?)current.LunchPeriodsJson)
            ? new Dictionary<int, int>()
            : JsonSerializer.Deserialize<Dictionary<int, int>>((string)current.LunchPeriodsJson) ?? new Dictionary<int, int>();
        var candidateLunch = candidate.LunchPeriodsByDay ?? new Dictionary<int, int>();
        return savedLunch.OrderBy(pair => pair.Key).SequenceEqual(candidateLunch.OrderBy(pair => pair.Key));
    }

    public void DeleteSavedTimetable(string id, string projectId = LegacyProjectId)
    {
        using var conn = Open();
        using var tx = conn.BeginTransaction();
        conn.Execute(@"DELETE FROM FinalizedTimetables WHERE ProjectId=@ProjectId AND TimetableVersionId IN
            (SELECT v.Id FROM TimetableVersions v WHERE v.SavedTimetableId=@Id)",
            new { Id = id, ProjectId = projectId }, tx);
        conn.Execute("UPDATE SchedulingRuns SET SavedTimetableId=NULL WHERE ProjectId=@ProjectId AND SavedTimetableId=@Id",
            new { Id = id, ProjectId = projectId }, tx);
        conn.Execute("DELETE FROM SavedTimetables WHERE Id = @Id AND ProjectId = @ProjectId",
            new { Id = id, ProjectId = projectId }, tx);
        tx.Commit();
    }

    public string? LoadFinalizedTimetableId(string projectId)
    {
        using var conn = Open();
        return conn.QueryFirstOrDefault<string>(
            @"SELECT v.SavedTimetableId FROM FinalizedTimetables f JOIN TimetableVersions v ON v.Id=f.TimetableVersionId
              WHERE f.ProjectId=@ProjectId",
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

        var versionId=conn.QueryFirstOrDefault<string>("SELECT CurrentVersionId FROM SavedTimetables WHERE Id=@Id AND ProjectId=@ProjectId",new { Id=savedTimetableId,ProjectId=projectId },tx);
        if(string.IsNullOrWhiteSpace(versionId)) throw new InvalidOperationException("확정할 시간표 버전이 없습니다.");
        var finalizedTimetableId = conn.QueryFirstOrDefault<string>(
            @"SELECT v.SavedTimetableId FROM FinalizedTimetables f JOIN TimetableVersions v ON v.Id=f.TimetableVersionId WHERE f.ProjectId=@ProjectId",
            new { ProjectId = projectId }, tx);
        if (string.Equals(finalizedTimetableId, savedTimetableId, StringComparison.Ordinal))
        {
            tx.Commit();
            return;
        }
        if (!string.IsNullOrWhiteSpace(finalizedTimetableId))
            throw new InvalidOperationException("이 프로젝트에는 이미 확정된 시간표가 있습니다.");

        conn.Execute(@"INSERT INTO FinalizedTimetables(ProjectId,TimetableVersionId,FinalizedAt) VALUES(@ProjectId,@VersionId,@FinalizedAt)",
            new { ProjectId = projectId, VersionId=versionId, FinalizedAt = DateTime.UtcNow.ToString("O") }, tx);
        tx.Commit();
    }

    public void UnfinalizeSavedTimetable(string projectId, string savedTimetableId)
    {
        using var conn = Open();
        conn.Execute(
            @"DELETE FROM FinalizedTimetables WHERE ProjectId=@ProjectId AND TimetableVersionId IN
              (SELECT Id FROM TimetableVersions WHERE SavedTimetableId=@SavedTimetableId)",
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
             SnapshotJson, SnapshotSchemaVersion, SelectedCandidateId, SavedTimetableId)
            VALUES (@Id, @ProjectId, @CreatedAt, @CompletedAt, @Status, @CandidateCount,
             @TimeLimitSeconds, @DiversityLevel, @RandomSeed, @ExistingTimetableRetentionRate,
             @PreferenceWeight, @SnapshotJson, @SnapshotSchemaVersion, @SelectedCandidateId, @SavedTimetableId)",
            new
            {
                run.Id, run.ProjectId, CreatedAt = run.CreatedAt.ToString("O"),
                CompletedAt = run.CompletedAt?.ToString("O"), run.Status, run.CandidateCount,
                run.TimeLimitSeconds, run.DiversityLevel, run.RandomSeed,
                ExistingTimetableRetentionRate=Math.Clamp(run.ExistingTimetableRetentionRate/100d,0d,1d), run.PreferenceWeight, run.SnapshotJson,
                SnapshotSchemaVersion,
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
        var projectId=conn.QueryFirst<string>("SELECT ProjectId FROM SchedulingRuns WHERE Id=@RunId",new { RunId=runId },tx);
        conn.Execute(@"UPDATE SchedulingRuns SET SelectedCandidateId=NULL WHERE Id=@RunId;
                       UPDATE TimetableVersions SET SourceCandidateId=NULL
                       WHERE SourceCandidateId IN (SELECT Id FROM SchedulingCandidates WHERE RunId=@RunId)", new { RunId=runId }, tx);
        conn.Execute("DELETE FROM SchedulingCandidateAssignments WHERE CandidateId IN (SELECT Id FROM SchedulingCandidates WHERE RunId = @RunId)", new { RunId = runId }, tx);
        conn.Execute("DELETE FROM SchedulingCandidates WHERE RunId = @RunId", new { RunId = runId }, tx);
        var candidateBatch = candidates.ToList();
        conn.Execute(@"INSERT INTO SchedulingCandidates(Id,ProjectId,RunId,Rank,TotalScore,LunchPeriodsJson)
            VALUES(@Id,@ProjectId,@RunId,@Rank,@TotalScore,@LunchPeriodsJson)",
            candidateBatch.Select(candidate => new { candidate.Id, ProjectId=projectId, candidate.RunId, candidate.Rank, candidate.TotalScore, candidate.LunchPeriodsJson }), tx);
        var scoreBatch = candidateBatch.SelectMany(candidate => new[]
        {
            new { CandidateId=candidate.Id, Metric="SC01", Score=candidate.Sc01 },
            new { CandidateId=candidate.Id, Metric="SC02", Score=candidate.Sc02 },
            new { CandidateId=candidate.Id, Metric="SC03", Score=candidate.Sc03 },
            new { CandidateId=candidate.Id, Metric="SC04", Score=candidate.Sc04 },
        }).ToList();
        conn.Execute("INSERT INTO SchedulingCandidateScores(CandidateId,Metric,Score) VALUES(@CandidateId,@Metric,@Score)", scoreBatch, tx);
        var assignmentBatch = new List<object>();
        foreach (var assignment in assignments)
        {
            var refs=ResolveCurrentAssignmentReferences(conn,tx,projectId,assignment.CourseId,assignment.RoomId,assignment.AssignmentId);
            assignmentBatch.Add(new { assignment.CandidateId,
                AssignmentId=NormalizeAssignmentId(assignment.AssignmentId,assignment.CourseId,assignment.Sequence),assignment.Sequence,ProjectId=projectId,
                refs.SectionId,refs.BlockId,assignment.Day,assignment.Period,refs.RoomId });
        }
        conn.Execute(@"INSERT INTO SchedulingCandidateAssignments(CandidateId,AssignmentId,Sequence,ProjectId,CourseSectionId,CourseBlockId,Day,Period,RoomId)
            VALUES(@CandidateId,@AssignmentId,@Sequence,@ProjectId,@SectionId,@BlockId,@Day,@Period,@RoomId)", assignmentBatch, tx);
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
        var candidates = conn.Query<dynamic>(@"SELECT c.*,
            MAX(CASE WHEN s.Metric='SC01' THEN s.Score END) Sc01,MAX(CASE WHEN s.Metric='SC02' THEN s.Score END) Sc02,
            MAX(CASE WHEN s.Metric='SC03' THEN s.Score END) Sc03,MAX(CASE WHEN s.Metric='SC04' THEN s.Score END) Sc04
            FROM SchedulingCandidates c LEFT JOIN SchedulingCandidateScores s ON s.CandidateId=c.Id
            WHERE c.RunId=@RunId GROUP BY c.Id ORDER BY c.Rank", new { RunId = run.Id })
            .Select(r => new SchedulingCandidateRecord((string)r.Id, (string)r.RunId, (int)(long)r.Rank,
                (double)r.TotalScore, (double)r.Sc01, (double)r.Sc02, (double)r.Sc03, (double)r.Sc04, (string)r.LunchPeriodsJson)).ToList();
        var assignments = conn.Query<dynamic>(@"SELECT a.*,pc.CourseCode AS CourseId FROM SchedulingCandidateAssignments a
            JOIN SchedulingCandidates c ON c.Id=a.CandidateId
            JOIN ProjectCourseSections s ON s.ProjectId=a.ProjectId AND s.CourseSectionId=a.CourseSectionId
            JOIN ProjectCourses pc ON pc.ProjectId=s.ProjectId AND pc.ProjectCourseId=s.ProjectCourseId WHERE c.RunId = @RunId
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
        var candidates = conn.Query<dynamic>(@"SELECT c.*,
            MAX(CASE WHEN s.Metric='SC01' THEN s.Score END) Sc01,MAX(CASE WHEN s.Metric='SC02' THEN s.Score END) Sc02,
            MAX(CASE WHEN s.Metric='SC03' THEN s.Score END) Sc03,MAX(CASE WHEN s.Metric='SC04' THEN s.Score END) Sc04
            FROM SchedulingCandidates c LEFT JOIN SchedulingCandidateScores s ON s.CandidateId=c.Id
            WHERE c.RunId=@RunId GROUP BY c.Id ORDER BY c.Rank", new { RunId = run.Id })
            .Select(r => new SchedulingCandidateRecord((string)r.Id, (string)r.RunId, (int)(long)r.Rank,
                (double)r.TotalScore, (double)r.Sc01, (double)r.Sc02, (double)r.Sc03, (double)r.Sc04, (string)r.LunchPeriodsJson)).ToList();
        var assignments = conn.Query<dynamic>(@"SELECT a.*,pc.CourseCode AS CourseId FROM SchedulingCandidateAssignments a
            JOIN SchedulingCandidates c ON c.Id=a.CandidateId
            JOIN ProjectCourseSections s ON s.ProjectId=a.ProjectId AND s.CourseSectionId=a.CourseSectionId
            JOIN ProjectCourses pc ON pc.ProjectId=s.ProjectId AND pc.ProjectCourseId=s.ProjectCourseId WHERE c.RunId = @RunId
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
        var candidate = conn.QueryFirstOrDefault<dynamic>("SELECT * FROM SchedulingCandidates WHERE Id = @CandidateId AND RunId = @RunId", new { CandidateId = candidateId, RunId = runId }, tx)
            ?? throw new InvalidOperationException("선택한 후보를 찾을 수 없습니다.");
        var existingTimetableId = conn.QueryFirstOrDefault<string>(@"SELECT v.SavedTimetableId
            FROM TimetableVersions v
            JOIN SavedTimetables s ON s.Id = v.SavedTimetableId
            WHERE s.ProjectId = @ProjectId AND v.SourceCandidateId = @CandidateId
            ORDER BY v.Version DESC LIMIT 1", new { ProjectId = projectId, CandidateId = candidateId }, tx);
        if (!string.IsNullOrWhiteSpace(existingTimetableId))
        {
            tx.Commit();
            return LoadSavedTimetables(projectId).Single(timetable => timetable.Id == existingTimetableId);
        }
        var rows = conn.Query<dynamic>(@"SELECT a.*,pc.CourseCode AS CourseId FROM SchedulingCandidateAssignments a
            JOIN ProjectCourseSections s ON s.ProjectId=a.ProjectId AND s.CourseSectionId=a.CourseSectionId
            JOIN ProjectCourses pc ON pc.ProjectId=s.ProjectId AND pc.ProjectCourseId=s.ProjectCourseId
            WHERE a.CandidateId=@CandidateId ORDER BY a.Sequence", new { CandidateId = candidateId }, tx)
            .Select(r => new TimetableAssignmentRow((string)r.CourseId, (int)(long)r.Day, (int)(long)r.Period, (string)r.RoomId, (string)r.AssignmentId)).ToList();
        var timetableId = Guid.NewGuid().ToString();
        var versionId = Guid.NewGuid().ToString();
        var createdAt = DateTime.Now;
        conn.Execute(@"INSERT INTO SavedTimetables(Id,ProjectId,Name,NameKey,CreatedAt,UpdatedAt,CurrentVersionId)
            VALUES(@Id,@ProjectId,@Name,@NameKey,@CreatedAt,@CreatedAt,@VersionId)",new { Id=timetableId,ProjectId=projectId,Name=name.Trim(),NameKey=NameKey(name),CreatedAt=createdAt.ToString("O"),VersionId=versionId },tx);
        conn.Execute(@"INSERT INTO TimetableVersions(Id,ProjectId,SavedTimetableId,Version,CreatedAt,SourceCandidateId,SnapshotJson,SnapshotSchemaVersion,LunchPeriodsJson)
            VALUES(@Id,@ProjectId,@Saved,1,@Created,@Source,@Snapshot,@Schema,@Lunch)",new { Id=versionId,ProjectId=projectId,Saved=timetableId,Created=createdAt.ToString("O"),Source=candidateId,
                Snapshot=(string)run.SnapshotJson,Schema=SnapshotSchemaVersion,Lunch=(string)candidate.LunchPeriodsJson },tx);
        conn.Execute(@"INSERT INTO TimetableVersionAssignments(TimetableVersionId,AssignmentId,Sequence,ProjectId,CourseSectionId,CourseBlockId,Day,Period,RoomId)
            SELECT @VersionId,AssignmentId,Sequence,ProjectId,CourseSectionId,CourseBlockId,Day,Period,RoomId
            FROM SchedulingCandidateAssignments WHERE CandidateId=@CandidateId",new { VersionId=versionId,CandidateId=candidateId },tx);
        conn.Execute(@"INSERT INTO TimetableVersionAssignmentSlots(TimetableVersionId,AssignmentId,SlotSequence,ProjectId,Day,Period,RoomId)
            SELECT @VersionId,AssignmentId,Sequence,ProjectId,Day,Period,RoomId
            FROM SchedulingCandidateAssignments WHERE CandidateId=@CandidateId",new { VersionId=versionId,CandidateId=candidateId },tx);
        conn.Execute("UPDATE SchedulingRuns SET SelectedCandidateId = @CandidateId, SavedTimetableId = @TimetableId WHERE Id = @RunId",
            new { CandidateId = candidateId, TimetableId = timetableId, RunId = runId }, tx);
        tx.Commit();
        return new SavedTimetableRecord(timetableId, name.Trim(), createdAt, rows, new List<SavedManualCrossLinkRow>(), ReadSnapshot((string)run.SnapshotJson,(long)run.SnapshotSchemaVersion),
            JsonSerializer.Deserialize<Dictionary<int, int>>((string)candidate.LunchPeriodsJson), createdAt);
    }

    public IReadOnlyList<TimetableVersionRecord> LoadTimetableVersions(string savedTimetableId)
    {
        using var conn = Open();
        return conn.Query<dynamic>("SELECT * FROM TimetableVersions WHERE SavedTimetableId = @SavedTimetableId ORDER BY Version", new { SavedTimetableId = savedTimetableId })
            .Select(r => new TimetableVersionRecord((string)r.Id, (string)r.SavedTimetableId, (int)(long)r.Version, DateTime.Parse((string)r.CreatedAt), (string?)r.SourceCandidateId??"")).ToList();
    }


    private static SchedulingRunRecord MapSchedulingRun(dynamic row) => new(
        (string)row.Id, (string)row.ProjectId, DateTime.Parse((string)row.CreatedAt),
        string.IsNullOrWhiteSpace((string?)row.CompletedAt) ? null : DateTime.Parse((string)row.CompletedAt),
        (string)row.Status, (int)(long)row.CandidateCount, (int)(long)row.TimeLimitSeconds,
        (int)(long)row.DiversityLevel, (int)(long)row.RandomSeed,
        (double)row.ExistingTimetableRetentionRate*100d, (double)row.PreferenceWeight,
        ReadSnapshot((string)row.SnapshotJson,(long)row.SnapshotSchemaVersion)!, (string?)row.SelectedCandidateId, (string?)row.SavedTimetableId);

    private static string? ReadSnapshot(string? json, long? schemaVersion)
    {
        if (json is null) return null;
        return schemaVersion switch
        {
            SnapshotSchemaVersion => json,
            _ => throw new NotSupportedException($"Snapshot schema version {schemaVersion?.ToString() ?? "<null>"} is not supported."),
        };
    }

    private SqliteConnection Open()
    {
        var conn = new SqliteConnection(_connStr);
        conn.Open();
        conn.Execute("PRAGMA foreign_keys = ON; PRAGMA busy_timeout = 5000;");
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

    private sealed class ProfessorRow
    {
        public string Id { get; set; } = "";
        public string Name { get; set; } = "";
        public string UnavailableSlotsJson { get; set; } = "[]";
        public string UnavailableRoomsJson { get; set; } = "[]";
    }

}
