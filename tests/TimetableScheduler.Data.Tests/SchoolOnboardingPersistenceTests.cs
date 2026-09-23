using Microsoft.Data.Sqlite;
using TimetableScheduler.Data;

namespace TimetableScheduler.Data.Tests;

public sealed class SchoolOnboardingPersistenceTests : IDisposable
{
    private readonly string _dbPath = Path.Combine(Path.GetTempPath(), $"school-onboarding-{Guid.NewGuid():N}.db");

    [Fact]
    public void SchoolOnboarding_RoundTripsThroughAppSettings()
    {
        var repository = new SqliteRepository(_dbPath);
        repository.EnsureCreated();

        Assert.False(repository.LoadSchoolOnboarding().IsCompleted);

        repository.SaveSchoolOnboarding("테스트대학교");
        var reloaded = new SqliteRepository(_dbPath).LoadSchoolOnboarding();

        Assert.True(reloaded.IsCompleted);
        Assert.Equal("테스트대학교", reloaded.SchoolName);
    }

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        if (File.Exists(_dbPath))
            File.Delete(_dbPath);
    }
}
