namespace TimetableScheduler.ViewModel;

public sealed record ProjectInputReadinessIssue(
    string RuleCode,
    string EntityType,
    string EntityId,
    string EntityName,
    string Description,
    string ResolutionHint,
    bool IsError);

public static class ProjectInputReadinessValidator
{
    public static IReadOnlyList<ProjectInputReadinessIssue> Validate(WorkspaceService workspace)
    {
        var rows = new List<ProjectInputReadinessIssue>();
        foreach (var professor in workspace.Professors)
        {
            if (workspace.GetProfessorTimePreferences(professor.Id).Count == 0)
                rows.Add(new ProjectInputReadinessIssue(
                    "INPUT-PROF-TIME-MISSING",
                    "교수",
                    professor.Id,
                    professor.Name,
                    $"{professor.Name} 교수의 가능·선호·비선호·불가 시간 정보가 입력되지 않았습니다.",
                    "교수 시간 매트릭스를 확인하고 모든 시간 상태를 저장하세요.",
                    IsError: false));
        }

        foreach (var room in workspace.Rooms)
        {
            var availability = workspace.GetRoomAvailability(room.Id);
            if (availability.Count == 0)
            {
                rows.Add(new ProjectInputReadinessIssue(
                    "INPUT-ROOM-AVAILABILITY-MISSING",
                    "강의실",
                    room.Id,
                    room.Name,
                    $"{room.Name} 강의실의 가용시간 정보가 입력되지 않았습니다.",
                    "강의실 가용시간 매트릭스를 확인하고 저장하세요.",
                    IsError: false));
                continue;
            }

            var isReferencedAsFixed = workspace.Courses.Any(course =>
                course.FixedRooms.Contains(room.Id, StringComparer.Ordinal));
            if (isReferencedAsFixed && availability.All(slot => !slot.IsAvailable))
                rows.Add(new ProjectInputReadinessIssue(
                    "INPUT-ROOM-UNUSABLE",
                    "강의실",
                    room.Id,
                    room.Name,
                    $"고정 강의실 {room.Name}이 모든 시간대에 사용 불가로 설정되어 배정할 수 없습니다.",
                    "하나 이상의 시간대를 사용 가능으로 바꾸거나 교과목의 고정 강의실 조건을 수정하세요.",
                    IsError: true));
        }

        return rows;
    }
}
