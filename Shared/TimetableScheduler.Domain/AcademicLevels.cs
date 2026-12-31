using System.Globalization;

namespace TimetableScheduler.Domain;

public sealed record AcademicLevel(int Grade, string DisplayName);

public enum AcademicLevelKind
{
    Undergraduate,
    Graduate,
}

public sealed record AcademicLevelDefinition(
    int Grade,
    string DisplayName,
    string ColorHex,
    AcademicLevelKind Kind,
    int SortOrder);

public static class AcademicLevels
{
    public const int GraduateGrade = 5;

    private static readonly int[] UndergraduateGradeValues = { 1, 2, 3, 4 };
    private static readonly int[] AllGradeValues = { 1, 2, 3, 4, GraduateGrade };

    public static IReadOnlyList<int> UndergraduateGrades { get; } =
        Array.AsReadOnly(UndergraduateGradeValues);

    public static IReadOnlyList<int> AllGrades { get; } =
        Array.AsReadOnly(AllGradeValues);

    public static IReadOnlyList<AcademicLevel> All { get; } =
        Array.AsReadOnly(AllGradeValues.Select(grade => new AcademicLevel(grade, DisplayName(grade))).ToArray());

    public static IReadOnlyList<AcademicLevelDefinition> DefaultDefinitions() =>
        new[]
        {
            new AcademicLevelDefinition(1, "1학년", "#FFF9C4", AcademicLevelKind.Undergraduate, 1),
            new AcademicLevelDefinition(2, "2학년", "#DCEDC8", AcademicLevelKind.Undergraduate, 2),
            new AcademicLevelDefinition(3, "3학년", "#BBDEFB", AcademicLevelKind.Undergraduate, 3),
            new AcademicLevelDefinition(4, "4학년", "#FFCDD2", AcademicLevelKind.Undergraduate, 4),
            new AcademicLevelDefinition(GraduateGrade, "대학원", "#D1C4E9", AcademicLevelKind.Graduate, int.MaxValue),
        };

    public static IReadOnlyList<AcademicLevelDefinition> Normalize(
        IEnumerable<AcademicLevelDefinition>? definitions)
    {
        var normalized = (definitions ?? DefaultDefinitions())
            .Where(item => item.Grade > 0 && !string.IsNullOrWhiteSpace(item.DisplayName))
            .GroupBy(item => item.Grade)
            .Select(group => group.First() with
            {
                DisplayName = group.First().DisplayName.Trim(),
                ColorHex = NormalizeColor(group.First().ColorHex),
            })
            .ToList();

        if (normalized.Count == 0)
            normalized.AddRange(DefaultDefinitions());
        if (normalized.All(item => item.Grade != GraduateGrade))
            normalized.Add(DefaultDefinitions().Single(item => item.Grade == GraduateGrade));

        var graduateIndex = normalized.FindIndex(item => item.Grade == GraduateGrade);
        normalized[graduateIndex] = normalized[graduateIndex] with
        {
            Kind = AcademicLevelKind.Graduate,
            SortOrder = int.MaxValue,
        };

        return normalized
            .OrderBy(item => item.Kind == AcademicLevelKind.Graduate)
            .ThenBy(item => item.SortOrder)
            .ThenBy(item => item.Grade)
            .ToList();
    }

    public static IReadOnlyList<int> GradeValues(IEnumerable<AcademicLevelDefinition>? definitions) =>
        Normalize(definitions).Select(item => item.Grade).ToList();

    public static string DisplayName(int grade, IEnumerable<AcademicLevelDefinition>? definitions) =>
        Normalize(definitions).FirstOrDefault(item => item.Grade == grade)?.DisplayName
        ?? DisplayName(grade);

    public static string ColorHex(int grade, IEnumerable<AcademicLevelDefinition>? definitions) =>
        Normalize(definitions).FirstOrDefault(item => item.Grade == grade)?.ColorHex
        ?? "#ECECE6";

    public static bool TryParse(
        string? value,
        IEnumerable<AcademicLevelDefinition>? definitions,
        out int grade)
    {
        var text = (value ?? string.Empty).Trim();
        var match = Normalize(definitions).FirstOrDefault(item =>
            string.Equals(item.DisplayName, text, StringComparison.CurrentCultureIgnoreCase));
        if (match != null)
        {
            grade = match.Grade;
            return true;
        }

        return TryParse(value, out grade)
            && GradeValues(definitions).Contains(grade);
    }

    public static string DisplayName(int grade) =>
        grade == GraduateGrade ? "대학원" : grade > 0 ? $"{grade}학년" : "";

    public static bool TryParse(string? value, out int grade)
    {
        grade = 0;
        var text = (value ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(text))
            return false;

        var compact = string.Concat(text.Where(ch => !char.IsWhiteSpace(ch)));
        if (TryParseNumber(compact, out grade))
            return true;

        if (compact.EndsWith("학년", StringComparison.Ordinal) &&
            TryParseNumber(compact[..^2], out grade))
            return true;

        var lowered = compact.ToLowerInvariant();
        if (lowered is "대학원" or "대학원생" or "석사" or "박사" or "석박사" or "graduate" or "grad")
        {
            grade = GraduateGrade;
            return true;
        }

        return false;
    }

    private static bool TryParseNumber(string text, out int grade)
    {
        if (int.TryParse(text, NumberStyles.Integer, CultureInfo.CurrentCulture, out grade) ||
            int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out grade))
        {
            return grade > 0;
        }

        if (double.TryParse(text, NumberStyles.Float, CultureInfo.CurrentCulture, out var current) ||
            double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out current))
        {
            grade = (int)current;
            return grade > 0;
        }

        grade = 0;
        return false;
    }

    public static string NormalizeColor(string? value)
    {
        var text = (value ?? string.Empty).Trim().ToUpperInvariant();
        return text.Length == 7
            && text[0] == '#'
            && text.Skip(1).All(Uri.IsHexDigit)
                ? text
                : "#ECECE6";
    }
}
