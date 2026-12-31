namespace TimetableScheduler.ViewModel;

public static class TimetableExportWarning
{
    public static string? BuildMessage(IEnumerable<TimetableValidationIssue> issues, int stagedBlockCount)
    {
        var errors = issues.Where(issue => issue.IsError).ToList();
        if (errors.Count == 0 && stagedBlockCount == 0) return null;
        var message = $"시간표에 오류 {errors.Count}건이 있습니다. 오류가 있는 상태로 Excel 파일을 내보낼 수 있습니다.";
        if (stagedBlockCount > 0)
            message += $"\n보관함의 미배치 수업 {stagedBlockCount}개는 Excel 시간표에 포함되지 않습니다. 현재 배치된 수업만 내보냅니다.";
        if (errors.Count > 0)
            message += "\n\n" + string.Join("\n", errors.Take(5).Select(issue => "• " + issue.Description));
        return message + "\n\n공식 배포 전에 오류와 누락된 수업을 확인해 주세요. 계속 내보내시겠습니까?";
    }
}
