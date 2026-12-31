namespace TimetableScheduler.Data;

public sealed record SavedTimetableRecord(
    string Id,
    string Name,
    DateTime CreatedAt,
    IReadOnlyList<TimetableAssignmentRow> Assignments,
    IReadOnlyList<SavedManualCrossLinkRow>? ManualCrossLinks = null,
    string? SnapshotJson = null,
    IReadOnlyDictionary<int, int>? LunchPeriodsByDay = null,
    DateTime UpdatedAt = default)
{
    [System.Text.Json.Serialization.JsonIgnore]
    public IReadOnlyList<SavedStagedBlockRecord> StagedBlocks => SavedTimetableSnapshot.LoadStagedBlocks(SnapshotJson);

    [System.Text.Json.Serialization.JsonIgnore]
    public bool IsDraft => SavedTimetableSnapshot.IsDraft(SnapshotJson);
}

public sealed record SavedTimetableActivityRecord(
    string Id,
    string SavedTimetableId,
    DateTime CreatedAt,
    string Category,
    string Description,
    string? RouteKey = null);

public sealed record SavedManualCrossLinkRow(
    string SourceCourseId,
    int SourceGrade,
    string? SourceSection,
    int SourceDay,
    int SourcePeriod,
    string SourceRoomId,
    string TargetCourseId,
    int TargetGrade,
    string? TargetSection,
    int TargetDay,
    int TargetPeriod,
    string TargetRoomId,
    string PolicyType,
    string? SourceAssignmentId = null,
    string? TargetAssignmentId = null);
