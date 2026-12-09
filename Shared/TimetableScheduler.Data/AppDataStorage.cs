using Microsoft.Data.Sqlite;

namespace TimetableScheduler.Data;

public static class AppDataStorage
{
    public static string ResolveDatabasePath(string directory, params string[] legacyDatabasePaths)
    {
        Directory.CreateDirectory(directory);
        var destination = Path.Combine(directory, "timetable.db");
        if (File.Exists(destination)) return destination;
        var source = legacyDatabasePaths.FirstOrDefault(File.Exists);
        if (source is null) return destination;
        var temporary = Path.Combine(directory, $"migration-{Guid.NewGuid():N}.db");
        try
        {
            SqliteRepository.CopyDatabase(source, temporary);
            new SqliteRepository(temporary).EnsureCreated();
            SqliteConnection.ClearAllPools();
            File.Move(temporary, destination);
            return destination;
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            foreach (var suffix in new[] { "", "-wal", "-shm" }) File.Delete(temporary + suffix);
        }
    }
}
