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
