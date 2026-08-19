using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using TimetableScheduler.Data;
using TimetableScheduler.Domain;
using TimetableScheduler.Navigation;
using TimetableScheduler.Scoring;
using TimetableScheduler.Solver;
using TimetableScheduler.ViewModel;
using TimetableScheduler.ViewModel.Pages;

namespace TimetableScheduler.Services;

public sealed class CourseDisplayRow
{
    public Course Source { get; }
    public string Id => Source.Id;
    public string Code => Source.Id;
    public string Name => Source.Name;
    public int Grade => Source.Grade;
    public string Section => Source.SectionLabel;
    public int WeeklyHours => Source.HoursPerWeek;
    public string BlockStructure => SchedulerDisplayText.Blocks(Source.BlockStructure);
    public string CourseType => SchedulerDisplayText.CourseType(Source.CourseType);
    public string Status => SchedulerDisplayText.CourseStatus(Source);
    public bool IsFixed => Source.IsFixed || Source.IsSchoolFixed;
    public bool HasTeamTeaching => Source.CoteachProfs.Count > 0;
    public string HoursDisplay => $"주 {WeeklyHours}시간";
    public string GradeSectionDisplay => $"{Grade}학년 {Section}분반";
    public string SearchText { get; }

    public CourseDisplayRow(Course source, WorkspaceService workspace)
    {
        Source = source;
        SearchText = string.Join(" ", new[]
        {
            Code,
            Name,
            Grade.ToString(),
            Section,
            WeeklyHours.ToString(),
            BlockStructure,
            CourseType,
            Status,
            SchedulerDisplayText.ProfessorName(workspace, Source.ProfessorId)
        });
    }
}

public sealed class ProfessorDisplayRow
{
    public Professor Source { get; }
    public string Id => Source.Id;
    public string Name => Source.Name;
    public string ProfessorType => "교수";
    public string Department => "-";
    public string Email => string.IsNullOrWhiteSpace(Source.Id) ? "-" : $"{Source.Id}@local";
    public string Status => Source.UnavailableSlots.Count > 0 ? "시간 입력" : "시간 미입력";
    public bool HasUnavailable => Source.UnavailableSlots.Count > 0;
    public bool HasPreferred => false;
    public bool HasTeamTeaching { get; }
    public string SearchText { get; }

    public ProfessorDisplayRow(Professor source, WorkspaceService workspace)
    {
        Source = source;
        HasTeamTeaching = workspace.Courses.Any(course => course.CoteachProfs.Contains(source.Id));
        SearchText = $"{Id} {Name} {ProfessorType} {Status}";
    }
}

public sealed class RoomDisplayRow
{
    public Room Source { get; }
    public string Id => Source.Id;
    public string DisplayName => Source.Name;
    public string Building => "-";
    public string Number => Source.Id;
    public string RoomType => Source.IsLab ? "실습실" : "일반";
    public int Capacity => Source.Capacity;
    public bool IsEnabled => true;
    public string EnabledStatus => IsEnabled ? "활성" : "비활성";
    public bool IsLaboratory => Source.IsLab;
    public string SearchText => $"{Id} {DisplayName} {RoomType} {Capacity} {EnabledStatus}";

    public RoomDisplayRow(Room source)
    {
        Source = source;
    }
}

public sealed class RuleDisplayRow
{
    public string Id { get; set; } = "";
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    public string Description { get; set; } = "";
    public string Category { get; set; } = "";
    public string Severity { get; set; } = "";
    public bool IsEnabled { get; set; } = true;
    public bool IsRequired { get; set; }
    public double Weight { get; set; } = 1;
    public string Status { get; set; } = "적용";
    public string SearchText => $"{Code} {Name} {Description} {Category} {Severity} {Status}";
}

public sealed class ReadinessIssueDisplayRow
{
    public string Id { get; set; } = "";
    public string Title { get; set; } = "";
    public string RuleCode { get; set; } = "";
    public string TargetType { get; set; } = "데이터";
    public string TargetDisplay { get; set; } = "";
    public string LocationDisplay { get; set; } = "";
    public string Description { get; set; } = "";
    public string ResolutionHint { get; set; } = "입력 데이터를 확인하세요.";
    public string Severity { get; set; } = "오류";
    public string Status { get; set; } = "미해결";
    public bool BlocksSave { get; set; } = true;
    public string? RouteKey { get; set; }
    public string? EntityId { get; set; }
    public bool CanNavigate => !string.IsNullOrWhiteSpace(RouteKey) && !string.IsNullOrWhiteSpace(EntityId);
    public string SearchText => $"{Title} {RuleCode} {TargetType} {TargetDisplay} {Description} {Status}";
}

public sealed class SolutionDisplayRow
{
    public SolutionCardViewModel Card { get; }
    public string Id => $"후보 {Card.Rank}";
    public int Rank => Card.Rank;
    public string Summary { get; }
    public double TotalScore => Math.Round(Card.Solution.Score.Total, 3);
    public int HardErrorCount { get; }
    public int WarningCount { get; }
    public int AssignmentCount => Card.Solution.Assignment.Count;
    public bool IsRecommended => Card.Rank == 1;
    public string RecommendationStatus => IsRecommended ? "추천" : "일반";
    public bool IsKept => Card.IsKept;
    public bool IsSelected => Card.IsSelected;
    public IReadOnlyList<SolutionAssignment> Assignments => Card.Solution.Assignment;
    public string SearchText => $"{Id} {Summary} {TotalScore}";

    public SolutionDisplayRow(SolutionCardViewModel card, WorkspaceService workspace)
        : this(card, workspace, workspace.SchedulingSnapshot())
    {
    }

    public SolutionDisplayRow(SolutionCardViewModel card, WorkspaceService workspace, AppData snapshot)
    {
        Card = card;
        Summary = SchedulerDisplayText.SolutionSummary(card.Solution, workspace);
        var conflicts = ConflictDetector.Detect(
            card.Solution.Assignment,
            snapshot.Courses,
            snapshot.Professors,
            snapshot.CrossGroups,
            schedulePolicy: snapshot.SchedulePolicy,
            lunchPeriodsByDay: card.Solution.LunchPeriodsByDay);
        HardErrorCount = conflicts.Count(conflict => conflict.Severity == ConflictSeverity.Error);
        WarningCount = conflicts.Count(conflict => conflict.Severity == ConflictSeverity.Warning);
    }
}

public sealed class SavedTimetableDisplayRow
{
    public SavedTimetableRecord Record { get; }
    public string Id => Record.Id;
    public string Name => Record.Name;
    public string Status => "저장됨";
    public string Department => "-";
    public int AcademicYear => Record.CreatedAt.Year;
    public string Year => Record.CreatedAt.Year.ToString();
    public string Semester => "-";
    public string Author => "";
    public string AuthorUserId => Author;
    public int ErrorCount { get; }
    public int WarningCount { get; }
    public int AssignmentCount => Record.Assignments.Count;
    public int CrossLinkCount => Record.ManualCrossLinks?.Count ?? 0;
    public DateTime UpdatedAt => Record.CreatedAt;
    public string UpdatedAtDisplay => Record.CreatedAt.ToString("yyyy-MM-dd HH:mm");
    public string CreatedAtDisplayText => $"만든 날짜 {UpdatedAtDisplay}";
    public string SearchText => $"{Id} {Name} {Status} {Year} {Semester} {Department}";

    public SavedTimetableDisplayRow(SavedTimetableRecord record, WorkspaceService workspace)
        : this(record, workspace, workspace.SchedulingSnapshot)
    {
    }

    public SavedTimetableDisplayRow(
        SavedTimetableRecord record,
        WorkspaceService workspace,
        Func<AppData> fallbackSnapshotFactory)
    {
        Record = record;
        var snapshot = SchedulerDisplayText.ResolveSavedSnapshot(record.SnapshotJson);
        if (snapshot.Courses.Count == 0)
            snapshot = fallbackSnapshotFactory();

        var conflicts = ConflictDetector.Detect(
            SchedulerDisplayText.SavedAssignments(record),
            snapshot.Courses,
            snapshot.Professors,
            snapshot.CrossGroups,
            schedulePolicy: snapshot.SchedulePolicy,
            lunchPeriodsByDay: record.LunchPeriodsByDay);
        ErrorCount = conflicts.Count(conflict => conflict.Severity == ConflictSeverity.Error);
        WarningCount = conflicts.Count(conflict => conflict.Severity == ConflictSeverity.Warning);
    }
}

public sealed class ProjectDisplayRow
{
    public string Id => "local-workspace";
    public string Name { get; }
    public string University => "로컬 DB";
    public string Department => "-";
    public int AcademicYear => DateTime.Now.Year;
    public string Semester => "-";
    public string AcademicTermDisplay => $"{AcademicYear} / {Semester}";
    public string Status { get; }
    public int ErrorCount { get; }
    public int WarningCount { get; }
    public int ProgressPercent { get; }
    public string UpdatedAtDisplay { get; }
    public string Description { get; }
    public string SearchText => $"{Name} {University} {Department} {AcademicTermDisplay} {Status} {Description}";

    public ProjectDisplayRow(SchedulerAppContext context)
    {
        var workspace = context.Workspace;
        Name = "DB 시간표 작업공간";
        ErrorCount = context.GetReadinessIssues().Count(row => row.BlocksSave);
        WarningCount = context.GetReadinessIssues()
            .Count(row => !row.BlocksSave && row.RuleCode != "READY");
        var completedInputGroups = new[]
        {
            workspace.Courses.Count > 0,
            workspace.Professors.Count > 0,
            workspace.Rooms.Count > 0,
        }.Count(value => value);
        ProgressPercent = completedInputGroups / 3 * 100;
        Status = ErrorCount > 0 ? "확인 필요" : "준비됨";
        UpdatedAtDisplay = workspace.SavedTimetables
            .OrderByDescending(record => record.CreatedAt)
            .Select(record => record.CreatedAt.ToString("yyyy-MM-dd HH:mm"))
            .FirstOrDefault() ?? "-";
        Description = $"교과목 {workspace.Courses.Count}개, 교수 {workspace.Professors.Count}명, 강의실 {workspace.Rooms.Count}개를 DB에서 읽었습니다.";
    }
}

public static class SchedulerDisplayText
{
    private const string ManualBlockCourseIdPrefix = "manual-block-";
    private static readonly string ManualBlockDefaultCourseType = new Course().CourseType;
    private static readonly string[] DayNames = { "월", "화", "수", "목", "금" };

    public static string Blocks(IEnumerable<int> blocks)
    {
        var text = string.Join("+", blocks);
        return string.IsNullOrWhiteSpace(text) ? "-" : text;
    }

    public static string CourseType(string value) => value switch
    {
        "전필" => "전공필수",
        "전선" => "전공선택",
        "교양" => "교양",
        _ when string.IsNullOrWhiteSpace(value) => "-",
        _ => value
    };

    public static string CourseStatus(Course course)
    {
        if (string.IsNullOrWhiteSpace(course.Name) || course.HoursPerWeek <= 0)
            return "입력 필요";
        if (course.IsFixed && course.FixedSlots.Count == 0)
            return "입력 필요";
        return "정상";
    }

    public static string ProfessorName(WorkspaceService workspace, string? professorId)
    {
        if (string.IsNullOrWhiteSpace(professorId))
            return "없음";

        return workspace.Professors.FirstOrDefault(p => p.Id == professorId)?.Name ?? professorId;
    }

    public static string ProfessorNames(WorkspaceService workspace, IEnumerable<string> professorIds)
    {
        var names = professorIds.Select(id => ProfessorName(workspace, id)).Where(text => !string.IsNullOrWhiteSpace(text)).ToList();
        return names.Count == 0 ? "없음" : string.Join(", ", names);
    }

    public static string RoomName(WorkspaceService workspace, string? roomId)
    {
        if (string.IsNullOrWhiteSpace(roomId))
            return "없음";

        return workspace.Rooms.FirstOrDefault(room => room.Id == roomId)?.Name ?? roomId;
    }

    public static string RoomNames(WorkspaceService workspace, IEnumerable<string> roomIds)
    {
        var names = roomIds.Select(id => RoomName(workspace, id)).Where(text => !string.IsNullOrWhiteSpace(text)).ToList();
        return names.Count == 0 ? "없음" : string.Join(", ", names);
    }

    public static string FixedSlots(IEnumerable<TimeSlot> slots)
    {
        var rows = slots
            .OrderBy(slot => slot.Day)
            .ThenBy(slot => slot.Period)
            .Select(slot => $"{DayName(slot.Day)} {slot.Period}교시")
            .ToList();
        return rows.Count == 0 ? "없음" : string.Join(", ", rows);
    }

    public static string DayName(int day) =>
        day >= 0 && day < DayNames.Length ? DayNames[day] : day.ToString();

    public static IReadOnlyList<RuleDisplayRow> BuildRules(SchedulerAppContext context)
    {
        var workspace = context.Workspace;
        return new[]
        {
            new RuleDisplayRow
            {
                Id = "IE",
                Code = "IE",
                Name = "입력 데이터 무결성",
                Description = $"교과목 {workspace.Courses.Count}개, 교수 {workspace.Professors.Count}명, 강의실 {workspace.Rooms.Count}개의 필수 입력과 참조 관계를 검사합니다.",
                Category = "필수",
                Severity = "오류",
                IsRequired = true
            },
            new RuleDisplayRow
            {
                Id = "GE",
                Code = "GE",
                Name = "생성 가능 조건",
                Description = "자동 편성 전에 고정 시간, 강의실, Cross, 재수강 조건을 동시에 만족할 수 있는지 검사합니다.",
                Category = "필수",
                Severity = "오류",
                IsRequired = true
            },
            new RuleDisplayRow
            {
                Id = "SC01",
                Code = "SC01",
                Name = "특정 시간대 회피",
                Description = "선호 점수 계산에서 불리한 시간대 배정을 줄입니다.",
                Category = "선호",
                Severity = "정보",
                IsEnabled = context.Input.UseSc01
            },
            new RuleDisplayRow
            {
                Id = "SC02",
                Code = "SC02",
                Name = "교수 수업 요일 집중",
                Description = "교수별 수업 요일이 과도하게 흩어지지 않도록 점수화합니다.",
                Category = "선호",
                Severity = "정보",
                IsEnabled = context.Input.UseSc02
            },
            new RuleDisplayRow
            {
                Id = "SC03",
                Code = "SC03",
                Name = "분할 수업 간격",
                Description = "여러 블록으로 나뉜 수업의 요일 간격을 점수화합니다.",
                Category = "선호",
                Severity = "정보",
                IsEnabled = context.Input.UseSc03
            },
            new RuleDisplayRow
            {
                Id = "SC04",
                Code = "SC04",
                Name = "1교시 배정 제한",
                Description = "교수별 1교시 배정이 과도하지 않도록 점수화합니다.",
                Category = "선호",
                Severity = "정보",
                IsEnabled = context.Input.UseSc04
            },
            new RuleDisplayRow
            {
                Id = "CROSS",
                Code = "CROSS",
                Name = "Cross 구성",
                Description = $"{workspace.CrossGroups.Count}개 Cross 그룹을 같은 시간 배정 조건으로 적용합니다.",
                Category = "연동",
                Severity = "정보",
                IsEnabled = workspace.CrossGroups.Count > 0
            },
            new RuleDisplayRow
            {
                Id = "RETAKE",
                Code = "RETAKE",
                Name = "재수강 고려",
                Description = $"{workspace.RetakeScenarios.Count}개 재수강 시나리오를 자동 편성 조건에 반영합니다.",
                Category = "연동",
                Severity = "정보",
                IsEnabled = context.Input.ConsiderRetakeStudents
            }
        };
    }

    public static IReadOnlyList<ReadinessIssueDisplayRow> BuildReadinessIssues(SchedulerAppContext context)
    {
        var snapshot = context.Workspace.SchedulingSnapshot();
        var rows = TimetableDiagnostics
            .GetInputErrors(
                snapshot.Courses,
                snapshot.Professors,
                snapshot.Rooms,
                snapshot.CrossGroups,
                schedulePolicy: snapshot.SchedulePolicy)
            .Concat(TimetableDiagnostics.GetGenerationErrors(
                snapshot.Courses,
                snapshot.Professors,
                snapshot.Rooms,
                snapshot.CrossGroups,
                snapshot.RetakeScenarios,
                context.Input.ConsiderRetakeStudents,
                snapshot.SchedulePolicy))
            .Distinct()
            .Select((diagnostic, index) => new ReadinessIssueDisplayRow
            {
                Id = $"{diagnostic.Id}-{index}",
                Title = diagnostic.Id.StartsWith("GE", StringComparison.Ordinal) ? "생성 조건 확인 필요" : "입력 데이터 확인 필요",
                RuleCode = diagnostic.Id,
                TargetDisplay = ExtractTargetDisplay(diagnostic.Message),
                Description = diagnostic.Message,
                LocationDisplay = ExtractTargetDisplay(diagnostic.Message),
                ResolutionHint = "관련 교과목, 교수, 강의실, Cross 조건을 수정한 뒤 다시 검증하세요.",
                Severity = "오류",
                Status = "미해결",
                BlocksSave = true
            })
            .ToList();

        var existingDescriptions = rows.Select(row => row.Description).ToHashSet(StringComparer.Ordinal);
        foreach (var issue in ProjectInputReadinessValidator.Validate(context.Workspace))
        {
            if (existingDescriptions.Add(issue.Description))
                rows.Add(new ReadinessIssueDisplayRow
                {
                    Id = $"{issue.RuleCode}-{issue.EntityId}",
                    Title = issue.RuleCode switch
                    {
                        "INPUT-PROF-TIME-MISSING" => "교수 시간 정보 누락",
                        "INPUT-ROOM-AVAILABILITY-MISSING" => "강의실 가용시간 누락",
                        _ => "사용할 수 없는 고정 강의실",
                    },
                    RuleCode = issue.RuleCode,
                    TargetType = issue.EntityType,
                    TargetDisplay = issue.EntityName,
                    LocationDisplay = issue.EntityType == "교수" ? "교수 · 희망/불가시간 관리" : "강의실 관리",
                    Description = issue.Description,
                    ResolutionHint = issue.ResolutionHint,
                    Severity = issue.IsError ? "오류" : "경고",
                    Status = "미해결",
                    BlocksSave = issue.IsError,
                    RouteKey = issue.EntityType == "교수" ? AppRoute.ProfessorManagement : AppRoute.RoomManagement,
                    EntityId = issue.EntityId,
                });
        }

        if (rows.Count > 0)
            return rows;

        return new[]
        {
            new ReadinessIssueDisplayRow
            {
                Id = "READY",
                Title = "자동 편성 가능",
                RuleCode = "READY",
                TargetDisplay = "전체 데이터",
                Description = "필수 입력 오류와 생성 조건 오류가 없습니다.",
                LocationDisplay = "현재 작업공간",
                ResolutionHint = "자동 편성 설정으로 이동해 후보 생성을 시작할 수 있습니다.",
                Severity = "정보",
                Status = "해결됨",
                BlocksSave = false
            }
        };
    }

    public static string SolutionSummary(RankedSolution solution, WorkspaceService workspace)
    {
        var courseCount = solution.Assignment.Select(a => a.CourseId).Distinct(StringComparer.Ordinal).Count();
        var roomCount = solution.Assignment.Select(a => a.RoomId).Distinct(StringComparer.Ordinal).Count();
        var slotCount = solution.Assignment.Select(a => (a.Day, a.Period)).Distinct().Count();
        return $"{courseCount}개 과목 · {roomCount}개 강의실 · {slotCount}개 시간 슬롯";
    }

    public static AppData ResolveSavedSnapshot(string? snapshotJson)
    {
        if (string.IsNullOrWhiteSpace(snapshotJson))
            return AppData.Empty();

        try
        {
            var snapshot = JsonSerializer.Deserialize(snapshotJson, SchedulerJsonContext.Default.AppData);
            if (snapshot == null || !snapshot.Courses.All(IsValidSavedCourse))
                return AppData.Empty();

            RepairLegacyManualBlockCourses(snapshot);
            return snapshot;
        }
        catch (JsonException)
        {
            return AppData.Empty();
        }
    }

    public static IReadOnlyList<SolutionAssignment> SavedAssignments(SavedTimetableRecord record) =>
        record.Assignments
            .Select(row => new SolutionAssignment(
                row.CourseId,
                row.Day,
                row.Period,
                row.RoomId,
                row.AssignmentId ?? ""))
            .ToList();

    private static string ExtractTargetDisplay(string message)
    {
        var colon = message.IndexOf(':');
        if (colon > 0)
            return message[..colon].Trim();

        return "전체 데이터";
    }

    private static bool IsValidSavedCourse(Course course) =>
        course.IsSchoolFixed
        || IsManualBlockCourse(course)
        || (!string.IsNullOrWhiteSpace(course.ProfessorId)
            && !string.IsNullOrWhiteSpace(course.CourseType));

    private static bool IsManualBlockCourse(Course course) =>
        course.Id.StartsWith(ManualBlockCourseIdPrefix, StringComparison.Ordinal)
        && !string.IsNullOrWhiteSpace(course.ProfessorId);

    private static void RepairLegacyManualBlockCourses(AppData snapshot)
    {
        foreach (var course in snapshot.Courses.Where(IsManualBlockCourse))
        {
            if (string.IsNullOrWhiteSpace(course.CourseType))
                course.CourseType = ManualBlockDefaultCourseType;
        }
    }
}
