using System.Text.Json;
using System.Text.Json.Nodes;
using TimetableScheduler.Domain;

namespace TimetableScheduler.Data;

public sealed record SavedStagedBlockRecord(
    string Id,
    Course Course,
    int SourceDay,
    int SourcePeriod,
    int RowSpan,
    IReadOnlyList<TimetableAssignmentRow> Assignments,
    string AssignmentId = "",
    string CourseKey = "",
    bool ShowSectionLabel = true);

public static class SavedTimetableSnapshot
{
    public static string Serialize(AppData snapshot, IReadOnlyList<SavedStagedBlockRecord> stagedBlocks, bool isDraft)
    {
        if (stagedBlocks.Count == 0 && !isDraft)
            return JsonSerializer.Serialize(snapshot);
        var root = JsonSerializer.SerializeToNode(snapshot)!.AsObject();
        if (stagedBlocks.Count > 0)
            root["StagedBlocks"] = JsonSerializer.SerializeToNode(stagedBlocks);
        if (isDraft)
            root["IsDraft"] = true;
        return root.ToJsonString();
    }

    public static IReadOnlyList<SavedStagedBlockRecord> LoadStagedBlocks(string? json)
    {
        var root = ReadRoot(json);
        if (root?["StagedBlocks"] is not JsonNode node)
            return Array.Empty<SavedStagedBlockRecord>();
        var blocks = node.Deserialize<List<SavedStagedBlockRecord>>();
        if (blocks is null || blocks.Any(block => block is null || block.Course is null
            || string.IsNullOrWhiteSpace(block.Id) || string.IsNullOrWhiteSpace(block.Course.Id)
            || block.Assignments is null || block.Assignments.Count == 0 || block.RowSpan <= 0
            || block.SourceDay is < 0 or > 4 || block.SourcePeriod < 1
            || block.SourcePeriod + block.RowSpan - 1 > SchedulePeriods.LastPeriod
            || block.Assignments.Any(row => row.CourseId != block.Course.Id)))
            throw new InvalidDataException("보관함 수업의 저장 내용을 확인할 수 없습니다.");
        return blocks;
    }

    public static bool IsDraft(string? json) => ReadRoot(json)?["IsDraft"]?.GetValue<bool>() == true;

    private static JsonObject? ReadRoot(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return null;
        try { return JsonNode.Parse(json) as JsonObject; }
        catch (JsonException) { return null; } // Legacy invalid input snapshots already open as empty input.
    }
}
