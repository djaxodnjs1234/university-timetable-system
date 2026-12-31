using System.IO.Compression;
using System.Text;
using TimetableScheduler.Services;

namespace TimetableScheduler.Data.Tests;

public sealed class AppDiagnosticLogTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "timetable-diagnostics-" + Guid.NewGuid().ToString("N"));
    private string Logs => Path.Combine(_root, "logs");
    private string Today => Path.Combine(Logs, $"app-{DateTime.Now:yyyyMMdd}.log");
    private AppDiagnosticLog CreateLog() => new(Logs, "1.2.5");

    [Fact]
    public void WritesSessionVersionAndExceptionWithoutLosingConcurrentEvents()
    {
        var log = CreateLog();
        Parallel.For(0, 100, index => Assert.True(log.Write("화면 이동", "route-" + index)));
        Assert.True(log.Write("저장 실패", exception: new InvalidOperationException("test failure")));
        var text = File.ReadAllText(Today);
        Assert.Equal(100, text.Split("화면 이동").Length - 1);
        Assert.Contains("v1.2.5", text);
        Assert.Contains("PID ", text);
        Assert.Contains("InvalidOperationException: test failure", text);
    }

    [Fact]
    public void RetainsFourteenDaysAndNeverDeletesUnrelatedFiles()
    {
        Directory.CreateDirectory(Logs);
        var old = Path.Combine(Logs, $"app-{DateTime.Now.AddDays(-14):yyyyMMdd}.log");
        var oldErrors = Path.Combine(Logs, $"errors-{DateTime.Now.AddDays(-40):yyyyMMdd}.log");
        var boundary = Path.Combine(Logs, $"app-{DateTime.Now.AddDays(-13):yyyyMMdd}.previous.log");
        var database = Path.Combine(Logs, "timetable.db");
        foreach (var path in new[] { old, oldErrors, boundary, database }) File.WriteAllText(path, "keep data");
        Assert.True(CreateLog().Write("앱 실행"));
        Assert.False(File.Exists(old));
        Assert.False(File.Exists(oldErrors));
        Assert.Equal("keep data", File.ReadAllText(boundary));
        Assert.Equal("keep data", File.ReadAllText(database));
    }

    [Fact]
    public void RotatesAtOneMegabyteAndKeepsOnlyTheMostRecentPreviousFile()
    {
        Directory.CreateDirectory(Logs);
        File.WriteAllText(Today, new string('a', AppDiagnosticLog.MaximumLogBytes));
        var log = CreateLog();
        Assert.True(log.Write("first rotation"));
        var previous = Path.Combine(Logs, $"app-{DateTime.Now:yyyyMMdd}.previous.log");
        Assert.Equal(AppDiagnosticLog.MaximumLogBytes, new FileInfo(previous).Length);
        File.WriteAllText(Today, new string('b', AppDiagnosticLog.MaximumLogBytes));
        Assert.True(log.Write("second rotation"));
        Assert.StartsWith("b", File.ReadAllText(previous));
        Assert.Contains("second rotation", File.ReadAllText(Today));
        Assert.Equal(2, Directory.GetFiles(Logs).Length);
    }

    [Fact]
    public void LoggingFailureDoesNotThrowAndOversizedErrorsAreBounded()
    {
        Directory.CreateDirectory(_root);
        var blocked = Path.Combine(_root, "not-a-directory");
        File.WriteAllText(blocked, "original");
        Assert.False(new AppDiagnosticLog(blocked, "test").Write("startup"));
        Assert.Equal("original", File.ReadAllText(blocked));
        Assert.True(CreateLog().Write("oversized", new string('가', 1000000)));
        Assert.True(new FileInfo(Today).Length < 65000);
        Assert.Contains("[truncated]", File.ReadAllText(Today));
    }

    [Fact]
    public void BundleIncludesLogsAndCrashDetailsButExcludesProjectDataAndOtherFiles()
    {
        var log = CreateLog();
        log.Write("앱 실행");
        File.WriteAllText(Path.Combine(Logs, "startup-host.txt"), "host evidence");
        File.WriteAllText(Path.Combine(Logs, "timetable.db"), "private database");
        File.WriteAllText(Path.Combine(Logs, "backup.zip"), "private backup");
        File.WriteAllText(Path.Combine(Logs, "notes.txt"), "private note");
        Directory.CreateDirectory(Path.Combine(Logs, "nested"));
        File.WriteAllText(Path.Combine(Logs, "nested", "startup-check.txt"), "nested data");
        var destination = Path.Combine(Logs, "support.zip");
        log.CreateBundle(destination, "오류 있는 모듈: TENXWGuard64_127.dll");
        using var archive = ZipFile.OpenRead(destination);
        var names = archive.Entries.Select(entry => entry.FullName).ToArray();
        Assert.Contains("system-info.txt", names);
        Assert.Contains("windows-crash-events.txt", names);
        Assert.Contains("먼저 읽어주세요.txt", names);
        Assert.Contains("logs/startup-host.txt", names);
        Assert.Contains("logs/" + Path.GetFileName(Today), names);
        Assert.DoesNotContain(names, name => name.EndsWith(".db") || name.EndsWith(".zip") || name.Contains("notes") || name.Contains("nested"));
        using var reader = new StreamReader(archive.GetEntry("windows-crash-events.txt")!.Open(), Encoding.UTF8);
        Assert.Contains("오류 있는 모듈: TENXWGuard64_127.dll", reader.ReadToEnd());
        Assert.Equal("private database", File.ReadAllText(Path.Combine(Logs, "timetable.db")));
    }

    [Fact]
    public void BundleKeepsTheEndOfHugeLogsAndExplainsTruncation()
    {
        Directory.CreateDirectory(Logs);
        var source = Path.Combine(Logs, "startup-host.txt");
        File.WriteAllText(source, new string('x', 2 * AppDiagnosticLog.MaximumLogBytes) + "LATEST FAILURE");
        var destination = Path.Combine(_root, "support.zip");
        CreateLog().CreateBundle(destination, "unavailable");
        using var archive = ZipFile.OpenRead(destination);
        var entry = archive.GetEntry("logs/startup-host.txt")!;
        Assert.Equal(AppDiagnosticLog.MaximumLogBytes, entry.Length);
        using var reader = new StreamReader(entry.Open());
        Assert.EndsWith("LATEST FAILURE", reader.ReadToEnd());
        using var notes = new StreamReader(archive.GetEntry("먼저 읽어주세요.txt")!.Open());
        Assert.Contains("Latest 1048576 bytes only: startup-host.txt", notes.ReadToEnd());
    }

    [Fact]
    public void BundleWorksBeforeFirstAppStartAndRefusesNonZipDestinations()
    {
        Directory.CreateDirectory(_root);
        var destination = Path.Combine(_root, "support.zip");
        CreateLog().CreateBundle(destination, "No events found.");
        using var archive = ZipFile.OpenRead(destination);
        Assert.Equal(3, archive.Entries.Count);
        var database = Path.Combine(_root, "timetable.db");
        File.WriteAllText(database, "original");
        Assert.Throws<ArgumentException>(() => CreateLog().CreateBundle(database, "events"));
        Assert.Equal("original", File.ReadAllText(database));
        Assert.Empty(Directory.GetFiles(_root, "*.tmp"));
    }

    [Fact]
    public void BundleFailureLeavesExistingDestinationAndNoTemporaryFile()
    {
        Directory.CreateDirectory(_root);
        var destination = Path.Combine(_root, "support.zip");
        File.WriteAllText(destination, "original");
        using (var locked = new FileStream(destination, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
        {
            var error = Record.Exception(() => CreateLog().CreateBundle(destination, "events"));
            Assert.True(error is IOException or UnauthorizedAccessException);
        }
        Assert.Equal("original", File.ReadAllText(destination));
        Assert.Empty(Directory.GetFiles(_root, "*.tmp"));
    }

    [Fact]
    public void BundleCapsTotalLogPayloadAndListsOmittedLogs()
    {
        Directory.CreateDirectory(Logs);
        for (var index = 0; index < 40; index++)
            File.WriteAllText(Path.Combine(Logs, $"app-{DateTime.Now.AddDays(-index):yyyyMMdd}.log"),
                new string('x', AppDiagnosticLog.MaximumLogBytes));
        var destination = Path.Combine(_root, "support.zip");
        CreateLog().CreateBundle(destination, "events");
        using var archive = ZipFile.OpenRead(destination);
        Assert.Equal(32 * 1024 * 1024, archive.Entries.Where(entry => entry.FullName.StartsWith("logs/")).Sum(entry => entry.Length));
        using var notes = new StreamReader(archive.GetEntry("먼저 읽어주세요.txt")!.Open());
        Assert.Contains("Older logs omitted: bundle size limit.", notes.ReadToEnd());
    }

    public void Dispose()
    {
        if (Directory.Exists(_root)) Directory.Delete(_root, recursive: true);
    }
}
