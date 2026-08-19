namespace TimetableScheduler.Data;

public sealed record SchedulingRunRecord(
    string Id, string ProjectId, DateTime CreatedAt, DateTime? CompletedAt, string Status,
    int CandidateCount, int TimeLimitSeconds, int DiversityLevel, int RandomSeed,
    double ExistingTimetableRetentionRate, double PreferenceWeight,
    string SnapshotJson, string? SelectedCandidateId = null, string? SavedTimetableId = null);

public sealed record SchedulingRunLogRecord(
    string Id, string RunId, DateTime CreatedAt, string Level, string Message, int Sequence);

public sealed record SchedulingCandidateRecord(
    string Id, string RunId, int Rank, double TotalScore, double Sc01, double Sc02,
    double Sc03, double Sc04, string LunchPeriodsJson);

public sealed record SchedulingCandidateAssignmentRecord(
    string CandidateId, int Sequence, string CourseId, int Day, int Period,
    string RoomId, string AssignmentId);

public sealed record SchedulingRunBundle(
    SchedulingRunRecord Run,
    IReadOnlyList<SchedulingRunLogRecord> Logs,
    IReadOnlyList<SchedulingCandidateRecord> Candidates,
    IReadOnlyList<SchedulingCandidateAssignmentRecord> Assignments);

public sealed record TimetableVersionRecord(
    string Id, string SavedTimetableId, int Version, DateTime CreatedAt, string SourceCandidateId);
