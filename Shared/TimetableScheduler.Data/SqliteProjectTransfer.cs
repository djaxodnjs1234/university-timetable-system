using Dapper;
using Microsoft.Data.Sqlite;
using System.Text.Json;

namespace TimetableScheduler.Data;

public sealed partial class SqliteRepository
{
    // Order follows parent/child relationships. All identifiers below are application-owned.
    private static readonly string[] ProjectTransferTables =
    {
        "Professors", "Rooms", "ProjectCourses", "ProjectCourseSections", "ProjectCourseBlocks",
        "ProjectCourseSectionProfessors", "ProjectCourseSectionRooms", "ProjectCourseSectionFixedSlots",
        "ProfessorTimePreferences", "ProjectCrossGroups", "ProjectCrossGroupMembers",
        "ProjectRetakeScenarios", "ProjectSettings", "SchedulingRuns", "SchedulingRunLogs",
        "SchedulingCandidates", "SchedulingCandidateScores", "SchedulingCandidateAssignments",
        "SavedTimetables", "TimetableVersions", "TimetableVersionAssignments",
        "TimetableVersionAssignmentSlots", "TimetableVersionCrossLinks", "SavedTimetableActivities", "FinalizedTimetables"
    };

    private static readonly Dictionary<string, string> TransferParentTables = new()
    {
        ["RunId"] = "SchedulingRuns", ["CandidateId"] = "SchedulingCandidates",
        ["SelectedCandidateId"] = "SchedulingCandidates", ["SourceCandidateId"] = "SchedulingCandidates",
        ["SavedTimetableId"] = "SavedTimetables", ["TimetableVersionId"] = "TimetableVersions",
        ["CurrentVersionId"] = "TimetableVersions"
    };

    public void ExportProject(string projectId, string destinationPath)
    {
        RejectActiveDatabasePath(destinationPath);
        var temporaryPath = Path.GetFullPath(destinationPath) + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            CopyDatabase(DbPath, temporaryPath);
            using (var conn = OpenTransferConnection(temporaryPath))
            {
                if (!ProjectExists(conn, projectId))
                    throw new InvalidOperationException("백업할 프로젝트를 찾을 수 없습니다.");
                conn.Execute("PRAGMA foreign_keys=ON;");
                using (var tx = conn.BeginTransaction())
                {
                    conn.Execute(@"DELETE FROM FinalizedTimetables WHERE ProjectId<>@Id;
                        UPDATE SchedulingRuns SET SelectedCandidateId=NULL,SavedTimetableId=NULL WHERE ProjectId<>@Id;
                        DELETE FROM SavedTimetables WHERE ProjectId<>@Id;
                        DELETE FROM SchedulingRuns WHERE ProjectId<>@Id;
                        DELETE FROM Projects WHERE Id<>@Id;
                        DELETE FROM AppSettings;
                        DELETE FROM MigrationBackups;
                        DELETE FROM Departments WHERE Id NOT IN (SELECT DepartmentId FROM Projects);
                        DELETE FROM Semesters WHERE Id NOT IN (SELECT SemesterId FROM Projects);", new { Id = projectId }, tx);
                    tx.Commit();
                }
                // Compact the file so deleted projects and contact information do not travel in free pages.
                conn.Execute("PRAGMA journal_mode=DELETE; VACUUM;");
            }
            SqliteConnection.ClearAllPools();
            File.Move(temporaryPath, Path.GetFullPath(destinationPath), overwrite: true);
        }
        finally { DeleteTransferFiles(temporaryPath); }
    }

    public static IReadOnlyList<ProjectRecord> ReadBackupProjects(string sourcePath)
    {
        var stagedPath = StageProjectBackup(sourcePath);
        try { return new SqliteRepository(stagedPath).LoadProjects(); }
        finally { DeleteTransferFiles(stagedPath); }
    }

    public ProjectRecord ImportProject(string sourcePath, string? sourceProjectId = null) =>
        ImportProject(sourcePath, sourceProjectId, beforeCommit: null);

    /// <summary>
    /// Adds the bundled example project to a new user's database once. The example file is only read
    /// (the import works on a staged copy). The import and the DONE mark commit in one transaction, so an
    /// interrupted run leaves the state PENDING with no partial project, and the next start retries.
    /// Returns null when this database does not (or no longer) need the example.
    /// </summary>
    public ProjectRecord? ProvisionExampleProject(string examplePath)
    {
        if (LoadFirstRunGuide().ExampleProjectState != FirstRunGuideStates.ExamplePending)
            return null;
        return ImportProject(examplePath, sourceProjectId: null, (connection, transaction, project) =>
        {
            var updated = connection.Execute(@"UPDATE AppSettings
                SET ExampleProjectState = @Done, LastActiveProjectId = COALESCE(LastActiveProjectId, @ProjectId)
                WHERE Id = 1 AND ExampleProjectState = @Pending",
                new { Done = FirstRunGuideStates.ExampleDone, Pending = FirstRunGuideStates.ExamplePending, ProjectId = project.Id },
                transaction);
            if (updated != 1)
                throw new InvalidOperationException("The example project was already added by another run.");
        });
    }

    private ProjectRecord ImportProject(string sourcePath, string? sourceProjectId,
        Action<SqliteConnection, SqliteTransaction, ProjectRecord>? beforeCommit)
    {
        var stagedPath = StageProjectBackup(sourcePath);
        try
        {
            var backup = new SqliteRepository(stagedPath);
            var projects = backup.LoadProjects();
            var sourceProject = sourceProjectId is null && projects.Count == 1 ? projects[0]
                : projects.SingleOrDefault(project => project.Id == sourceProjectId)
                    ?? throw new InvalidOperationException("불러올 프로젝트를 하나 선택하세요.");
            using var source = OpenTransferConnection(stagedPath);
            using var destination = Open();
            using var tx = destination.BeginTransaction();
            destination.Execute("PRAGMA defer_foreign_keys=ON;", transaction: tx);
            var names = destination.Query<string>("SELECT NameKey FROM Projects", transaction: tx).ToHashSet(StringComparer.Ordinal);
            var name = sourceProject.Name;
            for (var suffix = 1; names.Contains(NameKey(name)); suffix++)
                name = $"{sourceProject.Name} ({suffix})";
            var departmentId = Guid.NewGuid().ToString();
            var semesterId = Guid.NewGuid().ToString();
            destination.Execute("INSERT INTO Departments(Id,Name) VALUES(@Id,@Name)",
                new { Id = departmentId, Name = sourceProject.DepartmentName }, tx);
            destination.Execute("INSERT INTO Semesters(Id,Name) VALUES(@Id,@Name)",
                new { Id = semesterId, Name = sourceProject.SemesterName }, tx);
            var project = InsertProject(destination, tx, name, departmentId, semesterId,
                sourceProject.DepartmentName, sourceProject.SemesterName, sourceProject.AcademicYear);

            var rowsByTable = ProjectTransferTables.ToDictionary(table => table, table =>
                source.Query(TransferSelect(table), new { Id = sourceProject.Id })
                    .Select(row => ((IDictionary<string, object>)row).ToDictionary(pair => pair.Key, pair => (object?)pair.Value, StringComparer.Ordinal)).ToList());
            var idMaps = rowsByTable.Where(pair => pair.Value.Any(row => row.ContainsKey("Id")))
                .ToDictionary(pair => pair.Key, pair => pair.Value.ToDictionary(row => (string)row["Id"]!, _ => Guid.NewGuid().ToString()));
            foreach (var table in ProjectTransferTables)
            {
                var allowedColumns = destination.Query($"PRAGMA table_info(\"{table}\")", transaction: tx)
                    .Select(column => (string)column.name).ToHashSet(StringComparer.Ordinal);
                foreach (var row in rowsByTable[table])
                {
                    if (!allowedColumns.SetEquals(row.Keys))
                        throw new InvalidDataException("백업 파일의 형식이 현재 앱과 맞지 않습니다.");
                    if (row.TryGetValue("SnapshotSchemaVersion", out var schema) && Convert.ToInt64(schema) > SnapshotSchemaVersion)
                        throw new InvalidDataException("더 새로운 시간표 형식입니다. 앱을 업데이트한 뒤 불러오세요.");
                    if (row.TryGetValue("SnapshotJson", out var value) && value is string json)
                    {
                        AppData? snapshot;
                        try { snapshot = JsonSerializer.Deserialize<AppData>(json); }
                        catch (JsonException exception) { throw new InvalidDataException("백업의 시간표 입력 정보가 손상되었습니다.", exception); }
                        if (snapshot?.Courses is null || snapshot.Professors is null || snapshot.Rooms is null
                            || snapshot.CrossGroups is null || snapshot.RetakeScenarios is null)
                            throw new InvalidDataException("백업의 시간표 입력 정보가 누락되었습니다.");
                        SavedTimetableSnapshot.LoadStagedBlocks(json);
                    }
                    foreach (var column in row.Keys.ToArray())
                    {
                        if (column == "ProjectId") row[column] = project.Id;
                        else if (column == "Id") row[column] = idMaps[table][(string)row[column]!];
                        else if (row[column] is string oldId && TransferParentTables.TryGetValue(column, out var parent))
                            row[column] = idMaps[parent][oldId];
                    }
                    var columns = string.Join(",", row.Keys.Select(column => $"\"{column}\""));
                    var parameters = string.Join(",", row.Keys.Select(column => "@" + column));
                    destination.Execute($"INSERT INTO \"{table}\"({columns}) VALUES({parameters})", new DynamicParameters(row), tx);
                }
            }
            if (destination.Query("PRAGMA foreign_key_check", transaction: tx).Any())
                throw new InvalidDataException("프로젝트 데이터 연결을 확인할 수 없습니다. 원본 파일을 다시 백업하세요.");
            beforeCommit?.Invoke(destination, tx, project);
            tx.Commit();
            return project;
        }
        finally { DeleteTransferFiles(stagedPath); }
    }

    private static string TransferSelect(string table) => table switch
    {
        "SchedulingRunLogs" => "SELECT * FROM SchedulingRunLogs WHERE RunId IN (SELECT Id FROM SchedulingRuns WHERE ProjectId=@Id)",
        "SchedulingCandidateScores" => "SELECT * FROM SchedulingCandidateScores WHERE CandidateId IN (SELECT Id FROM SchedulingCandidates WHERE ProjectId=@Id)",
        "TimetableVersionCrossLinks" => "SELECT * FROM TimetableVersionCrossLinks WHERE TimetableVersionId IN (SELECT Id FROM TimetableVersions WHERE ProjectId=@Id)",
        "SavedTimetableActivities" => "SELECT * FROM SavedTimetableActivities WHERE SavedTimetableId IN (SELECT Id FROM SavedTimetables WHERE ProjectId=@Id)",
        _ => $"SELECT * FROM \"{table}\" WHERE ProjectId=@Id"
    };

    private static string StageProjectBackup(string sourcePath)
    {
        if (!File.Exists(sourcePath)) throw new FileNotFoundException("백업 파일을 찾을 수 없습니다.", sourcePath);
        var temporaryPath = Path.Combine(Path.GetTempPath(), $"timetable-import-{Guid.NewGuid():N}.db");
        try
        {
            CopyDatabase(sourcePath, temporaryPath);
            using (var conn = OpenTransferConnection(temporaryPath))
            {
                if (!TableExists(conn, "Projects") || !TableExists(conn, "SchemaMigrations"))
                    throw new InvalidDataException("이 앱의 프로젝트 백업 파일이 아닙니다.");
                if (conn.ExecuteScalar<long>("SELECT COALESCE(MAX(Version),0) FROM SchemaMigrations") > LatestSchemaVersion)
                    throw new InvalidDataException("더 새로운 앱에서 만든 백업입니다. 앱을 업데이트한 뒤 불러오세요.");
                if (conn.ExecuteScalar<string>("PRAGMA quick_check") != "ok")
                    throw new InvalidDataException("손상된 백업 파일입니다.");
            }
            var repo = new SqliteRepository(temporaryPath);
            repo.EnsureCreated();
            using (var conn = OpenTransferConnection(temporaryPath))
                if (conn.Query("PRAGMA foreign_key_check").Any())
                    throw new InvalidDataException("백업 파일의 프로젝트 데이터 연결이 올바르지 않습니다.");
            return temporaryPath;
        }
        catch
        {
            DeleteTransferFiles(temporaryPath);
            throw;
        }
    }

    internal static void CopyDatabase(string sourcePath, string destinationPath)
    {
        if (string.Equals(Path.GetFullPath(sourcePath), Path.GetFullPath(destinationPath), StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("사용 중인 데이터 파일 위에 백업할 수 없습니다.");
        using var source = OpenTransferConnection(sourcePath, readOnly: true);
        using var destination = OpenTransferConnection(destinationPath);
        source.BackupDatabase(destination);
    }

    private void RejectActiveDatabasePath(string path)
    {
        if (string.Equals(Path.GetFullPath(path), Path.GetFullPath(DbPath), StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("사용 중인 데이터 파일 위에 백업할 수 없습니다.");
    }

    private static SqliteConnection OpenTransferConnection(string path, bool readOnly = false)
    {
        var connection = new SqliteConnection(new SqliteConnectionStringBuilder
        {
            DataSource = path, Pooling = false,
            Mode = readOnly ? SqliteOpenMode.ReadOnly : SqliteOpenMode.ReadWriteCreate
        }.ToString());
        try { connection.Open(); return connection; }
        catch { connection.Dispose(); throw; }
    }

    private static void DeleteTransferFiles(string path)
    {
        SqliteConnection.ClearAllPools();
        foreach (var suffix in new[] { "", "-wal", "-shm" })
            File.Delete(path + suffix);
    }
}
