using Microsoft.Data.Sqlite;
using TimetableScheduler.Data;

namespace TimetableScheduler.Data.Tests;

public sealed class SchoolOnboardingPersistenceTests : IDisposable
{
    private readonly string _dbPath = Path.Combine(Path.GetTempPath(), $"school-onboarding-{Guid.NewGuid():N}.db");

    [Fact]
    public void SchoolAndContactOnboarding_RoundTripsThroughAppSettings()
    {
        var repository = new SqliteRepository(_dbPath);
        repository.EnsureCreated();

        Assert.False(repository.LoadSchoolOnboarding().IsCompleted);

        repository.SaveSchoolOnboarding("테스트대학교", "홍길동");
        var reloaded = new SqliteRepository(_dbPath).LoadSchoolOnboarding();

        Assert.True(reloaded.IsCompleted);
        Assert.Equal("테스트대학교", reloaded.SchoolName);
        Assert.Equal("홍길동", reloaded.ContactPersonName);
    }

    [Fact]
    public void SchoolAndContactOnboarding_RequiresBothValuesAndKeepsCompletedValues()
    {
        var repository = new SqliteRepository(_dbPath);
        repository.EnsureCreated();

        Assert.Throws<ArgumentException>(() => repository.SaveSchoolOnboarding("테스트대학교", " "));

        repository.SaveSchoolOnboarding("테스트대학교", "홍길동");
        var attemptedUpdate = repository.SaveSchoolOnboarding("다른대학교", "김담당");

        Assert.Equal("테스트대학교", attemptedUpdate.SchoolName);
        Assert.Equal("홍길동", attemptedUpdate.ContactPersonName);
    }

    [Fact]
    public void SchoolOnlyOnboarding_RemainsIncompleteAndPreservesTheExistingSchool()
    {
        var repository = new SqliteRepository(_dbPath);
        repository.EnsureCreated();
        using (var connection = new SqliteConnection($"Data Source={_dbPath}"))
        {
            connection.Open();
            using var command = connection.CreateCommand();
            command.CommandText = @"UPDATE AppSettings
                                    SET SchoolOnboardingCompleted = 1, SchoolName = '기존대학교'
                                    WHERE Id = 1";
            command.ExecuteNonQuery();
        }

        var incomplete = repository.LoadSchoolOnboarding();
        var saved = repository.SaveSchoolOnboarding("다른대학교", "홍길동");

        Assert.False(incomplete.IsCompleted);
        Assert.Equal("기존대학교", incomplete.SchoolName);
        Assert.Equal("기존대학교", saved.SchoolName);
        Assert.Equal("홍길동", saved.ContactPersonName);
    }

    [Fact]
    public void Reset_ClearsIdentityAndAllowsNewValuesWithoutLegacyReimport()
    {
        var repository = new SqliteRepository(_dbPath);
        repository.EnsureCreated();
        Assert.True(repository.ShouldImportLegacySchoolName());
        var project = repository.CreateProject("유지할 프로젝트", 2027, "1학기");

        repository.ImportLegacySchoolName("기존대학교");
        repository.SaveSchoolOnboarding("다른대학교", "홍길동");
        repository.ResetSchoolOnboarding();
        repository.ImportLegacySchoolName("기존대학교");

        var cleared = new SqliteRepository(_dbPath).LoadSchoolOnboarding();
        Assert.False(cleared.IsCompleted);
        Assert.Equal("", cleared.SchoolName);
        Assert.Equal("", cleared.ContactPersonName);
        Assert.False(repository.ShouldImportLegacySchoolName());
        Assert.Contains(repository.LoadProjects(), candidate => candidate.Id == project.Id);

        var reentered = repository.SaveSchoolOnboarding("새대학교", "김담당");
        Assert.Equal("새대학교", reentered.SchoolName);
        Assert.Equal("김담당", reentered.ContactPersonName);
    }

    [Fact]
    public void PlaceholderSchoolName_IsClearedAndNotImported()
    {
        var repository = new SqliteRepository(_dbPath);
        repository.EnsureCreated();

        repository.ImportLegacySchoolName("a");

        Assert.Equal("", repository.LoadSchoolOnboarding().SchoolName);

        using (var connection = new SqliteConnection($"Data Source={_dbPath}"))
        {
            connection.Open();
            using var command = connection.CreateCommand();
            command.CommandText = @"UPDATE AppSettings SET SchoolName = 'a' WHERE Id = 1";
            command.ExecuteNonQuery();
        }

        Assert.Equal("", repository.LoadSchoolOnboarding().SchoolName);
    }

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        if (File.Exists(_dbPath))
            File.Delete(_dbPath);
    }
}
