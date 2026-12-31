namespace TimetableScheduler.Navigation;

public enum NewProjectStartMethod
{
    Blank,
    Duplicate,
    Excel,
}

public sealed record NewProjectSetupRequest(
    NewProjectStartMethod Method,
    string? SourceProjectId = null,
    string? ExcelFilePath = null);

public sealed record NewProjectSetupDraft(
    NewProjectSetupRequest Request,
    string ProjectName,
    int AcademicYear,
    string SemesterName,
    bool ProjectNameEditedByUser = false);
