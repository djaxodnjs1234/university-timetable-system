using Microsoft.Data.Sqlite;
using TimetableScheduler.Data;
using TimetableScheduler.Domain;
using TimetableScheduler.ViewModel;

namespace TimetableScheduler.Data.Tests;

public sealed class RoomExclusionRuleTests : IDisposable
{
    private readonly string _dbPath = Path.Combine(Path.GetTempPath(), $"room-rule-{Guid.NewGuid():N}.db");

    [Fact]
    public void NonLabRuleFollowsRoomTypeChangesAndNewRoomsUntilIndividuallyEdited()
    {
        var workspace = new WorkspaceService(new SqliteRepository(_dbPath));
        workspace.AddRoom(new Room { Id = "R1", Name = "R1" });
        workspace.AddRoom(new Room { Id = "R2", Name = "R2", IsLab = true });
        workspace.AddCourse(new Course { Id = "C1", Name = "Course", UnavailableRoomRule = CourseUnavailableRoomRule.NonLab });

        Assert.Equal(new[] { "R1" }, workspace.Courses.Single().UnavailableRooms);
        workspace.UpdateRoom(new Room { Id = "R1", Name = "R1", IsLab = true });
        Assert.Empty(workspace.Courses.Single().UnavailableRooms);
        workspace.UpdateRoom(new Room { Id = "R2", Name = "R2" });
        workspace.AddRoom(new Room { Id = "R3", Name = "R3" });
        Assert.Equal(new[] { "R2", "R3" }, workspace.Courses.Single().UnavailableRooms);

        var reloaded = new WorkspaceService(new SqliteRepository(_dbPath));
        var course = Assert.Single(reloaded.Courses);
        Assert.Equal(CourseUnavailableRoomRule.NonLab, course.UnavailableRoomRule);
        Assert.Equal(new[] { "R2", "R3" }, course.UnavailableRooms);

        course.UnavailableRooms.Remove("R2");
        course.UnavailableRoomRule = CourseUnavailableRoomRule.Manual;
        reloaded.UpdateCourse(course);
        reloaded.UpdateRoom(new Room { Id = "R3", Name = "R3", IsLab = true });
        Assert.Equal(new[] { "R3" }, new WorkspaceService(new SqliteRepository(_dbPath)).Courses.Single().UnavailableRooms);
    }

    [Fact]
    public void FixedRoomSelectionClearsUnavailableRoomsAndTypeRule()
    {
        var workspace = new WorkspaceService(new SqliteRepository(_dbPath));
        workspace.AddRoom(new Room { Id = "R1", Name = "R1" });
        workspace.AddRoom(new Room { Id = "R2", Name = "R2", IsLab = true });
        workspace.AddCourse(new Course { Id = "C1", Name = "Course", UnavailableRoomRule = CourseUnavailableRoomRule.NonLab });

        var course = Assert.Single(workspace.Courses);
        course.FixedRooms.Add("R2");
        workspace.UpdateCourse(course);

        var saved = Assert.Single(new WorkspaceService(new SqliteRepository(_dbPath)).Courses);
        Assert.Equal(new[] { "R2" }, saved.FixedRooms);
        Assert.Empty(saved.UnavailableRooms);
        Assert.Equal(CourseUnavailableRoomRule.Manual, saved.UnavailableRoomRule);
    }

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        if (File.Exists(_dbPath)) File.Delete(_dbPath);
    }
}
