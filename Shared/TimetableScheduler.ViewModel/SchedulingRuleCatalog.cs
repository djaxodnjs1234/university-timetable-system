using TimetableScheduler.Scoring;
using TimetableScheduler.Solver;

namespace TimetableScheduler.ViewModel;

public sealed record SchedulingRuleDisplayItem(string Id, string Name, string Type, string Description, bool Enabled, double? Weight, string Source);

public static class SchedulingRuleCatalog
{
    public static IReadOnlyList<SchedulingRuleDisplayItem> Create() => new SchedulingRuleDisplayItem[]
    {
        new("HC01", "강의실 시간 중복 금지", "Hard", "같은 강의실의 같은 시간 중복 배정을 금지합니다.", true, null, "Solver + Validator"),
        new("HC02", "교수 시간 중복 금지", "Hard", "팀티칭을 포함한 교수 시간 중복을 금지합니다.", true, null, "Solver + Validator"),
        new("HC03", "교수 불가시간", "Hard", "UNAVAILABLE 시간에는 배정하지 않습니다.", true, null, "Solver + Validator"),
        new("HC12", "점심시간", "Policy", "현재 점심시간 정책을 적용합니다.", true, null, "Solver + Validator"),
        new("HC13", "고정 시간", "Hard", "고정 수업 시간을 준수합니다.", true, null, "Solver + Validator"),
        new("HC14", "고정 강의실", "Hard", "고정 및 불가 강의실 조건을 준수합니다.", true, null, "Solver + Validator"),
        new("HC25", "강의실 가용시간", "Hard", "사용 불가 시간에는 강의실을 배정하지 않습니다.", true, null, "Solver + Validator"),
        new("PROF_PREFERRED", "교수 선호 시간", "Soft", "PREFERRED 시간 배치를 우선합니다.", true, SolutionScoring.ScWeights["SC01"], "Solver + Scoring"),
        new("PROF_DISCOURAGED", "교수 회피 시간", "Soft", "DISCOURAGED 시간 배치에 패널티를 적용합니다.", true, SolutionScoring.ScWeights["SC01"], "Solver + Scoring"),
        new("SC02", "교수 요일 집중", "Soft", "교수 수업 요일 분산을 점수화합니다.", true, SolutionScoring.ScWeights["SC02"], "Solver + Scoring"),
        new("SC03", "분할 수업 간격", "Soft", "분할 수업의 요일 간격을 점수화합니다.", true, SolutionScoring.ScWeights["SC03"], "Solver + Scoring"),
        new("SC04", "1교시 제한", "Soft", "교수별 1교시 수업 과다를 점수화합니다.", true, SolutionScoring.ScWeights["SC04"], "Solver + Scoring"),
    };
}
