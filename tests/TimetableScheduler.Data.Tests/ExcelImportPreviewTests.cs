using ClosedXML.Excel;
using Microsoft.Data.Sqlite;
using TimetableScheduler.Domain;
using TimetableScheduler.ViewModel;

namespace TimetableScheduler.Data.Tests;

public sealed class ExcelImportPreviewTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), $"preview-{Guid.NewGuid():N}");
    public ExcelImportPreviewTests() => Directory.CreateDirectory(_dir);

    [Fact]
    public void PreviewDoesNotModifyDatabase()
    {
        var workspace = Workspace(); workspace.AddCourse(new Course { Id = "old", Name = "old", HoursPerWeek = 1 });
        var preview = workspace.PrepareExcelImport(Workbook());
        workspace.Reload();
        Assert.True(preview.CanApply); Assert.Single(workspace.Courses); Assert.Equal("old", workspace.Courses[0].Id);
    }

    [Fact]
    public void ValidExcelCreatesApplicablePreview()
    {
        var preview = Workspace().PrepareExcelImport(Workbook());
        Assert.Equal(0, preview.ErrorCount); Assert.True(preview.CanApply);
    }

    [Fact]
    public void InvalidExcelCannotApply()
    {
        var path = Path.Combine(_dir, "bad.xlsx"); using (var book = new XLWorkbook()) { book.AddWorksheet("x").Cell(1, 1).Value = "bad"; book.SaveAs(path); }
        var preview = Workspace().PrepareExcelImport(path);
        Assert.True(preview.ErrorCount > 0); Assert.False(preview.CanApply);
    }

    [Fact]
    public void PreviewCountsParsedEntities()
    {
        var preview = Workspace().PrepareExcelImport(Workbook());
        Assert.Equal(1, preview.CourseCount); Assert.Equal(1, preview.ProfessorCount); Assert.Equal(1, preview.RoomCount);
    }

    [Fact]
    public void SuccessfulImportCommitsAllChanges()
    {
        var workspace = Workspace(); var preview = workspace.PrepareExcelImport(Workbook());
        workspace.ApplyExcelImport(preview);
        Assert.Single(workspace.Courses); Assert.Single(workspace.Professors); Assert.Single(workspace.Rooms);
        var preferences = workspace.GetProfessorTimePreferences(Assert.Single(workspace.Professors).Id);
        Assert.Equal(45, preferences.Count);
        Assert.All(preferences, preference => Assert.Equal(ProjectInputState.Available, preference.State));
    }

    [Fact]
    public void InvalidPreviewCannotApply()
    {
        var workspace = Workspace(); var preview = workspace.PrepareExcelImport(Path.Combine(_dir, "missing.xlsx"));
        Assert.Throws<InvalidOperationException>(() => workspace.ApplyExcelImport(preview));
        Assert.Empty(workspace.Courses);
    }

    [Fact]
    public void ImportDoesNotAffectOtherProjects()
    {
        var workspace = Workspace(); var other = workspace.CreateEmptyProject("other"); workspace.AddCourse(new Course { Id="other", Name="other" });
        var imported = workspace.CreateEmptyProject("imported"); workspace.ApplyExcelImport(workspace.PrepareExcelImport(Workbook()));
        workspace.SelectProject(other.Id); Assert.Single(workspace.Courses); Assert.Equal("other", workspace.Courses[0].Id);
        Assert.NotEqual(other.Id, imported.Id);
    }

    [Fact]
    public void SuccessfulImportRefreshesCurrentWorkspace()
    {
        var workspace = Workspace(); workspace.ApplyExcelImport(workspace.PrepareExcelImport(Workbook()));
        Assert.Equal("자료구조", Assert.Single(workspace.Courses).Name);
    }

    private WorkspaceService Workspace() => new(new TimetableScheduler.Data.SqliteRepository(Path.Combine(_dir, Guid.NewGuid()+".db")));
    private string Workbook()
    {
        var path = Path.Combine(_dir, Guid.NewGuid()+".xlsx"); using var book = new XLWorkbook(); var s = book.AddWorksheet("x");
        var headers = new[] { "이수 대상 학년", "이수 구분", "교과목명", "학점", "교과목코드", "담당교수", "수강학과", "강의시간(강의실)" };
        for (var i=0;i<headers.Length;i++) s.Cell(1,i+1).Value=headers[i];
        var row = new[] { "1","필수","자료구조","2","C1-01","김","컴공","월12/R1" }; for(var i=0;i<row.Length;i++) s.Cell(2,i+1).Value=row[i]; book.SaveAs(path); return path;
    }
    public void Dispose() { SqliteConnection.ClearAllPools(); if (Directory.Exists(_dir)) Directory.Delete(_dir,true); }
}
