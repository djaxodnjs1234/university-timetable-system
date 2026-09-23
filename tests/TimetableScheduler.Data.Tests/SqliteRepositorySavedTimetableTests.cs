using System.Text.Json;
using Microsoft.Data.Sqlite;
using TimetableScheduler.Domain;

namespace TimetableScheduler.Data.Tests;

public sealed class SqliteRepositorySavedTimetableTests : IDisposable
{
    private readonly string _tempDir;

    public SqliteRepositorySavedTimetableTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), "TimetableScheduler.Data.Tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_tempDir);
    }

    [Fact]
    public void ReplaceWith_BackupFilePreservesSavedTimetableSnapshotPolicyLunchAndManualLinks()
    {
        var source = CreateRepository("source.db");
        source.EnsureCreated();
        var snapshot = BuildSnapshot();
        source.SaveAll(snapshot);
        source.UpsertSavedTimetable(BuildSavedTimetable(snapshot));
        var backupPath = Path.Combine(_tempDir, "backup.db");

        source.ExportTo(backupPath);
        var target = CreateRepository("target.db");
        target.EnsureCreated();
        target.ReplaceWith(backupPath);

        var loadedData = target.LoadAll();
        var loadedRecord = Assert.Single(target.LoadSavedTimetables());
        var loadedSnapshot = JsonSerializer.Deserialize<AppData>(loadedRecord.SnapshotJson!);
        var loadedLink = Assert.Single(loadedRecord.ManualCrossLinks ?? Array.Empty<SavedManualCrossLinkRow>());

        Assert.Equal(LunchPolicyMode.BanOneOfPeriods4And5, loadedData.SchedulePolicy.LunchMode);
        Assert.NotNull(loadedSnapshot);
        Assert.Equal(LunchPolicyMode.BanOneOfPeriods4And5, loadedSnapshot.SchedulePolicy.LunchMode);
        Assert.Equal("확정 시간표", loadedRecord.Name);
        Assert.Equal(new[] { "a1", "a2" }, loadedRecord.Assignments.Select(row => row.AssignmentId));
        Assert.NotNull(loadedRecord.LunchPeriodsByDay);
        Assert.Equal(4, loadedRecord.LunchPeriodsByDay[0]);
        Assert.Equal(5, loadedRecord.LunchPeriodsByDay[1]);
        Assert.Equal("a1", loadedLink.SourceAssignmentId);
        Assert.Equal("a2", loadedLink.TargetAssignmentId);
    }

    [Fact]
    public void SavedTimetableActivities_AreStoredPerTimetableAndIncludedInBackup()
    {
        var source = CreateRepository("source-activities.db");
        source.EnsureCreated();
        var snapshot = BuildSnapshot();
        source.UpsertSavedTimetable(BuildSavedTimetable(snapshot));
        source.AddSavedTimetableActivity(new SavedTimetableActivityRecord(
            "activity-1",
            "saved-1",
            new DateTime(2026, 8, 7, 10, 30, 0, DateTimeKind.Utc),
            "수동 편집",
            "'자료구조' 수업을 1일차 1교시에서 1일차 3교시로 옮겼습니다.",
            "timetable.manual"));
        var backupPath = Path.Combine(_tempDir, "activities-backup.db");

        source.ExportTo(backupPath);
        var target = CreateRepository("target-activities.db");
        target.EnsureCreated();
        target.ReplaceWith(backupPath);

        var activity = Assert.Single(target.LoadSavedTimetableActivities("saved-1"));
        Assert.Equal("수동 편집", activity.Category);
        Assert.Equal("timetable.manual", activity.RouteKey);
        Assert.Contains("옮겼습니다", activity.Description);
    }

    [Fact]
    public void UpsertSavedTimetable_UpdatesEditTimeOnlyWhenTheSnapshotChanges()
    {
        var repository = CreateRepository("saved-edit-time.db");
        repository.EnsureCreated();
        var createdAt = new DateTime(2026, 1, 1, 9, 0, 0, DateTimeKind.Utc);
        var original = new SavedTimetableRecord(
            "saved-edit-time",
            "편집 시간 확인",
            createdAt,
            new[] { new TimetableAssignmentRow("CS101", 0, 1, "R101", "a1") });
        repository.UpsertSavedTimetable(original);

        var preservedEditTime = new DateTime(2026, 2, 1, 9, 0, 0, DateTimeKind.Utc);
        using (var connection = new SqliteConnection($"Data Source={Path.Combine(_tempDir, "saved-edit-time.db")}"))
        {
            connection.Open();
            using var command = connection.CreateCommand();
            command.CommandText = "UPDATE SavedTimetables SET UpdatedAt=@UpdatedAt WHERE Id='saved-edit-time'";
            command.Parameters.AddWithValue("@UpdatedAt", preservedEditTime.ToString("O"));
            command.ExecuteNonQuery();
        }

        var unchanged = repository.UpsertSavedTimetable(Assert.Single(repository.LoadSavedTimetables()));
        var changed = repository.UpsertSavedTimetable(unchanged with
        {
            Assignments = new[] { new TimetableAssignmentRow("CS101", 0, 2, "R101", "a1") },
        });

        Assert.Equal(createdAt, unchanged.CreatedAt.ToUniversalTime());
        Assert.Equal(preservedEditTime, unchanged.UpdatedAt.ToUniversalTime());
        Assert.Equal(createdAt, changed.CreatedAt.ToUniversalTime());
        Assert.NotEqual(preservedEditTime, changed.UpdatedAt);
        Assert.Equal(2, repository.LoadTimetableVersions(changed.Id).Count);
        Assert.Equal(changed.UpdatedAt, Assert.Single(repository.LoadSavedTimetables()).UpdatedAt);
    }

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();

        try
        {
            Directory.Delete(_tempDir, recursive: true);
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }
    }

    private SqliteRepository CreateRepository(string fileName) =>
        new(Path.Combine(_tempDir, fileName));

    private static AppData BuildSnapshot() =>
        new(
            new List<Course>
            {
                new()
                {
                    Id = "CS101",
                    Name = "자료구조",
                    Grade = 2,
                    HoursPerWeek = 2,
                    ProfessorId = "P001",
                    Section = 1,
                    CourseType = "전필",
                },
                new()
                {
                    Id = "CS102",
                    Name = "알고리즘",
                    Grade = 2,
                    HoursPerWeek = 2,
                    ProfessorId = "P002",
                    Section = 1,
                    CourseType = "전선",
                },
            },
            new List<Professor>
            {
                new() { Id = "P001", Name = "김교수" },
                new() { Id = "P002", Name = "이교수" },
            },
            new List<Room>
            {
                new() { Id = "R101", Name = "공학관 101", Capacity = 40 },
                new() { Id = "R102", Name = "공학관 102", Capacity = 40 },
            },
            new List<CrossGroup>(),
            new List<RetakeScenario>())
        {
            SchedulePolicy = new SchedulePolicy { LunchMode = LunchPolicyMode.BanOneOfPeriods4And5 },
        };

    private static SavedTimetableRecord BuildSavedTimetable(AppData snapshot) =>
        new(
            "saved-1",
            "확정 시간표",
            new DateTime(2026, 7, 31, 10, 0, 0, DateTimeKind.Utc),
            new[]
            {
                new TimetableAssignmentRow("CS101", 0, 1, "R101", "a1"),
                new TimetableAssignmentRow("CS102", 0, 3, "R102", "a2"),
            },
            new[]
            {
                new SavedManualCrossLinkRow(
                    "CS101",
                    2,
                    "1",
                    0,
                    1,
                    "R101",
                    "CS102",
                    2,
                    "1",
                    0,
                    3,
                    "R102",
                    "ManualCross",
                    "a1",
                    "a2"),
            },
            JsonSerializer.Serialize(snapshot),
            new Dictionary<int, int>
            {
                [0] = 4,
                [1] = 5,
            });
}
