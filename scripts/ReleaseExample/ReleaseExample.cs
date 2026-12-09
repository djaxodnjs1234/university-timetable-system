using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.Data.Sqlite;
using TimetableScheduler.Data;
using TimetableScheduler.Domain;
using TimetableScheduler.Solver;
using TimetableScheduler.ViewModel;

if (args.Length != 2 || args[0] is not ("--create" or "--verify"))
    throw new ArgumentException("Usage: ReleaseExample --create|--verify <example.db>");

var examplePath = Path.GetFullPath(args[1]);
var scratch = Path.Combine(Path.GetTempPath(), "timetable-release-example-" + Guid.NewGuid().ToString("N"));
Directory.CreateDirectory(scratch);
try
{
    if (args[0] == "--create")
    {
        var source = new SqliteRepository(Path.Combine(scratch, "source.db"));
        var workspace = new WorkspaceService(source);
        var project = workspace.CreateEmptyProject("2026년 1학기 예시 (연습용)", 2026, "1학기");
        for (var i = 1; i <= 5; i++)
            workspace.AddProfessor(new Professor
            {
                Id = $"DEMO-P{i}", Name = $"예시교수 {i}",
                UnavailableSlots = new() { new TimeSlot(4, 9) }
            });
        for (var i = 1; i <= 3; i++)
            workspace.AddRoom(new Room { Id = $"DEMO-R{i}", Name = $"예시강의실 {100 + i}", Capacity = 60 });
        string[] names = ["프로그래밍 기초", "기초 수학", "컴퓨팅 사고", "자료구조", "컴퓨터구조",
            "알고리즘", "데이터베이스", "운영체제", "소프트웨어공학", "캡스톤 설계"];
        for (var i = 0; i < names.Length; i++)
            workspace.AddCourse(new Course
            {
                Id = $"DEMO{i + 1:00}", Name = names[i], Grade = i / 3 + 1,
                HoursPerWeek = 3, ProfessorId = $"DEMO-P{i % 5 + 1}",
                ExpectedEnrollment = 30, Department = "예시학과", BlockStructure = new() { 2, 1 }
            });
        var result = await Generate(workspace);
        foreach (var (solution, index) in result.Solutions.Take(3).Select((solution, index) => (solution, index)))
        {
            var errors = TimetableValidator.Validate(workspace, solution, solution.LunchPeriodsByDay)
                .Where(issue => issue.IsError).ToList();
            Check(errors.Count == 0, string.Join(Environment.NewLine, errors.Select(issue => $"{issue.Code}: {issue.Description}")));
            var saved = workspace.SaveTimetable($"예시 시간표 {index + 1}", solution,
                lunchPeriodsByDay: solution.LunchPeriodsByDay);
            Check(!workspace.ValidateSavedTimetable(saved).Any(issue => issue.IsError), "Generated example has validation errors.");
        }
        Check(workspace.SavedTimetables.Count == 3, "Three example timetables are required.");
        Directory.CreateDirectory(Path.GetDirectoryName(examplePath)!);
        source.ExportProject(project.Id, examplePath);
    }

    var originalHash = SHA256.HashData(File.ReadAllBytes(examplePath));
    var backup = new SqliteRepository(examplePath);
    var example = backup.LoadProjects().Single();
    Check(!backup.LoadSchoolOnboarding().IsCompleted, "Example must not contain local contact settings.");
    var input = backup.LoadAll(example.Id);
    Check(input.Courses.Count == 10 && input.Professors.Count == 5 && input.Rooms.Count == 3,
        "Unexpected example input.");
    Check(input.Professors.All(professor => professor.Name.StartsWith("예시교수 ")),
        "Only synthetic professor names may be distributed.");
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
    Check(receivingWorkspace.SavedTimetables.Count == 3, "Saved example timetables were lost.");
    foreach (var saved in receivingWorkspace.SavedTimetables)
    {
        Check(saved.Assignments.Select(row => (row.CourseId, row.Day, row.Period)).Distinct().Count() == 30,
            "Example must contain thirty teaching periods.");
        Check(!receivingWorkspace.ValidateSavedTimetable(saved).Any(issue => issue.IsError),
            "Imported timetable has validation errors.");
    }
    await Generate(receivingWorkspace);
    var transferPath = Path.Combine(scratch, "round-trip.db");
    receiver.ExportProject(first.Id, transferPath);
    var returned = receiver.ImportProject(transferPath);
    Check(receiver.LoadSavedTimetables(returned.Id).Count == 3, "Round-trip lost saved timetables.");
    Check(before == JsonSerializer.Serialize(receiver.LoadAll(existing.Id)), "Round-trip changed the existing project.");
    Check(originalHash.SequenceEqual(SHA256.HashData(File.ReadAllBytes(examplePath))), "Example source was modified.");
    Console.WriteLine("Example verified: synthetic input 10 courses / 5 professors / 3 rooms; 3 saved timetables x 30 periods; repeated import, regeneration and round-trip preserve existing data.");
}
finally
{
    SqliteConnection.ClearAllPools();
    Directory.Delete(scratch, recursive: true);
}

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

static async Task<DiverseSolverResult> Generate(WorkspaceService workspace)
{
    var result = await new SolverService().SolveAsync(workspace,
        new DiverseSolverOptions { TotalSolutions = 3, TimeLimitSec = 10 });
    Check(result.Solutions.Count >= 3, "Example did not generate three usable candidates.");
    return result;
}
