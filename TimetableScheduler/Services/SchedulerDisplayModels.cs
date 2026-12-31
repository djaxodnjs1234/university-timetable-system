using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Microsoft.UI.Xaml;
using TimetableScheduler.Data;
using TimetableScheduler.Domain;
using TimetableScheduler.Navigation;
using TimetableScheduler.Scoring;
using TimetableScheduler.Solver;
using TimetableScheduler.ViewModel;
using TimetableScheduler.ViewModel.Pages;

namespace TimetableScheduler.Services;

public sealed class RuleDisplayRow
{
    public string Id { get; set; } = "";
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    public string Description { get; set; } = "";
    public string Category { get; set; } = "";
    public bool IsEnabled { get; set; } = true;
    public double? Weight { get; set; }
    // A hard rule has no weight because it cannot be traded off, which a bare dash does not say.
    public string WeightDisplay => Weight?.ToString("0.###") ?? "해당 없음";
    public string Source { get; set; } = "";
    public string Status { get; set; } = "적용";
    public Visibility ToggleVisibility => Category == "Soft" ? Visibility.Visible : Visibility.Collapsed;
    public Visibility FixedStatusVisibility => Category == "Soft" ? Visibility.Collapsed : Visibility.Visible;
    // Badge tints for the rule table: Hard reads as a blocking constraint, Soft as a preference.
    public string CategoryVariant => Category switch
    {
        "Hard" => "Error",
        "Soft" => "Success",
        _ => "Info",
    };
    // The solver and the scoring tables read Hard/Soft/Policy, so the raw value stays on the
    // model and only what the badge and the filter show is translated.
    public string CategoryLabel => Category switch
    {
        "Hard" => "필수",
        "Soft" => "선호",
        "Policy" => "정책",
        _ => Category,
    };
    public string EnabledLabel => IsEnabled ? "활성" : "비활성";
    public string SearchText => $"{Code} {Name} {Description} {Category} {CategoryLabel} {Status}";
}

public sealed class ReadinessIssueDisplayRow
{
    public string Id { get; set; } = "";
    public string? TimetableId { get; set; }
    public string Title { get; set; } = "";
    public string TitleDisplay => SchedulerDisplayText.UserFacingSchedulerText(Title);
    public string RuleCode { get; set; } = "";
    public string RuleCodeDisplay => SchedulerDisplayText.UserFacingSchedulerText(RuleCode);
    public string TargetType { get; set; } = "데이터";
    public string TargetTypeLabel => string.IsNullOrWhiteSpace(TargetType) ? "데이터" : TargetType;
    public string TargetDisplay { get; set; } = "";
    public string LocationDisplay { get; set; } = "";
    public string Description { get; set; } = "";
    public string DescriptionDisplay => SchedulerDisplayText.UserFacingSchedulerText(Description);
    public string ResolutionHint { get; set; } = "입력 데이터를 확인하세요.";
    public string ResolutionHintDisplay => SchedulerDisplayText.UserFacingSchedulerText(ResolutionHint);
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
    public bool IsChecked { get; set; }
    public SavedTimetableRecord Record { get; }
    public string Id => Record.Id;
    public string ProjectId { get; }
    private string? DisplayName { get; }
    public string Name => DisplayName ?? Record.Name;
    public bool CanModify => DisplayName is null;
    public bool IsFinalized { get; }
    public string FinalizedStatus => "✓";
    public Visibility FinalizedStatusVisibility => IsFinalized ? Visibility.Visible : Visibility.Collapsed;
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
    public DateTime UpdatedAt => Record.UpdatedAt == default ? Record.CreatedAt : Record.UpdatedAt;
    public string UpdatedAtDisplay => UpdatedAt.ToString("yyyy-MM-dd HH:mm");
    public string LastEditedAtDisplayText => $"최근 작업 {UpdatedAtDisplay}";
    public string CreatedAtDisplay => Record.CreatedAt.ToString("yyyy-MM-dd HH:mm");
    public string SearchText => $"{Id} {Name} {FinalizedStatus} {Year} {Semester} {Department}";

    public SavedTimetableDisplayRow(SavedTimetableRecord record, WorkspaceService workspace)
        : this(record, workspace, workspace.SchedulingSnapshot)
    {
    }

    public SavedTimetableDisplayRow(
        SavedTimetableRecord record,
        WorkspaceService workspace,
        Func<AppData> fallbackSnapshotFactory,
        string? projectId = null,
        string? displayName = null,
        bool? isFinalized = null)
    {
        Record = record;
        ProjectId = projectId ?? workspace.ActiveProjectId;
        DisplayName = displayName;
        IsFinalized = isFinalized ?? string.Equals(workspace.FinalizedTimetableId, record.Id, StringComparison.Ordinal);
        var snapshot = SchedulerDisplayText.ResolveSavedSnapshot(record.SnapshotJson);
        if (snapshot.Courses.Count == 0)
            snapshot = fallbackSnapshotFactory();

        var issues = TimetableValidator.Validate(workspace,
            SchedulerDisplayText.SavedAssignments(record),
            record.LunchPeriodsByDay,
            snapshot,
            checkProfessorPreferences: ProjectId == workspace.ActiveProjectId);
        ErrorCount = issues.Count(issue => issue.IsError);
        WarningCount = issues.Count(issue => !issue.IsError);
    }
}

public static class SchedulerDisplayText
{
    private const string ManualBlockCourseIdPrefix = "manual-block-";
    private static readonly string ManualBlockDefaultCourseType = new Course().CourseType;
    private static readonly string[] DayNames = { "월", "화", "수", "목", "금" };

    public static string UserFacingSchedulerText(string value) =>
        value.Replace("OPTIMAL", "최적", StringComparison.OrdinalIgnoreCase)
            .Replace("SC-04", "1교시 제한", StringComparison.OrdinalIgnoreCase);

    public static string DayName(int day) =>
        day >= 0 && day < DayNames.Length ? DayNames[day] : day.ToString();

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
            .Select((diagnostic, index) => BuildDiagnosticReadinessIssue(
                diagnostic, index, snapshot.Courses, snapshot.Professors, snapshot.Rooms))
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

    private static ReadinessIssueDisplayRow BuildDiagnosticReadinessIssue(
        TimetableDiagnostic diagnostic,
        int index,
        IReadOnlyList<Course> courses,
        IReadOnlyList<Professor> professors,
        IReadOnlyList<Room> rooms)
    {
        var target = ResolveDiagnosticTarget(diagnostic.Message, courses, professors, rooms);
        return new ReadinessIssueDisplayRow
        {
            Id = $"{diagnostic.Id}-{index}",
            Title = diagnostic.Id.StartsWith("GE", StringComparison.Ordinal) ? "생성 조건 확인 필요" : "입력 데이터 확인 필요",
            RuleCode = diagnostic.Id,
            TargetType = target.Type,
            TargetDisplay = target.Display,
            Description = diagnostic.Message,
            LocationDisplay = target.Location,
            ResolutionHint = "관련 입력 데이터를 수정한 뒤 준비 상태를 다시 확인하세요.",
            Severity = "오류",
            Status = "미해결",
            BlocksSave = true,
            RouteKey = target.RouteKey,
            EntityId = target.EntityId,
        };
    }

    private static DiagnosticTarget ResolveDiagnosticTarget(
        string message,
        IReadOnlyList<Course> courses,
        IReadOnlyList<Professor> professors,
        IReadOnlyList<Room> rooms)
    {
        var course = courses.FirstOrDefault(item => MessageMentions(message, item.Id, item.Name));
        if (course is not null)
            return new("교과목", course.Id, $"교과목 관리 · {course.Name}", AppRoute.CourseManagement);

        var professor = professors.FirstOrDefault(item => MessageMentions(message, item.Id, item.Name));
        if (professor is not null || message.Contains("교수 관리", StringComparison.Ordinal))
            return new("교수", professor?.Id, professor is null ? "교수 관리" : $"교수 관리 · {professor.Name}", AppRoute.ProfessorManagement);

        var room = rooms.FirstOrDefault(item => MessageMentions(message, item.Id, item.Name));
        if (room is not null || message.Contains("강의실 관리", StringComparison.Ordinal))
            return new("강의실", room?.Id, room is null ? "강의실 관리" : $"강의실 관리 · {room.Name}", AppRoute.RoomManagement);

        return new("입력 데이터", null, ExtractTargetDisplay(message), null);
    }

    private static bool MessageMentions(string message, string id, string name) =>
        (!string.IsNullOrWhiteSpace(id) && message.Contains(id, StringComparison.Ordinal)) ||
        (!string.IsNullOrWhiteSpace(name) && message.Contains(name, StringComparison.Ordinal));

    private sealed record DiagnosticTarget(string Type, string? EntityId, string Display, string? RouteKey)
    {
        public string Location => RouteKey is null ? "현재 입력 데이터" : $"{Type} 관리";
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
            if (snapshot == null
                || snapshot.Courses is null
                || snapshot.Professors is null
                || snapshot.Rooms is null
                || snapshot.CrossGroups is null
                || snapshot.RetakeScenarios is null
                || snapshot.SchedulePolicy is null
                || !snapshot.Courses.All(IsValidSavedCourse))
                return AppData.Empty();

            foreach (var course in snapshot.Courses)
            {
                course.FixedRooms ??= new List<string>();
                course.UnavailableRooms ??= new List<string>();
                course.BlockStructure ??= new List<int>();
                course.FixedSlots ??= new List<TimeSlot>();
                course.CoteachProfs ??= new List<string>();
            }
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
