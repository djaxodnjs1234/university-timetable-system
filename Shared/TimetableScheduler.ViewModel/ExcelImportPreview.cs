using TimetableScheduler.Data;

namespace TimetableScheduler.ViewModel;

public enum ExcelImportIssueSeverity { Warning, Error }
public sealed record ExcelImportIssue(ExcelImportIssueSeverity Severity, string Message);
public sealed record ExcelImportPreview(
    XlsxLoadResult? ParsedData,
    int CourseCount,
    int ProfessorCount,
    int RoomCount,
    IReadOnlyList<ExcelImportIssue> Issues)
{
    public int ErrorCount => Issues.Count(issue => issue.Severity == ExcelImportIssueSeverity.Error);
    public int WarningCount => Issues.Count(issue => issue.Severity == ExcelImportIssueSeverity.Warning);
    public bool CanApply => ErrorCount == 0;
}
