using Microsoft.Data.Sqlite;
using System.Text.RegularExpressions;
using TimetableScheduler.Data;

namespace TimetableScheduler.Data.Tests;

public sealed class DbmlSchemaDocumentationTests : IDisposable
{
    private readonly string _dbPath = Path.Combine(Path.GetTempPath(), $"timetable-dbml-{Guid.NewGuid():N}.db");

    [Fact]
    public void CurrentDbmlDocumentsEveryEffectiveSqliteTableAndColumn()
    {
        var repository = new SqliteRepository(_dbPath);
        repository.EnsureCreated();

        var documented = ParseDbml(Path.Combine(RepositoryRoot(), "docs", "database", "current-sqlite-schema.dbml"));
        using var connection = new SqliteConnection($"Data Source={_dbPath}");
        connection.Open();

        var actualTables = ReadStrings(
            connection,
            "SELECT name FROM sqlite_master WHERE type = 'table' AND name NOT LIKE 'sqlite_%' ORDER BY name");

        Assert.Equal(actualTables, documented.Keys.OrderBy(name => name, StringComparer.Ordinal).ToList());
        foreach (var table in actualTables)
        {
            var actualColumns = ReadStrings(connection, $"SELECT name FROM pragma_table_info('{table}') ORDER BY cid");
            Assert.Equal(
                actualColumns.OrderBy(name => name, StringComparer.Ordinal),
                documented[table].OrderBy(name => name, StringComparer.Ordinal));
        }
    }

    private static Dictionary<string, HashSet<string>> ParseDbml(string path)
    {
        var tables = new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);
        string? currentTable = null;
        var depth = 0;

        foreach (var rawLine in File.ReadLines(path))
        {
            var line = rawLine.Trim();
            if (currentTable is null)
            {
                var match = Regex.Match(line, @"^Table\s+(\w+)\s*\{$");
                if (!match.Success)
                    continue;

                currentTable = match.Groups[1].Value;
                tables.Add(currentTable, new HashSet<string>(StringComparer.Ordinal));
                depth = 1;
                continue;
            }

            if (line.EndsWith("{", StringComparison.Ordinal))
            {
                depth++;
                continue;
            }

            if (line == "}")
            {
                depth--;
                if (depth == 0)
                    currentTable = null;
                continue;
            }

            if (depth != 1
                || line.Length == 0
                || line.StartsWith("//", StringComparison.Ordinal)
                || line.StartsWith("Note:", StringComparison.Ordinal))
                continue;

            var columnName = line.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)[0];
            tables[currentTable].Add(columnName);
        }

        return tables;
    }

    private static List<string> ReadStrings(SqliteConnection connection, string sql)
    {
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        using var reader = command.ExecuteReader();
        var values = new List<string>();
        while (reader.Read())
            values.Add(reader.GetString(0));
        return values;
    }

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

        throw new DirectoryNotFoundException("Repository root was not found.");
    }

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        if (File.Exists(_dbPath))
            File.Delete(_dbPath);
    }
}
