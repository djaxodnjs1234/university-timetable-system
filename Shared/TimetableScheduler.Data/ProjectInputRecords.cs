namespace TimetableScheduler.Data;

public static class ProjectInputState
{
    public const string Available = "AVAILABLE";
    public const string Preferred = "PREFERRED";
    public const string Discouraged = "DISCOURAGED";
    public const string Unavailable = "UNAVAILABLE";

    public static bool IsValid(string value) => value is Available or Preferred or Discouraged or Unavailable;
}

public static class ProjectScope
{
    public const string LegacyProjectId = "legacy-workspace";
}

public sealed class ProjectRecord
{
    public string Id { get; set; }
    public string Name { get; set; }
    public string DepartmentName { get; set; }
    public string SemesterName { get; set; }
    public int AcademicYear { get; set; }
    public DateTime CreatedAt { get; set; }
    public string AcademicTermDisplay => $"{AcademicYear}년 · {SemesterName}";

    public ProjectRecord(
        string id,
        string name,
        string departmentName,
        string semesterName,
        DateTime createdAt,
        int academicYear = 0)
    {
        Id = id;
        Name = name;
        DepartmentName = departmentName;
        SemesterName = semesterName;
        CreatedAt = createdAt;
        AcademicYear = academicYear > 0 ? academicYear : createdAt.Year;
    }
}

public sealed record ProfessorTimePreferenceRecord(
    string ProjectId,
    string ProfessorId,
    long Day,
    long Period,
    string State);

public sealed record RoomAvailabilityRecord(
    string ProjectId,
    string RoomId,
    long Day,
    long Period,
    bool IsAvailable,
    string? UnavailableReason = null);
