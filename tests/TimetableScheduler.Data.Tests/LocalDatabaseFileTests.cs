using Microsoft.Data.Sqlite;
using TimetableScheduler.Data;

namespace TimetableScheduler.Data.Tests;

public sealed class LocalDatabaseFileTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(),
        "TimetableScheduler.Data.Tests", Guid.NewGuid().ToString("N"));

    [Fact]
    public void Resolve_MigratesAllProjectsFromExecutableDataIncludingWalChanges()
    {
        var sourcePath = Path.Combine(_root, "app", "data", "timetable.db");
        Directory.CreateDirectory(Path.GetDirectoryName(sourcePath)!);
        var source = new SqliteRepository(sourcePath);
        source.EnsureCreated();
        var first = source.CreateProject("첫 프로젝트");
        var second = source.CreateProject("둘째 프로젝트");

        using var connection = new SqliteConnection($"Data Source={sourcePath};Pooling=False");
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "PRAGMA journal_mode=WAL";
        command.ExecuteNonQuery();
        command.CommandText = "PRAGMA wal_autocheckpoint=0";
        command.ExecuteNonQuery();
        command.CommandText = "CREATE TABLE MigrationMarker (Value TEXT NOT NULL)";
        command.ExecuteNonQuery();
        command.CommandText = "INSERT INTO MigrationMarker VALUES ('wal-data')";
        command.ExecuteNonQuery();

        var destinationPath = Resolve();

        Assert.Equal(Path.Combine(_root, "local", "TimetableScheduler", "timetable.db"), destinationPath);
        var migrated = new SqliteRepository(destinationPath);
        Assert.True(migrated.ProjectExists(first.Id));
        Assert.True(migrated.ProjectExists(second.Id));
        using var migratedConnection = new SqliteConnection($"Data Source={destinationPath};Pooling=False");
        migratedConnection.Open();
        using var markerCommand = migratedConnection.CreateCommand();
        markerCommand.CommandText = "SELECT Value FROM MigrationMarker";
        Assert.Equal("wal-data", markerCommand.ExecuteScalar());
        Assert.True(File.Exists(sourcePath));
    }

    [Fact]
    public void Resolve_KeepsExistingLocalDatabase()
    {
        var localPath = Path.Combine(_root, "local", "TimetableScheduler", "timetable.db");
        Directory.CreateDirectory(Path.GetDirectoryName(localPath)!);
        var local = new SqliteRepository(localPath);
        local.EnsureCreated();
        var kept = local.CreateProject("유지할 프로젝트");

        var sourcePath = Path.Combine(_root, "app", "data", "timetable.db");
        Directory.CreateDirectory(Path.GetDirectoryName(sourcePath)!);
        var source = new SqliteRepository(sourcePath);
        source.EnsureCreated();
        var old = source.CreateProject("이전 프로젝트");

        Assert.Equal(localPath, Resolve());
        Assert.True(local.ProjectExists(kept.Id));
        Assert.False(local.ProjectExists(old.Id));
    }

    [Fact]
    public void Resolve_MigratesFromDocumentsWhenExecutableDataIsAbsent()
    {
        var sourcePath = Path.Combine(_root, "documents", "TIMETABLE AI", "timetable.db");
        Directory.CreateDirectory(Path.GetDirectoryName(sourcePath)!);
        var source = new SqliteRepository(sourcePath);
        source.EnsureCreated();
        var project = source.CreateProject("문서 프로젝트");

        var destinationPath = Resolve();

        Assert.True(new SqliteRepository(destinationPath).ProjectExists(project.Id));
        Assert.True(File.Exists(sourcePath));
    }

    [Fact]
    public void Resolve_DoesNotCreateReplacementWhenOldDatabaseIsInvalid()
    {
        var sourcePath = Path.Combine(_root, "app", "data", "timetable.db");
        Directory.CreateDirectory(Path.GetDirectoryName(sourcePath)!);
        File.WriteAllText(sourcePath, "invalid database");

        Assert.ThrowsAny<Exception>(Resolve);
        Assert.False(File.Exists(Path.Combine(_root, "local", "TimetableScheduler", "timetable.db")));
        Assert.Equal("invalid database", File.ReadAllText(sourcePath));
    }

    private string Resolve() => LocalDatabaseFile.Resolve(
        Path.Combine(_root, "local"), Path.Combine(_root, "app"), Path.Combine(_root, "documents"));

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        if (Directory.Exists(_root))
            Directory.Delete(_root, recursive: true);
    }
}
