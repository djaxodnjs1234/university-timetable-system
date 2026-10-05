using Microsoft.Data.Sqlite;

namespace TimetableScheduler.Data;

public static class LocalDatabaseFile
{
    private const string DbFileName = "timetable.db";

    public static string Resolve(string localAppDataRoot, string appBaseDirectory, string documentsDirectory)
    {
        var directory = Path.Combine(localAppDataRoot, "TimetableScheduler");
        Directory.CreateDirectory(directory);
        var destinationPath = Path.Combine(directory, DbFileName);
        if (File.Exists(destinationPath))
            return destinationPath;

        var previousPaths = new[]
        {
            Path.Combine(appBaseDirectory, "data", DbFileName),
            Path.Combine(documentsDirectory, "TIMETABLE AI", DbFileName),
        };
        foreach (var previousPath in previousPaths)
        {
            if (!File.Exists(previousPath))
                continue;

            CopyVerifiedDatabase(previousPath, destinationPath);
            break;
        }

        return destinationPath;
    }

    private static void CopyVerifiedDatabase(string sourcePath, string destinationPath)
    {
        var temporaryPath = Path.Combine(Path.GetDirectoryName(destinationPath)!,
            $"timetable-migration-{Guid.NewGuid():N}.db");
        try
        {
            using (var source = new SqliteConnection(new SqliteConnectionStringBuilder
                   { DataSource = sourcePath, Mode = SqliteOpenMode.ReadOnly, Pooling = false }.ToString()))
            using (var destination = new SqliteConnection(new SqliteConnectionStringBuilder
                   { DataSource = temporaryPath, Pooling = false }.ToString()))
            {
                source.Open();
                destination.Open();
                source.BackupDatabase(destination);

                using var command = destination.CreateCommand();
                command.CommandText = "PRAGMA journal_mode=DELETE";
                command.ExecuteScalar();
                command.CommandText = "PRAGMA quick_check";
                if (!string.Equals(command.ExecuteScalar()?.ToString(), "ok", StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException($"DB 이동 검증에 실패했습니다: {sourcePath}");
            }

            File.Move(temporaryPath, destinationPath);
        }
        finally
        {
            if (File.Exists(temporaryPath))
                File.Delete(temporaryPath);
        }
    }
}
