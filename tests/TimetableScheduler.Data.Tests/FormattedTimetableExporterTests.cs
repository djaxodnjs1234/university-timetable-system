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

    [Fact]
    public void Export_WritesDaySpecificLunchLabelsOnEveryTimetableSheet()
    {
        var rows = new[]
        {
            new TimetableAssignmentRow("CS101", 0, 1, "R101", "a1"),
        };
        var courses = new[]
        {
            new Course { Id = "CS101", Name = "자료구조", Grade = 2, HoursPerWeek = 1, ProfessorId = "P001" },
        };
        var professors = new[] { new Professor { Id = "P001", Name = "김교수" } };
        var rooms = new[] { new Room { Id = "R101", Name = "공학관 101", Capacity = 40 } };
        var path = Path.Combine(_tempDir, "lunch-labels.xlsx");
        var lunchPeriods = new Dictionary<int, int>
        {
            [0] = 4,
            [1] = 5,
            [2] = 4,
            [3] = 5,
            [4] = 4,
        };

        FormattedTimetableExporter.Export(
            "점심시간 검증",
            rows,
            courses,
            professors,
            path,
            rooms,
            lunchPeriodsByDay: lunchPeriods);

        using var workbook = new XLWorkbook(path);
        foreach (var sheet in workbook.Worksheets.Where(sheet => sheet.Name != "데이터"))
        {
            Assert.Equal("점심시간", sheet.Cell(9, 2).GetString());
            Assert.Equal("점심시간", sheet.Cell(10, 3).GetString());
            Assert.Equal("점심시간", sheet.Cell(9, 4).GetString());
            Assert.Equal("점심시간", sheet.Cell(10, 5).GetString());
            Assert.Equal("점심시간", sheet.Cell(9, 6).GetString());
        }
    }

    [Fact]
    public void Export_UsesUpdatedAcademicLevelNamesAndA4SinglePageSettings()
    {
        var rows = new[] { new TimetableAssignmentRow("CS101", 0, 1, "R101", "a1") };
        var courses = new[]
        {
            new Course { Id = "CS101", Name = "자료구조", Grade = 6, HoursPerWeek = 1, ProfessorId = "P001" },
        };
        var professors = new[] { new Professor { Id = "P001", Name = "김교수" } };
        var rooms = new[] { new Room { Id = "R101", Name = "공학관 101", Capacity = 40 } };
        var levels = AcademicLevels.DefaultDefinitions().ToList();
        levels.Add(new AcademicLevelDefinition(6, "전공 1학년", "#E1F5FE", AcademicLevelKind.Undergraduate, 5));
        var path = Path.Combine(_tempDir, "academic-level-export.xlsx");

        FormattedTimetableExporter.Export(
            "학년 출력 검증",
            rows,
            courses,
            professors,
            path,
            rooms,
            schedulePolicy: new SchedulePolicy { AcademicLevels = levels });

        using var workbook = new XLWorkbook(path);
        Assert.Contains(workbook.Worksheets, sheet => sheet.Name == "학년별_전공 1학년");
        var timetable = workbook.Worksheet("통합 시간표");
        var legend = timetable.CellsUsed().Single(cell => cell.GetString() == "범례");
        Assert.Equal(2, legend.Address.ColumnNumber);
        foreach (var sheet in workbook.Worksheets.Where(sheet => sheet.Name != "데이터"))
        {
            Assert.Equal(XLPaperSize.A4Paper, sheet.PageSetup.PaperSize);
            Assert.Equal(XLPageOrientation.Landscape, sheet.PageSetup.PageOrientation);
            Assert.Equal(1, sheet.PageSetup.PagesWide);
            Assert.Equal(1, sheet.PageSetup.PagesTall);
            var used = sheet.RangeUsed()!.RangeAddress;
            var printArea = sheet.PageSetup.PrintAreas.Single().RangeAddress;
            Assert.Equal(used.FirstAddress.RowNumber, printArea.FirstAddress.RowNumber);
            Assert.Equal(used.FirstAddress.ColumnNumber, printArea.FirstAddress.ColumnNumber);
            Assert.Equal(used.LastAddress.RowNumber, printArea.LastAddress.RowNumber);
            Assert.Equal(used.LastAddress.ColumnNumber, printArea.LastAddress.ColumnNumber);
        }

        var renamedLevels = levels
            .Select(level => level.Grade == 6 ? level with { DisplayName = "융합 1학년" } : level)
            .ToList();
        var renamedPath = Path.Combine(_tempDir, "renamed-academic-level-export.xlsx");
        FormattedTimetableExporter.Export(
            "학년 이름 변경 검증",
            rows,
            courses,
            professors,
            renamedPath,
            rooms,
            schedulePolicy: new SchedulePolicy { AcademicLevels = renamedLevels });

        using var renamedWorkbook = new XLWorkbook(renamedPath);
        Assert.Contains(renamedWorkbook.Worksheets, sheet => sheet.Name == "학년별_융합 1학년");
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
