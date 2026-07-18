using System;

namespace TimetableScheduler.Utilities;

public static class MockFilterHelper
{
    public static bool ContainsIgnoreCase(string? source, string? query) =>
        string.IsNullOrWhiteSpace(query) ||
        source?.Contains(query.Trim(), StringComparison.CurrentCultureIgnoreCase) == true;

    public static bool IsAllOption(string? value) =>
        string.IsNullOrWhiteSpace(value) ||
        value is "전체" or "모든 상태" or "모든 역할" or "모든 유형" or "모든 학년" or "모든 학기";

    public static bool MatchesBooleanOption(bool actual, string? option)
    {
        if (IsAllOption(option)) return true;
        return option switch
        {
            "예" or "있음" or "활성" => actual,
            "아니오" or "없음" or "비활성" => !actual,
            _ => true
        };
    }

    public static bool MatchesDateRange(DateTimeOffset value, string? option)
    {
        if (IsAllOption(option)) return true;
        var now = DateTimeOffset.Now;
        return option switch
        {
            "오늘" => value.Date == now.Date,
            "최근 7일" => value >= now.AddDays(-7),
            "최근 30일" => value >= now.AddDays(-30),
            "최근 1년" => value >= now.AddYears(-1),
            _ => true
        };
    }
}
