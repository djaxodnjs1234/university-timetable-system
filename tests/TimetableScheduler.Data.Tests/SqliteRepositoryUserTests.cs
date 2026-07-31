using Microsoft.Data.Sqlite;
using TimetableScheduler.Data;

namespace TimetableScheduler.Data.Tests;

public sealed class SqliteRepositoryUserTests : IDisposable
{
    private readonly string _tempDir;
    private readonly SqliteRepository _repo;

    public SqliteRepositoryUserTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), "TimetableScheduler.Data.Tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_tempDir);

        _repo = CreateRepository("app.db");
        _repo.EnsureCreated();
    }

    [Fact]
    public void EnsureCreated_AllowsLoadingEmptyUsers()
    {
        var users = _repo.LoadUsers();

        Assert.Empty(users);
    }

    [Fact]
    public void TryCreateUser_StoresUserAndRejectsDuplicateId()
    {
        Assert.True(_repo.TryCreateUser("student01", "password", "Student One"));
        Assert.False(_repo.TryCreateUser("student01", "changed", "Duplicate Student"));

        var user = Assert.Single(_repo.LoadUsers());
        Assert.Equal("student01", user.Id);
        Assert.Equal("password", user.Password);
        Assert.Equal("Student One", user.DisplayName);
        Assert.True(user.CreatedAt > DateTime.MinValue);
    }

    [Fact]
    public void FindUserByCredentials_ReturnsUserOnlyWhenIdAndPasswordMatch()
    {
        Assert.True(_repo.TryCreateUser("admin", "pw1234", "Admin"));

        var matched = _repo.FindUserByCredentials("admin", "pw1234");
        var wrongPassword = _repo.FindUserByCredentials("admin", "wrong");
        var wrongId = _repo.FindUserByCredentials("missing", "pw1234");

        Assert.NotNull(matched);
        Assert.Equal("admin", matched.Id);
        Assert.Equal("Admin", matched.DisplayName);
        Assert.Null(wrongPassword);
        Assert.Null(wrongId);
    }

    [Fact]
    public void ExportTo_WritesReadableCopyWithUsers()
    {
        Assert.True(_repo.TryCreateUser("backup-user", "pw", "Backup User"));
        var backupPath = Path.Combine(_tempDir, "backup.db");

        _repo.ExportTo(backupPath);

        var backup = new SqliteRepository(backupPath);
        backup.EnsureCreated();
        var restored = backup.FindUserByCredentials("backup-user", "pw");

        Assert.True(File.Exists(backupPath));
        Assert.NotNull(restored);
        Assert.Equal("Backup User", restored.DisplayName);
    }

    [Fact]
    public void ReplaceWith_UsesSourceDatabaseAndKeepsSchemaUsable()
    {
        Assert.True(_repo.TryCreateUser("before", "pw", "Before"));

        var source = CreateRepository("source.db");
        source.EnsureCreated();
        Assert.True(source.TryCreateUser("after", "pw", "After"));

        _repo.ReplaceWith(source.DbPath);

        Assert.Null(_repo.FindUserByCredentials("before", "pw"));
        Assert.NotNull(_repo.FindUserByCredentials("after", "pw"));
        Assert.True(_repo.TryCreateUser("new-user", "pw", "New User"));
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
}
