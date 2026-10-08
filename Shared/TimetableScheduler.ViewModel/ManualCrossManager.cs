using TimetableScheduler.Domain;

namespace TimetableScheduler.ViewModel;

public sealed record ManualCrossCourseOption(
    string BaseId,
    string Name,
    int Grade,
    int SectionCount,
    int HoursPerWeek,
    string BlockStructure)
{
    public string Display =>
        $"{Name} ({BaseId}) · 분반 {SectionCount}개 · {HoursPerWeek}h · 블록 {BlockStructure}";

    public override string ToString() => Display;
}

public sealed record ManualCrossGroupOption(string Id, string Display)
{
    public override string ToString() => Display;
}

public sealed record ManualCrossValidationResult(bool CanAdd, string Message, string? DiagnosticId = null)
{
    public static ManualCrossValidationResult Success() => new(true, "");

    public static ManualCrossValidationResult Error(string message, string? diagnosticId = null) =>
        new(false, message, diagnosticId);
}

public sealed record ManualCrossAddResult(bool Success, string Message, CrossGroup? CrossGroup = null, string? DiagnosticId = null);

public sealed class ManualCrossManager
{
    private readonly WorkspaceService _workspace;

    public ManualCrossManager(WorkspaceService workspace)
    {
        _workspace = workspace;
    }

    public IReadOnlyList<ManualCrossCourseOption> GetFirstCourseOptions(int grade) =>
        GetCourseOptions(grade);

    public IReadOnlyList<ManualCrossCourseOption> GetCourseOptions(int grade)
    {
        var usedBaseIds = UsedBaseIds();
        return CourseBaseGroups()
            .Where(pair => IsCrossCandidateGrade(pair.Value[0].Grade))
            .Where(pair => pair.Value[0].Grade == grade)
            .Where(pair => pair.Value.Count >= 2)
            .Where(pair => !usedBaseIds.Contains(pair.Key))
            .OrderBy(pair => pair.Key, StringComparer.Ordinal)
            .Select(pair => ToCourseOption(pair.Key, pair.Value))
            .ToList();
    }

    public IReadOnlyList<ManualCrossCourseOption> GetSecondCourseOptions(int grade, string? firstBaseId)
    {
        firstBaseId = NormalizeBaseId(firstBaseId);
        if (string.IsNullOrWhiteSpace(firstBaseId))
            return Array.Empty<ManualCrossCourseOption>();

        return GetCourseOptions(grade)
            .Where(option => !string.Equals(option.BaseId, firstBaseId, StringComparison.Ordinal))
            .Where(option => ValidatePair(firstBaseId, option.BaseId).CanAdd)
            .ToList();
    }

    public IReadOnlyList<ManualCrossGroupOption> GetRegisteredCrossGroups()
    {
        var groups = CourseBaseGroups();
        return _workspace.CrossGroups
            .OrderBy(group => group.Id, StringComparer.Ordinal)
            .Select(group =>
            {
                var names = group.BaseIds.Select(id =>
                {
                    var name = groups.TryGetValue(id, out var courses) && courses.Count > 0
                        ? courses[0].Name
                        : "?";
                    return $"{id}({name})";
                });
                return new ManualCrossGroupOption(group.Id, $"{group.Id}: {string.Join(" ↔ ", names)}");
            })
            .ToList();
    }

    public ManualCrossValidationResult ValidatePair(string? firstBaseId, string? secondBaseId)
    {
        firstBaseId = NormalizeBaseId(firstBaseId);
        secondBaseId = NormalizeBaseId(secondBaseId);
        if (string.IsNullOrWhiteSpace(firstBaseId))
            return ManualCrossValidationResult.Error("첫 과목을 선택하세요.");
        if (string.IsNullOrWhiteSpace(secondBaseId))
            return ManualCrossValidationResult.Error("두 번째 과목을 선택하세요.");
        if (string.Equals(firstBaseId, secondBaseId, StringComparison.Ordinal))
            return ManualCrossValidationResult.Error("서로 다른 과목 두 개를 선택하세요.");

        var groups = CourseBaseGroups();
        if (!groups.TryGetValue(firstBaseId, out var firstGroup) ||
            !groups.TryGetValue(secondBaseId, out var secondGroup))
            return ManualCrossValidationResult.Error("선택한 과목을 찾을 수 없습니다.");

        if (firstGroup.Count < 2 || secondGroup.Count < 2)
            return ManualCrossValidationResult.Error("분반이 2개 이상인 과목만 교차 과목으로 묶을 수 있습니다.");

        var allGrades = firstGroup.Concat(secondGroup)
            .Select(course => course.Grade)
            .Distinct()
            .ToList();
        if (allGrades.Count != 1 || !IsCrossCandidateGrade(allGrades[0]))
            return ManualCrossValidationResult.Error("같은 학년 과목끼리만 교차 과목으로 묶을 수 있습니다.");

        if (firstGroup.Count != secondGroup.Count)
            return ManualCrossValidationResult.Error("교차 과목으로 묶으려면 각 과목의 분반 수가 같아야 합니다.");

        var hourMismatch = FirstMismatchedPair(
            firstGroup,
            secondGroup,
            (left, right) => left.HoursPerWeek != right.HoursPerWeek);
        if (hourMismatch != null)
            return ManualCrossValidationResult.Error("교차 과목으로 묶으려면 총 시수가 동일해야 합니다.");

        var blockMismatch = FirstMismatchedPair(
            firstGroup,
            secondGroup,
            (left, right) => !EffectiveBlocks(left).SequenceEqual(EffectiveBlocks(right)));
        if (blockMismatch != null)
        {
            var detail =
                $"{CourseSectionLabel(blockMismatch.Value.Left)}: {FormatBlockStructure(EffectiveBlocks(blockMismatch.Value.Left))}, " +
                $"{CourseSectionLabel(blockMismatch.Value.Right)}: {FormatBlockStructure(EffectiveBlocks(blockMismatch.Value.Right))}";
            return ManualCrossValidationResult.Error($"교차 과목으로 묶으려면 블록 구조가 같아야 합니다. ({detail})");
        }

        var alreadyUsed = UsedBaseIds()
            .Where(id => string.Equals(id, firstBaseId, StringComparison.Ordinal)
                || string.Equals(id, secondBaseId, StringComparison.Ordinal))
            .OrderBy(id => id, StringComparer.Ordinal)
            .ToList();
        if (alreadyUsed.Count > 0)
            return ManualCrossValidationResult.Error(
                $"이미 다른 교차 과목에 속한 과목이 있습니다: {string.Join(", ", alreadyUsed)}");

        if (HasFixedTimeConflict(firstGroup, secondGroup))
            return ManualCrossValidationResult.Error(
                "IE-034: 교차 과목을 추가할 수 없습니다. 대응 분반의 고정 시간이 서로 달라 교차 과목과 시간 고정 조건을 동시에 만족할 수 없습니다.",
                "IE-034");

        if (HasSharedProfessor(firstGroup, secondGroup))
            return ManualCrossValidationResult.Error(
                "교차 과목을 추가할 수 없습니다. 두 과목이 같은 교수를 사용합니다.");

        var sharedFixedRooms = SharedFixedRooms(firstGroup, secondGroup);
        if (sharedFixedRooms.Count > 0)
            return ManualCrossValidationResult.Error(
                $"IE-039: 교차 과목을 추가할 수 없습니다. 두 과목이 공통 고정 강의실({string.Join(", ", sharedFixedRooms)})을 사용합니다.",
                "IE-039");

        return ManualCrossValidationResult.Success();
    }

    public ManualCrossAddResult TryAddCross(string? firstBaseId, string? secondBaseId)
    {
        var validation = ValidatePair(firstBaseId, secondBaseId);
        if (!validation.CanAdd)
            return new ManualCrossAddResult(false, validation.Message, DiagnosticId: validation.DiagnosticId);

        var cross = new CrossGroup
        {
            Id = NextCrossId(),
            BaseIds = new List<string>
            {
                NormalizeBaseId(firstBaseId),
                NormalizeBaseId(secondBaseId),
            },
        };
        _workspace.AddCrossGroup(cross);
        return new ManualCrossAddResult(true, "교차 과목을 추가했습니다.", cross);
    }

    public bool DeleteCrossGroup(string? crossGroupId)
    {
        if (string.IsNullOrWhiteSpace(crossGroupId))
            return false;

        var before = _workspace.CrossGroups.Count;
        _workspace.DeleteCrossGroup(crossGroupId.Trim());
        return _workspace.CrossGroups.Count != before;
    }

    public string NextCrossId()
    {
        var ids = _workspace.CrossGroups.Select(group => group.Id).ToHashSet(StringComparer.Ordinal);
        for (var n = 1; ; n++)
        {
            var id = $"X{n:000}";
            if (!ids.Contains(id))
                return id;
        }
    }

    private Dictionary<string, List<Course>> CourseBaseGroups() =>
        _workspace.Courses
            .GroupBy(course => DomainHelpers.BaseId(course.Id), StringComparer.Ordinal)
            .Where(group => !string.IsNullOrWhiteSpace(group.Key))
            .Select(group => new
            {
                BaseId = group.Key,
                Courses = group
                    .OrderBy(course => course.Section)
                    .ThenBy(course => course.Id, StringComparer.Ordinal)
                    .ToList(),
            })
            .Where(group => !string.IsNullOrWhiteSpace(CourseName(group.Courses)))
            .ToDictionary(group => group.BaseId, group => group.Courses, StringComparer.Ordinal);

    private HashSet<string> UsedBaseIds() =>
        _workspace.CrossGroups
            .SelectMany(group => group.BaseIds)
            .Select(NormalizeBaseId)
            .Where(id => !string.IsNullOrWhiteSpace(id))
            .ToHashSet(StringComparer.Ordinal);

    private static ManualCrossCourseOption ToCourseOption(string baseId, IReadOnlyList<Course> courses) =>
        new(
            baseId,
            CourseName(courses),
            courses[0].Grade,
            courses.Count,
            courses[0].HoursPerWeek,
            FormatBlockStructure(EffectiveBlocks(courses[0])));

    private static (Course Left, Course Right)? FirstMismatchedPair(
        IReadOnlyList<Course> firstGroup,
        IReadOnlyList<Course> secondGroup,
        Func<Course, Course, bool> isMismatch)
    {
        for (var index = 0; index < firstGroup.Count; index++)
        {
            var left = firstGroup[index];
            var right = secondGroup[(index + 1) % secondGroup.Count];
            if (isMismatch(left, right))
                return (left, right);
        }

        return null;
    }

    private static bool HasFixedTimeConflict(
        IReadOnlyList<Course> firstGroup,
        IReadOnlyList<Course> secondGroup) =>
        FirstMismatchedPair(
            firstGroup,
            secondGroup,
            (left, right) =>
                left.IsFixed && right.IsFixed
                && !left.FixedSlots.ToHashSet().SetEquals(right.FixedSlots)) != null;

    private static bool HasSharedProfessor(
        IReadOnlyList<Course> firstGroup,
        IReadOnlyList<Course> secondGroup) =>
        firstGroup.SelectMany(ProfessorIds)
            .Intersect(secondGroup.SelectMany(ProfessorIds), StringComparer.Ordinal)
            .Any();

    private static IEnumerable<string> ProfessorIds(Course course) =>
        new[] { course.ProfessorId }.Concat(course.CoteachProfs)
            .Where(id => !string.IsNullOrWhiteSpace(id));

    private static IReadOnlyList<string> SharedFixedRooms(
        IReadOnlyList<Course> firstGroup,
        IReadOnlyList<Course> secondGroup) =>
        firstGroup.SelectMany(course => course.FixedRooms)
            .Intersect(secondGroup.SelectMany(course => course.FixedRooms), StringComparer.Ordinal)
            .OrderBy(roomId => roomId, StringComparer.Ordinal)
            .ToList();

    private static List<int> EffectiveBlocks(Course course) =>
        course.BlockStructure.Count > 0 ? course.BlockStructure.ToList() : new List<int> { course.HoursPerWeek };

    private static string FormatBlockStructure(IEnumerable<int> blocks)
    {
        var text = string.Join("+", blocks);
        return string.IsNullOrWhiteSpace(text) ? "-" : text;
    }

    private static string CourseName(IEnumerable<Course> courses) =>
        courses.Select(course => course.Name?.Trim() ?? "")
            .FirstOrDefault(name => name.Length > 0) ?? "";

    private static string CourseSectionLabel(Course course) =>
        $"{DomainHelpers.BaseId(course.Id)}-{course.Section}";

    private static bool IsCrossCandidateGrade(int grade) =>
        grade > 0;

    private static string NormalizeBaseId(string? baseId) =>
        baseId?.Trim() ?? "";
}
