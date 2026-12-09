using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Data.Sqlite;
using TimetableScheduler.Data;
using TimetableScheduler.Domain;
using TimetableScheduler.Solver;
using TimetableScheduler.ViewModel;

// Builds (--create) and checks (--verify) the distributed example project from example-seed.json.
// The seed reuses the 2026-1 composition (hours, blocks, grades, sections, rules) with names taken
// from the SNU CSE public pages listed in the seed; see docs/example-sources.md.
if (args.Length != 2 || args[0] is not ("--create" or "--verify"))
    throw new ArgumentException("Usage: ReleaseExample --create|--verify <example.db>");

var examplePath = Path.GetFullPath(args[1]);
var seed = ExampleSeed.Load(Path.Combine(AppContext.BaseDirectory, "example-seed.json"));
var scratch = Path.Combine(Path.GetTempPath(), "timetable-release-example-" + Guid.NewGuid().ToString("N"));
Directory.CreateDirectory(scratch);
try
{
    if (args[0] == "--create")
        await Create(seed, examplePath, scratch);
    await Verify(seed, examplePath, scratch);
}
finally
{
    SqliteConnection.ClearAllPools();
    Directory.Delete(scratch, recursive: true);
}

static async Task Create(ExampleSeed seed, string examplePath, string scratch)
{
    var source = new SqliteRepository(Path.Combine(scratch, "source.db"));
    var workspace = new WorkspaceService(source);
    var project = workspace.CreateEmptyProject(seed.ProjectName, seed.AcademicYear, seed.Semester);
    foreach (var professor in seed.Input.Professors) workspace.AddProfessor(professor.Clone());
    foreach (var room in seed.Input.Rooms) workspace.AddRoom(room.Clone());
    foreach (var course in seed.Input.Courses) workspace.AddCourse(course.Clone());
    foreach (var group in seed.Input.CrossGroups) workspace.AddCrossGroup(group.Clone());
    foreach (var scenario in seed.Input.RetakeScenarios) workspace.AddRetake(scenario.Clone());
    workspace.UpdateSchedulePolicy(seed.Input.SchedulePolicy);
    // Unavailable times live in ProfessorTimePreferences, saved the same way the professor page saves them.
    foreach (var professor in seed.Input.Professors)
        workspace.SaveProfessorTimePreferences(professor.Id, professor.UnavailableSlots.Select(slot =>
            new ProfessorTimePreferenceRecord(project.Id, professor.Id, slot.Day, slot.Period, ProjectInputState.Unavailable)));
    workspace.Reload();
    CheckSameInput(seed.Input, source.LoadAll(project.Id), "Stored input differs from the seed.");

    var result = await Generate(workspace, seed.SavedTimetableNames.Count);
    foreach (var (name, solution) in seed.SavedTimetableNames.Zip(result.Solutions))
    {
        var errors = TimetableValidator.Validate(workspace, solution, solution.LunchPeriodsByDay)
            .Where(issue => issue.IsError).ToList();
        Check(errors.Count == 0, string.Join(Environment.NewLine, errors.Select(issue => $"{issue.Code}: {issue.Description}")));
        workspace.SaveTimetable(name, solution, lunchPeriodsByDay: solution.LunchPeriodsByDay);
    }
    if (File.Exists(examplePath)) File.Delete(examplePath);
    Directory.CreateDirectory(Path.GetDirectoryName(examplePath)!);
    source.ExportProject(project.Id, examplePath);
    SqliteConnection.ClearAllPools();
}

static async Task Verify(ExampleSeed seed, string examplePath, string scratch)
{
    var originalHash = SHA256.HashData(File.ReadAllBytes(examplePath));
    CheckNoLocalPaths(examplePath);
    var backup = new SqliteRepository(examplePath);
    var example = backup.LoadProjects().Single();
    Check(example.Name == seed.ProjectName, "The example must keep the practice-example project name.");
    Check(!backup.LoadSchoolOnboarding().IsCompleted, "Example must not contain local school or contact settings.");

    var input = backup.LoadAll(example.Id);
    CheckSameInput(seed.Input, input, "Example input differs from the seed.");
    Check(input.Professors.All(professor => seed.OfficialProfessorNames.Contains(professor.Name)),
        "Professor names must come from the official SNU CSE faculty page.");
    Check(input.Courses.All(course => seed.OfficialCourseNames.Contains(course.Name) || seed.GenericCourseNames.Contains(course.Name)),
        "Course names must come from the official SNU CSE course page or the listed generic names.");
    CheckRelations(input);

    var receiver = new SqliteRepository(Path.Combine(scratch, "receiver.db"));
    var receivingWorkspace = new WorkspaceService(receiver);
    var existing = receivingWorkspace.CreateEmptyProject("기존 프로젝트 보존 확인", 2026, "2학기");
    receivingWorkspace.AddProfessor(new Professor { Id = "OWN-P", Name = "기존 교수 보존 확인" });
    receiver.SaveSchoolOnboarding("기존 학교", "기존 담당자");
    var before = JsonSerializer.Serialize(receiver.LoadAll(existing.Id));
    var first = receiver.ImportProject(examplePath);
    var second = receiver.ImportProject(examplePath);
    Check(first.Id != second.Id && first.Id != example.Id && second.Name == example.Name + " (1)",
        "Repeated imports must create separate projects.");
    Check(before == JsonSerializer.Serialize(receiver.LoadAll(existing.Id)), "Existing project was modified.");
    Check(receiver.LoadSchoolOnboarding() == new SchoolOnboardingRecord(true, "기존 학교", "기존 담당자"),
        "Receiver contact settings were modified.");
    Check(receiver.LoadLastActiveProjectId() == existing.Id, "Import switched the active project.");

    receivingWorkspace.SelectProject(first.Id);
    CheckSameInput(seed.Input, receiver.LoadAll(first.Id), "Imported input differs from the seed.");
    Check(receivingWorkspace.SavedTimetables.Select(saved => saved.Name).Order().SequenceEqual(seed.SavedTimetableNames.Order()),
        "Saved example timetables were lost or renamed.");
    var expectedPeriods = input.Courses.Where(course => !course.IsSchoolFixed).Sum(course => course.HoursPerWeek);
    foreach (var saved in receivingWorkspace.SavedTimetables)
    {
        Check(saved.Assignments.Select(row => (row.CourseId, row.Day, row.Period)).Distinct().Count() == expectedPeriods,
            $"{saved.Name}: every course must be placed for its weekly hours ({expectedPeriods} periods).");
        var errors = receivingWorkspace.ValidateSavedTimetable(saved).Where(issue => issue.IsError).ToList();
        Check(errors.Count == 0, $"{saved.Name}: " + string.Join("; ", errors.Select(issue => $"{issue.Code} {issue.Description}")));
    }

    await Generate(receivingWorkspace, seed.SavedTimetableNames.Count);
    var transferPath = Path.Combine(scratch, "round-trip.db");
    receiver.ExportProject(first.Id, transferPath);
    var returned = receiver.ImportProject(transferPath);
    Check(receiver.LoadSavedTimetables(returned.Id).Count == seed.SavedTimetableNames.Count, "Round-trip lost saved timetables.");
    CheckSameInput(seed.Input, receiver.LoadAll(returned.Id), "Round-trip changed the example input.");
    Check(before == JsonSerializer.Serialize(receiver.LoadAll(existing.Id)), "Round-trip changed the existing project.");
    SqliteConnection.ClearAllPools();
    Check(originalHash.SequenceEqual(SHA256.HashData(File.ReadAllBytes(examplePath))), "Example source was modified.");
    Console.WriteLine(
        $"Example verified: {input.Courses.Count} course sections / {input.Professors.Count} professors / {input.Rooms.Count} rooms " +
        $"match the seed; {seed.SavedTimetableNames.Count} saved timetables x {expectedPeriods} periods pass validation; " +
        "repeated import, regeneration and round-trip preserve existing data.");
}

static void CheckRelations(AppData input)
{
    var professors = input.Professors.Select(professor => professor.Id).ToHashSet();
    var rooms = input.Rooms.Select(room => room.Id).ToHashSet();
    var baseIds = input.Courses.Select(course => DomainHelpers.BaseId(course.Id)).ToHashSet();
    foreach (var course in input.Courses)
    {
        Check(course.BlockStructure.Count == 0 || course.BlockStructure.Sum() == course.HoursPerWeek,
            $"{course.Id}: block structure must add up to the weekly hours.");
        Check(DomainHelpers.CourseProfIds(course).All(professors.Contains), $"{course.Id}: unknown professor.");
        Check(course.FixedRooms.Concat(course.UnavailableRooms).All(rooms.Contains), $"{course.Id}: unknown room.");
        Check(course.IsSchoolFixed || course.FixedRooms.Count == 0 || course.FixedRooms.All(id => !course.UnavailableRooms.Contains(id)),
            $"{course.Id}: a room is both fixed and unavailable.");
    }
    Check(input.CrossGroups.All(group => group.BaseIds.All(baseIds.Contains)), "Cross group refers to a missing course.");
}

static void CheckNoLocalPaths(string path)
{
    using var connection = new SqliteConnection(new SqliteConnectionStringBuilder
    {
        DataSource = path, Mode = SqliteOpenMode.ReadOnly, Pooling = false,
    }.ToString());
    connection.Open();
    var tables = new List<string>();
    using (var command = connection.CreateCommand())
    {
        command.CommandText = "SELECT name FROM sqlite_master WHERE type='table'";
        using var reader = command.ExecuteReader();
        while (reader.Read()) tables.Add(reader.GetString(0));
    }
    foreach (var table in tables)
    {
        using var command = connection.CreateCommand();
        command.CommandText = $"SELECT * FROM \"{table}\"";
        using var reader = command.ExecuteReader();
        while (reader.Read())
            for (var i = 0; i < reader.FieldCount; i++)
                if (reader.GetValue(i) is string text)
                    Check(!text.Contains(@":\") && !text.Contains(@"\Users\") && !text.Contains("/Users/")
                          && !text.Contains(Environment.UserName, StringComparison.OrdinalIgnoreCase)
                          && !text.Contains(Environment.MachineName, StringComparison.OrdinalIgnoreCase),
                        $"Table {table} contains a local path or machine-specific value.");
    }
}

static void CheckSameInput(AppData expected, AppData actual, string message)
{
    string left = Canonical(expected), right = Canonical(actual);
    if (left == right) return;
    var at = left.Zip(right).TakeWhile(pair => pair.First == pair.Second).Count();
    var from = Math.Max(0, at - 120);
    throw new InvalidOperationException($"{message}{Environment.NewLine}seed:   ...{left[from..Math.Min(left.Length, at + 80)]}" +
        $"{Environment.NewLine}stored: ...{right[from..Math.Min(right.Length, at + 80)]}");
}

static string Canonical(AppData data) => JsonSerializer.Serialize(new
{
    Courses = data.Courses.OrderBy(course => course.Id, StringComparer.Ordinal).Select(course => new
    {
        course.Id, course.Name, course.Grade, course.HoursPerWeek, course.CourseType, course.ProfessorId,
        course.ExpectedEnrollment, course.Section, course.Department, course.IsFixed, course.IsSchoolFixed,
        course.SchoolFixedTargetGrade, course.BlockStructure,
        FixedRooms = course.FixedRooms.Order(StringComparer.Ordinal),
        UnavailableRooms = course.UnavailableRooms.Order(StringComparer.Ordinal),
        CoteachProfs = course.CoteachProfs.Order(StringComparer.Ordinal),
        FixedSlots = course.FixedSlots.OrderBy(slot => slot.Day).ThenBy(slot => slot.Period),
    }),
    Professors = data.Professors.OrderBy(professor => professor.Id, StringComparer.Ordinal).Select(professor => new
    {
        professor.Id, professor.Name,
        UnavailableSlots = professor.UnavailableSlots.OrderBy(slot => slot.Day).ThenBy(slot => slot.Period),
    }),
    Rooms = data.Rooms.OrderBy(room => room.Id, StringComparer.Ordinal),
    CrossGroups = data.CrossGroups.OrderBy(group => group.Id, StringComparer.Ordinal)
        .Select(group => new { group.Id, BaseIds = group.BaseIds.Order(StringComparer.Ordinal) }),
    RetakeScenarios = data.RetakeScenarios.OrderBy(scenario => scenario.CurrentGrade).ThenBy(scenario => scenario.RetakeBaseId, StringComparer.Ordinal),
    data.SchedulePolicy,
});

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

static async Task<DiverseSolverResult> Generate(WorkspaceService workspace, int count)
{
    var result = await new SolverService().SolveAsync(workspace,
        new DiverseSolverOptions { TotalSolutions = count, TimeLimitSec = 60, BaseSeed = 2026 });
    Check(result.Solutions.Count >= count, $"Example generated {result.Solutions.Count} of {count} usable candidates ({result.Status}).");
    return result;
}

sealed record ExampleSeed(
    string ProjectName, int AcademicYear, string Semester,
    IReadOnlySet<string> OfficialProfessorNames, IReadOnlySet<string> OfficialCourseNames,
    IReadOnlySet<string> GenericCourseNames, IReadOnlyList<string> SavedTimetableNames, AppData Input)
{
    public static ExampleSeed Load(string path)
    {
        var root = JsonNode.Parse(File.ReadAllText(path))!;
        var project = root["project"]!;
        static HashSet<string> Names(JsonNode node) => node.AsArray().Select(item => item!.GetValue<string>()).ToHashSet();
        var input = root["input"].Deserialize<AppData>() ?? AppData.Empty();
        if (input.Courses.Count == 0) throw new InvalidOperationException("example-seed.json has no usable input.");
        return new ExampleSeed(
            project["name"]!.GetValue<string>(), project["academicYear"]!.GetValue<int>(), project["semester"]!.GetValue<string>(),
            Names(root["officialProfessorNames"]!), Names(root["officialCourseNames"]!), Names(root["genericCourseNames"]!),
            root["savedTimetableNames"]!.AsArray().Select(item => item!.GetValue<string>()).ToList(), input);
    }
}
