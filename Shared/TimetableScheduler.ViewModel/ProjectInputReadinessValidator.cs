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
        foreach (var professor in workspace.Professors.Where(professor => professor.IsActive))
        {
            if (workspace.GetProfessorTimePreferences(professor.Id).Count == 0)
                rows.Add(new ProjectInputReadinessIssue(
                    "INPUT-PROF-TIME-MISSING",
                    "교수",
                    professor.Id,
                    professor.Name,
                    $"{professor.Name} 교수의 가능·불가 시간 정보가 입력되지 않았습니다.",
                    "교수 시간 매트릭스를 확인하고 모든 시간 상태를 저장하세요.",
                    IsError: false));
        }

        return rows;
    }
}
