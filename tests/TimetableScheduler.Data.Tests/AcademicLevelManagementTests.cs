using System.Text.Json;
using Microsoft.Data.Sqlite;
using TimetableScheduler.Data;
using TimetableScheduler.Domain;
using TimetableScheduler.ViewModel;

namespace TimetableScheduler.Data.Tests;

public sealed class AcademicLevelManagementTests : IDisposable
{
    private readonly string _db = Path.Combine(Path.GetTempPath(), $"academic-levels-{Guid.NewGuid():N}.db");

    [Fact]
    public void LegacyPolicyGetsDefaultAcademicLevels()
    {
        var policy = JsonSerializer.Deserialize<SchedulePolicy>("{}");

        var levels = AcademicLevels.Normalize(policy!.AcademicLevels);

        Assert.Equal(new[] { 1, 2, 3, 4, AcademicLevels.GraduateGrade }, levels.Select(level => level.Grade));
        Assert.Equal(AcademicLevelKind.Graduate, levels[^1].Kind);
    }

    [Fact]
    public void AcademicLevelsCanBeAddedEditedAndDeleted()
    {
        var workspace = CreateWorkspace();

        var added = workspace.AddAcademicLevel("예비과정", "#123456");
        workspace.UpdateAcademicLevel(added.Grade, "기초과정", "#654321");

        var edited = Assert.Single(workspace.SchedulePolicy.AcademicLevels, level => level.Grade == added.Grade);
        Assert.Equal("기초과정", edited.DisplayName);
        Assert.Equal("#654321", edited.ColorHex);
        Assert.True(workspace.SchedulePolicy.AcademicLevels.IndexOf(edited)
            < workspace.SchedulePolicy.AcademicLevels.ToList().FindIndex(level => level.Kind == AcademicLevelKind.Graduate));

        workspace.DeleteAcademicLevel(added.Grade);

        Assert.DoesNotContain(workspace.SchedulePolicy.AcademicLevels, level => level.Grade == added.Grade);
    }

    [Fact]
    public void AcademicLevelInUseAndGraduateCannotBeDeleted()
    {
        var workspace = CreateWorkspace();
        var added = workspace.AddAcademicLevel("교환과정", "#ABCDEF");
        workspace.AddCourse(new Course { Id = "C1", Name = "Course", Grade = added.Grade, HoursPerWeek = 1 });

        Assert.Throws<InvalidOperationException>(() => workspace.DeleteAcademicLevel(added.Grade));
        Assert.Throws<InvalidOperationException>(() => workspace.DeleteAcademicLevel(AcademicLevels.GraduateGrade));
    }

    [Fact]
    public void SavedTimetableKeepsAcademicLevelSnapshotAfterPolicyChanges()
    {
        var workspace = CreateWorkspace();
        workspace.UpdateAcademicLevel(1, "신입과정", "#112233");
        var saved = workspace.SaveTimetable("snapshot", Array.Empty<TimetableScheduler.Solver.SolutionAssignment>());

        workspace.UpdateAcademicLevel(1, "변경된과정", "#445566");
        var snapshot = JsonSerializer.Deserialize<AppData>(saved.SnapshotJson!)!;
        var savedLevel = Assert.Single(snapshot.SchedulePolicy.AcademicLevels, level => level.Grade == 1);

        Assert.Equal("신입과정", savedLevel.DisplayName);
        Assert.Equal("#112233", savedLevel.ColorHex);
    }

    private WorkspaceService CreateWorkspace() => new(new SqliteRepository(_db));

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        if (File.Exists(_db))
            File.Delete(_db);
    }
}
