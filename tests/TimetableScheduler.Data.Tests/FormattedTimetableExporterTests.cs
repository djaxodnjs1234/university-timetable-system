using ClosedXML.Excel;
using TimetableScheduler.Domain;

namespace TimetableScheduler.Data.Tests;

public sealed class FormattedTimetableExporterTests : IDisposable
{
    private readonly string _tempDir;

    public FormattedTimetableExporterTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), "TimetableScheduler.Data.Tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_tempDir);
    }

    [Fact]
    public void Export_WritesWorkbookThatRoundTripsAssignmentRows()
    {
        var rows = new[]
        {
            new TimetableAssignmentRow("CS101", 0, 1, "R101", "a1"),
            new TimetableAssignmentRow("CS101", 0, 2, "R101", "a2"),
        };
        var courses = new[]
        {
            new Course
            {
                Id = "CS101",
                Name = "자료구조",
                Grade = 2,
                HoursPerWeek = 2,
                ProfessorId = "P001",
                Section = 1,
                CourseType = "전필",
            },
        };
        var professors = new[]
        {
            new Professor { Id = "P001", Name = "김교수" },
        };
        var rooms = new[]
        {
            new Room { Id = "R101", Name = "공학관 101", Capacity = 40 },
        };
        var path = Path.Combine(_tempDir, "formatted-export.xlsx");

        FormattedTimetableExporter.Export(
            "검증 시간표",
            rows,
            courses,
            professors,
            path,
            rooms,
            schedulePolicy: new SchedulePolicy { LunchMode = LunchPolicyMode.BanPeriod5 });

        var imported = TimetableXlsxService.Import(path);

        Assert.True(File.Exists(path));
        Assert.Equal(
            rows.Select(row => (row.CourseId, row.Day, row.Period, row.RoomId)),
            imported.Select(row => (row.CourseId, row.Day, row.Period, row.RoomId)));
    }

    [Fact]
    public void Export_WritesExpectedPreviewSheetsAndHiddenDataSheet()
    {
        var rows = new[]
        {
            new TimetableAssignmentRow("CS101", 0, 1, "R101", "a1"),
            new TimetableAssignmentRow("CS101", 0, 2, "R101", "a2"),
            new TimetableAssignmentRow("CS102", 1, 3, "R102", "a3"),
        };
        var courses = new[]
        {
            new Course
            {
                Id = "CS101",
                Name = "자료구조",
                Grade = 2,
                HoursPerWeek = 2,
                ProfessorId = "P001",
                Section = 1,
                CourseType = "전필",
            },
            new Course
            {
                Id = "CS102",
                Name = "운영체제",
                Grade = 3,
                HoursPerWeek = 1,
                ProfessorId = "P002",
                Section = 1,
                CourseType = "전선",
            },
        };
        var professors = new[]
        {
            new Professor { Id = "P001", Name = "김교수" },
            new Professor { Id = "P002", Name = "이교수" },
        };
        var rooms = new[]
        {
            new Room { Id = "R101", Name = "공학관 101", Capacity = 40 },
            new Room { Id = "R102", Name = "공학관 102", Capacity = 40 },
        };
        var path = Path.Combine(_tempDir, "preview-sheets.xlsx");

        FormattedTimetableExporter.Export(
            "확정 시간표",
            rows,
            courses,
            professors,
            path,
            rooms,
            schedulePolicy: new SchedulePolicy { LunchMode = LunchPolicyMode.BanPeriod5 });

        using var workbook = new XLWorkbook(path);
        var unifiedText = string.Join(
            "\n",
            workbook.Worksheet("통합 시간표").CellsUsed().Select(cell => cell.GetString()));
        var dataSheet = workbook.Worksheet("데이터");

        Assert.Contains(workbook.Worksheets, sheet => sheet.Name == "통합 시간표");
        Assert.Contains(workbook.Worksheets, sheet => sheet.Name == "학년별_2학년");
        Assert.Contains(workbook.Worksheets, sheet => sheet.Name == "학년별_3학년");
        Assert.Contains(workbook.Worksheets, sheet => sheet.Name == "교수별_김교수");
        Assert.Contains(workbook.Worksheets, sheet => sheet.Name == "교수별_이교수");
        Assert.Contains(workbook.Worksheets, sheet => sheet.Name == "강의실별_공학관 101");
        Assert.Contains(workbook.Worksheets, sheet => sheet.Name == "강의실별_공학관 102");
        Assert.Equal(XLWorksheetVisibility.Hidden, dataSheet.Visibility);
        Assert.Contains("자료구조", unifiedText);
        Assert.Contains("운영체제", unifiedText);
        Assert.Equal("CS101", dataSheet.Cell(2, 1).GetString());
        Assert.Equal("R102", dataSheet.Cell(4, 4).GetString());
    }

    public void Dispose()
    {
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
}
