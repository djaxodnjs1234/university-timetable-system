using System.Security.Cryptography;
using Dapper;
using Microsoft.Data.Sqlite;
using TimetableScheduler.Data;

namespace TimetableScheduler.Data.Tests;

// First-run example provisioning and tutorial state (schema v16), run against the distributed example.
public sealed class FirstRunExampleTests : IDisposable
{
    private readonly string _directory = Path.Combine(Path.GetTempPath(), "first-run-" + Guid.NewGuid().ToString("N"));
    private readonly string _dbPath;

    public FirstRunExampleTests()
    {
        Directory.CreateDirectory(_directory);
        _dbPath = Path.Combine(_directory, "timetable.db");
    }

    [Fact]
    public void NewDatabaseAddsTheExampleOnceOpensItAndLeavesTheSourceUntouched()
    {
        var sourceHash = SHA256.HashData(File.ReadAllBytes(ExamplePath));
        var repository = Open();
        Assert.Equal(FirstRunGuideStates.ExamplePending, repository.LoadFirstRunGuide().ExampleProjectState);
        var before = repository.LoadProjects().Count;

        var example = repository.ProvisionExampleProject(ExamplePath);

        Assert.NotNull(example);
        Assert.Equal(FirstRunGuideStates.ExampleDone, repository.LoadFirstRunGuide().ExampleProjectState);
        Assert.Equal(example!.Id, repository.LoadLastActiveProjectId());
        Assert.Equal(3, repository.LoadSavedTimetables(example.Id).Count);
        Assert.Equal(before + 1, repository.LoadProjects().Count);

        // Restarting the app (new repository, migrations run again) must not add it a second time.
        var restarted = Open();
        Assert.Null(restarted.ProvisionExampleProject(ExamplePath));
        Assert.Equal(before + 1, restarted.LoadProjects().Count);
        SqliteConnection.ClearAllPools();
        Assert.Equal(sourceHash, SHA256.HashData(File.ReadAllBytes(ExamplePath)));
    }

    [Fact]
    public void DeletedExampleIsNotRestored()
    {
        var repository = Open();
        var example = repository.ProvisionExampleProject(ExamplePath)!;
        repository.DeleteProject(example.Id);

        var restarted = Open();
        Assert.Null(restarted.ProvisionExampleProject(ExamplePath));
        Assert.DoesNotContain(restarted.LoadProjects(), project => project.Name == example.Name);
    }

    [Fact]
    public void ExistingUserDatabaseGetsNoExampleEvenWithoutProjects()
    {
        // A database from an earlier version: everything up to v15, no first-run columns yet.
        var repository = Open();
        var existing = repository.CreateProject("기존 작업");
        repository.SaveLastActiveProjectId(existing.Id);
        repository.DeleteProject(existing.Id);
        using (var connection = new SqliteConnection($"Data Source={_dbPath};Pooling=False"))
        {
            connection.Open();
            connection.Execute(@"ALTER TABLE AppSettings DROP COLUMN ExampleProjectState;
                ALTER TABLE AppSettings DROP COLUMN TutorialState;
                DELETE FROM SchemaMigrations WHERE Version = 16;");
        }
        var projectsBefore = repository.LoadProjects().Select(project => project.Id).ToList();

        var upgraded = Open();

        Assert.Equal(new FirstRunGuideRecord(FirstRunGuideStates.ExampleNotNeeded, null), upgraded.LoadFirstRunGuide());
        Assert.Null(upgraded.ProvisionExampleProject(ExamplePath));
        Assert.Equal(projectsBefore, upgraded.LoadProjects().Select(project => project.Id).ToList());
    }

    [Fact]
    public void InterruptedImportLeavesNoPartialProjectAndIsRetried()
    {
        // This copy fails part-way through the import (after earlier tables were written in the transaction).
        var broken = Path.Combine(_directory, "broken-example.db");
        File.Copy(ExamplePath, broken);
        using (var connection = new SqliteConnection($"Data Source={broken};Pooling=False"))
        {
            connection.Open();
            connection.Execute("ALTER TABLE SavedTimetables ADD COLUMN UnexpectedColumn TEXT NULL");
        }
        var repository = Open();
        var before = repository.LoadProjects().Select(project => project.Id).ToList();

        Assert.ThrowsAny<Exception>(() => repository.ProvisionExampleProject(broken));
        Assert.Equal(FirstRunGuideStates.ExamplePending, repository.LoadFirstRunGuide().ExampleProjectState);
        Assert.Equal(before, repository.LoadProjects().Select(project => project.Id).ToList());
        using (var connection = new SqliteConnection($"Data Source={_dbPath};Pooling=False"))
        {
            connection.Open();
            Assert.Equal(0, connection.ExecuteScalar<long>("SELECT COUNT(*) FROM Professors"));
        }

        Assert.NotNull(Open().ProvisionExampleProject(ExamplePath));
        Assert.Equal(before.Count + 1, repository.LoadProjects().Count);
    }

    [Fact]
    public void TutorialStateIsKeptPerUserDatabase()
    {
        var repository = Open();
        Assert.Null(repository.LoadFirstRunGuide().TutorialState);

        repository.SaveTutorialState(FirstRunGuideStates.TutorialSkipped);
        Assert.Equal(FirstRunGuideStates.TutorialSkipped, Open().LoadFirstRunGuide().TutorialState);
        repository.SaveTutorialState(FirstRunGuideStates.TutorialCompleted);
        Assert.Equal(FirstRunGuideStates.TutorialCompleted, Open().LoadFirstRunGuide().TutorialState);
        Assert.Throws<ArgumentOutOfRangeException>(() => repository.SaveTutorialState("SHOWN"));
    }

    private SqliteRepository Open()
    {
        var repository = new SqliteRepository(_dbPath);
        repository.EnsureCreated();
        return repository;
    }

    private static string ExamplePath =>
        Path.Combine(RepositoryRoot(), "docs", "examples", "2026-1학기_예시프로젝트.db");

    private static string RepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null)
        {
            if (Directory.Exists(Path.Combine(directory.FullName, "Shared"))
                && Directory.Exists(Path.Combine(directory.FullName, "docs")))
                return directory.FullName;
            directory = directory.Parent;
        }
        throw new DirectoryNotFoundException("Repository root not found.");
    }

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        Directory.Delete(_directory, recursive: true);
    }
}
