using ClosedXML.Excel;
using Microsoft.Data.Sqlite;
using TimetableScheduler.ViewModel;

namespace TimetableScheduler.Data.Tests;

public sealed class XlsxProjectImportTests : IDisposable
{
    private readonly string _tempDir = Path.Combine(
        Path.GetTempPath(),
        "TimetableScheduler.XlsxProjectImportTests",
        Guid.NewGuid().ToString("N"));

    public XlsxProjectImportTests()
    {
        Directory.CreateDirectory(_tempDir);
    }

    [Fact]
    public void PreviewThenApply_NewProjectPersistsCoursesProfessorsAndRoomsOnlyInThatProject()
    {
        var dbPath = Path.Combine(_tempDir, "project-import.db");
        var xlsxPath = Path.Combine(_tempDir, "courses.xlsx");
        CreateCourseWorkbook(xlsxPath);
        var repository = new SqliteRepository(dbPath);
        var workspace = new WorkspaceService(repository);
        var project = workspace.CreateEmptyProject("Excel 가져오기 프로젝트", 2028, "2학기");

        var preview = workspace.PrepareExcelImport(xlsxPath);
        Assert.True(preview.CanApply);
        workspace.ApplyExcelImport(preview);
        workspace.Reload();

        Assert.Equal(project.Id, workspace.ActiveProjectId);
        Assert.Equal(2, workspace.Courses.Count);
        Assert.Equal(2, workspace.Professors.Count);
        Assert.Equal(2, workspace.Rooms.Count);
        Assert.All(workspace.Rooms, room => Assert.True(room.IsImportedFromExcel));
        Assert.Contains(workspace.Courses, course =>
            course.Name == "자료구조"
            && course.Grade == 1
            && course.HoursPerWeek == 2
            && course.CourseType == "전필"
            && course.ExpectedEnrollment == 35);
        Assert.Contains(workspace.Courses, course =>
            course.Name == "운영체제"
            && course.Grade == 2
            && course.HoursPerWeek == 3
            && course.CourseType == "전선"
            && course.ExpectedEnrollment == 40);
        Assert.All(workspace.Courses, course =>
        {
            Assert.Contains(workspace.Professors, professor => professor.Id == course.ProfessorId);
            Assert.All(course.FixedRooms, roomId =>
                Assert.Contains(workspace.Rooms, room => room.Id == roomId));
        });

        var stored = repository.LoadAll(project.Id);
        Assert.Equal(2, stored.Courses.Count);
        Assert.Equal(2, stored.Professors.Count);
        Assert.Equal(2, stored.Rooms.Count);
        Assert.Empty(repository.LoadAll(ProjectScope.LegacyProjectId).Courses);
        var storedProject = Assert.Single(repository.LoadProjects().Where(row => row.Id == project.Id));
        Assert.Equal(2028, storedProject.AcademicYear);
        Assert.Equal("2학기", storedProject.SemesterName);
    }

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        if (Directory.Exists(_tempDir))
            Directory.Delete(_tempDir, recursive: true);
    }

    private static void CreateCourseWorkbook(string path)
    {
        using var workbook = new XLWorkbook();
        var sheet = workbook.AddWorksheet("개설강좌");
        var headers = new[]
        {
            "이수 대상 학년",
            "이수 구분",
            "교과목명",
            "학점",
            "교과목코드",
            "담당교수",
            "수강학과",
            "강의시간(강의실)",
            "수강 인원",
        };
        for (var index = 0; index < headers.Length; index++)
            sheet.Cell(1, index + 1).Value = headers[index];

        var rows = new object?[][]
        {
            new object?[] { 1, "필수", "자료구조", 2, "CSE101-01", "김교수", "컴퓨터공학과", "월12/공학관101", 35 },
            new object?[] { 2, "선택", "운영체제", 3, "CSE202-01", "이교수", "컴퓨터공학과", "화34/공학관102 수5/공학관102", 40 },
        };
        for (var rowIndex = 0; rowIndex < rows.Length; rowIndex++)
        {
            for (var columnIndex = 0; columnIndex < rows[rowIndex].Length; columnIndex++)
                sheet.Cell(rowIndex + 2, columnIndex + 1).Value = rows[rowIndex][columnIndex]?.ToString() ?? "";
        }

        workbook.SaveAs(path);
    }
}
