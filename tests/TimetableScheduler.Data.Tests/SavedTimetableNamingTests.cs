using Microsoft.Data.Sqlite;
using TimetableScheduler.Data;
using TimetableScheduler.Solver;
using TimetableScheduler.ViewModel;

namespace TimetableScheduler.Data.Tests;

public sealed class SavedTimetableNamingTests : IDisposable
{
    private readonly string _dbPath = Path.Combine(Path.GetTempPath(), $"timetable-naming-{Guid.NewGuid():N}.db");

    [Fact]
    public void SuggestNextTimetableName_UsesLowestAvailableProjectScopedNumber()
    {
        var workspace = new WorkspaceService(new SqliteRepository(_dbPath));
        workspace.SaveTimetable("시간표 1", Array.Empty<SolutionAssignment>());
        workspace.SaveTimetable("시간표 3", Array.Empty<SolutionAssignment>());
        workspace.SaveTimetable("검토안", Array.Empty<SolutionAssignment>());

        Assert.Equal("시간표 2", workspace.SuggestNextTimetableName());

        workspace.CreateEmptyProject("새 프로젝트");

        Assert.Equal("시간표 1", workspace.SuggestNextTimetableName());
    }

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        if (File.Exists(_dbPath))
            File.Delete(_dbPath);
    }
}
