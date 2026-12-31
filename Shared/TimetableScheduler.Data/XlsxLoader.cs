using System.Diagnostics;
using System.Text.RegularExpressions;
using ClosedXML.Excel;
using TimetableScheduler.Domain;

namespace TimetableScheduler.Data;

public sealed record XlsxLoadResult(
    List<Course> Courses,
    List<Professor> Professors,
    List<Room> Rooms);

public static class XlsxLoader
{
    private const string KoreanMonday = "\uC6D4";
    private const string KoreanTuesday = "\uD654";
    private const string KoreanWednesday = "\uC218";
    private const string KoreanThursday = "\uBAA9";
    private const string KoreanFriday = "\uAE08";
    private const string RequiredType = "\uD544\uC218";
    private const string MajorRequiredType = "\uC804\uD544";
    private const string MajorElectiveType = "\uC804\uC120";
    private const string CapstoneKeyword = "\uCEA1\uC2A4\uD1A4\uB514\uC790\uC778";
    private const string CapstoneLeftKeyword = "\uCEA1\uC2A4\uD1A4";
    private const string CapstoneRightKeyword = "\uB514\uC790\uC778";

    private static readonly Regex ExplicitSectionRegex = new(@"^(?<base>.+)-(?<section>\d{2})$", RegexOptions.Compiled);
    private static readonly Dictionary<string, int> DayMap = new()
    {
        [KoreanMonday] = 0,
        [KoreanTuesday] = 1,
        [KoreanWednesday] = 2,
        [KoreanThursday] = 3,
        [KoreanFriday] = 4,
    };

    private static readonly Regex DayPeriodRegex =
        new($"^([{KoreanMonday}{KoreanTuesday}{KoreanWednesday}{KoreanThursday}{KoreanFriday}])(\\d+)$", RegexOptions.Compiled);
    private static readonly Regex SplitRegex = new(@"[,\s]+", RegexOptions.Compiled);
    private static readonly IReadOnlyList<string> RequiredHeaders = new[]
    {
        "이수 대상 학년",
        "이수 구분",
        "교과목명",
        "학점",
        "교과목코드",
        "담당교수",
        "수강학과",
        "강의시간(강의실)",
    };
    private static readonly int[] LegacyColumnNumbers = { 5, 6, 7, 8, 9, 17, 18, 19 };

    private static List<int> DefaultBlockStructureForHours(int hours) => hours switch
    {
        3 => new List<int> { 1, 2 },
        4 => new List<int> { 2, 2 },
        5 => new List<int> { 1, 2, 2 },
        _ => new List<int> { hours },
    };

    public static void SaveTemplate(string path)
    {
        using var workbook = new XLWorkbook();
        var sheet = workbook.AddWorksheet("개설강좌");
        var headers = RequiredHeaders.Concat(new[] { "시수", "수강 인원" }).ToArray();
        var sample = new[] { "1", "필수", "실습 과목", "2", "C101-01", "김교수", "학과명", "월123/강의실101", "3", "30" };
        for (var column = 0; column < headers.Length; column++)
        {
            sheet.Cell(1, column + 1).Value = headers[column];
            sheet.Cell(2, column + 1).Value = sample[column];
        }
        sheet.Range(1, 1, 2, headers.Length).CreateTable();
        sheet.Columns().AdjustToContents();
        var instructions = workbook.AddWorksheet("작성 안내");
        instructions.Cell(1, 1).Value = "개설강좌 시트의 예시 행을 실제 수업으로 바꾸세요. 열 이름은 유지해 주세요.";
        instructions.Cell(2, 1).Value = "시수는 주당 실제 수업 교시 수입니다. 학점과 다를 수 있습니다. 비우면 강의시간에 적힌 교시 수로 계산합니다.";
        instructions.Cell(3, 1).Value = "강의시간 예: 월12/강의실101 수3/강의실101. 여러 시간은 공백으로 구분합니다.";
        instructions.Cell(4, 1).Value = "프로젝트 전체를 다른 PC로 전달할 때는 전체 프로젝트 화면의 프로젝트 백업을 사용하세요.";
        instructions.Column(1).Width = 100;
        instructions.Range("A1:A4").Style.Alignment.WrapText = true;
        instructions.Rows(1, 4).Height = 40;
        workbook.SaveAs(path);
    }

    public static XlsxLoadResult Load(
        string path,
        IReadOnlyList<AcademicLevelDefinition>? academicLevels = null)
    {
        using var wb = new XLWorkbook(path);
        var sheet = wb.Worksheet(1);
        var headerMap = BuildHeaderMap(sheet);

        var profNames = new HashSet<string>();
        var roomIds = new HashSet<string>();
        var seen = new Dictionary<string, Course>();
        var explicitCourses = new List<Course>();
        var counts = new Dictionary<string, int>();
        var importedBaseIds = new Dictionary<string, string>();

        string GetOrCreateImportedBaseId(string sourceBaseId)
        {
            if (importedBaseIds.TryGetValue(sourceBaseId, out var importedBaseId))
                return importedBaseId;

            importedBaseId = (importedBaseIds.Count + 1).ToString();
            importedBaseIds[sourceBaseId] = importedBaseId;
            return importedBaseId;
        }

        foreach (var row in sheet.RowsUsed().Where(r => r.RowNumber() > headerMap.RowNumber))
        {
            if (IsIgnorableRow(row, headerMap))
                continue;

            var gradeRaw = RequiredCell(row, headerMap, "이수 대상 학년");
            var typeRaw = RequiredCell(row, headerMap, "이수 구분");
            var name = RequiredCell(row, headerMap, "교과목명");
            var creditsRaw = RequiredCell(row, headerMap, "학점");
            var code = RequiredCell(row, headerMap, "교과목코드");
            var professorName = RequiredCell(row, headerMap, "담당교수");
            var department = RequiredCell(row, headerMap, "수강학과");
            var scheduleText = RequiredCell(row, headerMap, "강의시간(강의실)");
            var enrollment = OptionalPositiveInt(row, headerMap, "수강 인원", row.RowNumber());

            if (!AcademicLevels.TryParse(gradeRaw, academicLevels, out var grade))
                Fail($"{row.RowNumber()}행: 학년 값이 올바르지 않습니다: {gradeRaw}");
            var courseType = typeRaw == RequiredType ? MajorRequiredType : MajorElectiveType;

            var credits = ParseRequiredInt(creditsRaw, "학점", row.RowNumber());
            if (credits <= 0)
                Fail($"{row.RowNumber()}행: 학점은 양수여야 합니다: {creditsRaw}");
            if (string.IsNullOrWhiteSpace(code))
                Fail($"{row.RowNumber()}행: 교과목코드를 입력하세요.");
            if (string.IsNullOrWhiteSpace(professorName))
                Fail($"{row.RowNumber()}행: 담당교수를 입력하세요.");

            var schedule = ParseSchedule(scheduleText, row.RowNumber());
            if (schedule.Count == 0)
                Fail($"{row.RowNumber()}행: 강의시간을 입력하세요.");
            var fixedRoom = schedule.Count > 0 ? schedule[0].Room : null;
            var xlsxBlocks = schedule.Select(entry => entry.Periods.Count).ToList();
            var hours = OptionalPositiveInt(row, headerMap, "시수", row.RowNumber())
                ?? schedule.SelectMany(entry => entry.Periods.Select(period => (entry.Day, period))).Distinct().Count();

            List<int> blockStructure;
            if (hours is 3 or 4 or 5) blockStructure = DefaultBlockStructureForHours(hours);
            else if (xlsxBlocks.Count > 0 && xlsxBlocks.Sum() == hours) blockStructure = xlsxBlocks;
            else blockStructure = DefaultBlockStructureForHours(hours);

            var normalizedName = name.Replace(" ", "", StringComparison.Ordinal);
            var isCapstoneDesign =
                normalizedName.Contains(CapstoneKeyword, StringComparison.Ordinal) ||
                (name.Contains(CapstoneLeftKeyword, StringComparison.Ordinal) &&
                 name.Contains(CapstoneRightKeyword, StringComparison.Ordinal));

            var explicitSectionMatch = ExplicitSectionRegex.Match(code);
            var hasExplicitSectionId = explicitSectionMatch.Success;
            var sourceBaseId = hasExplicitSectionId
                ? explicitSectionMatch.Groups["base"].Value
                : DomainHelpers.BaseId(code);
            var isCapstoneCode = sourceBaseId.StartsWith("CP", StringComparison.OrdinalIgnoreCase);
            var shouldCollapseCapstone = hasExplicitSectionId && (isCapstoneDesign || isCapstoneCode);

            var importedBaseId = GetOrCreateImportedBaseId(sourceBaseId);

            if (hasExplicitSectionId && !isCapstoneDesign && !isCapstoneCode)
            {
                var explicitSection = int.Parse(explicitSectionMatch.Groups["section"].Value);
                explicitCourses.Add(new Course
                {
                    Id = $"{importedBaseId}-{explicitSection:D2}",
                    Name = name,
                    Grade = grade,
                    HoursPerWeek = hours,
                    CourseType = courseType,
                    ProfessorId = professorName,
                    ExpectedEnrollment = enrollment,
                    Section = explicitSection,
                    Department = department,
                    FixedRooms = fixedRoom != null ? new List<string> { fixedRoom } : new List<string>(),
                    UnavailableRooms = new List<string>(),
                    BlockStructure = blockStructure,
                });
            }
            else
            {
                counts[sourceBaseId] = shouldCollapseCapstone
                    ? 1
                    : counts.GetValueOrDefault(sourceBaseId, 0) + 1;

                if (!seen.ContainsKey(sourceBaseId))
                {
                    seen[sourceBaseId] = new Course
                    {
                        Id = importedBaseId,
                        Name = name,
                        Grade = grade,
                        HoursPerWeek = hours,
                        CourseType = courseType,
                        ProfessorId = professorName,
                        ExpectedEnrollment = enrollment,
                        Section = 1,
                        Department = department,
                        FixedRooms = fixedRoom != null ? new List<string> { fixedRoom } : new List<string>(),
                        UnavailableRooms = new List<string>(),
                        BlockStructure = blockStructure,
                    };
                }
            }

            if (!string.IsNullOrEmpty(professorName)) profNames.Add(professorName);
            if (fixedRoom != null) roomIds.Add(fixedRoom);
        }

        var courses = seen.Values.Concat(explicitCourses).ToList();
        var professorIds = profNames.OrderBy(name => name)
            .Select((name, index) => (name, id: (index + 1).ToString()))
            .ToDictionary(pair => pair.name, pair => pair.id);
        var roomIdsByName = roomIds.OrderBy(name => name)
            .Select((name, index) => (name, id: (index + 1).ToString()))
            .ToDictionary(pair => pair.name, pair => pair.id);

        foreach (var (sourceBaseId, course) in seen)
        {
            course.Section = counts[sourceBaseId];
            if (professorIds.TryGetValue(course.ProfessorId, out var professorId))
                course.ProfessorId = professorId;
            course.FixedRooms = course.FixedRooms
                .Select(room => roomIdsByName.TryGetValue(room, out var roomId) ? roomId : room)
                .ToList();
        }

        foreach (var course in explicitCourses)
        {
            if (professorIds.TryGetValue(course.ProfessorId, out var professorId))
                course.ProfessorId = professorId;
            course.FixedRooms = course.FixedRooms
                .Select(room => roomIdsByName.TryGetValue(room, out var roomId) ? roomId : room)
                .ToList();
        }

        var professors = professorIds
            .OrderBy(pair => int.Parse(pair.Value))
            .Select(pair => new Professor { Id = pair.Value, Name = pair.Key })
            .ToList();
        var rooms = roomIdsByName
            .OrderBy(pair => int.Parse(pair.Value))
            .Select(pair => new Room { Id = pair.Value, Name = pair.Key, IsImportedFromExcel = true })
            .ToList();

        return new XlsxLoadResult(courses, professors, rooms);
    }

    private sealed record HeaderMap(int RowNumber, IReadOnlyDictionary<string, int> Columns);

    private static HeaderMap BuildHeaderMap(IXLWorksheet sheet)
    {
        var required = RequiredHeaders.Select(NormalizeHeader).ToHashSet(StringComparer.Ordinal);
        HeaderMap? best = null;
        var bestCount = -1;

        foreach (var row in sheet.RowsUsed())
        {
            var columns = new Dictionary<string, int>(StringComparer.Ordinal);
            foreach (var cell in row.CellsUsed())
            {
                var key = NormalizeHeader(cell.GetString());
                if (string.IsNullOrWhiteSpace(key)) continue;
                columns.TryAdd(key, cell.Address.ColumnNumber);
            }

            var count = required.Count(columns.ContainsKey);
            if (count > bestCount)
            {
                best = new HeaderMap(row.RowNumber(), columns);
                bestCount = count;
            }
            if (required.All(columns.ContainsKey))
                return new HeaderMap(row.RowNumber(), columns);
        }

        if (bestCount == 0 && HasLegacyColumnLayout(sheet))
        {
            var columns = RequiredHeaders
                .Select((header, index) => new { Header = NormalizeHeader(header), Column = LegacyColumnNumbers[index] })
                .ToDictionary(pair => pair.Header, pair => pair.Column, StringComparer.Ordinal);
            return new HeaderMap(0, columns);
        }

        var missing = RequiredHeaders
            .Where(header => best == null || !best.Columns.ContainsKey(NormalizeHeader(header)))
            .ToList();
        Fail($"필수 열 이름이 없습니다: {string.Join(", ", missing)}");
        throw new UnreachableException();
    }

    private static bool HasLegacyColumnLayout(IXLWorksheet sheet) =>
        sheet.RowsUsed().Any(row =>
            !string.IsNullOrWhiteSpace(row.Cell(LegacyColumnNumbers[0]).GetString()) &&
            !string.IsNullOrWhiteSpace(row.Cell(LegacyColumnNumbers[2]).GetString()) &&
            !string.IsNullOrWhiteSpace(row.Cell(LegacyColumnNumbers[4]).GetString()) &&
            !string.IsNullOrWhiteSpace(row.Cell(LegacyColumnNumbers[7]).GetString()));

    private static string NormalizeHeader(string? value) =>
        Regex.Replace((value ?? "").Trim(), @"[\s\t\r\n]+", "");

    private static bool IsIgnorableRow(IXLRow row, HeaderMap headerMap)
    {
        var values = RequiredHeaders
            .Select(header => row.Cell(headerMap.Columns[NormalizeHeader(header)]).GetString().Trim())
            .ToList();
        if (values.All(string.IsNullOrWhiteSpace))
            return true;

        var grade = values[0];
        var name = values[2];
        var code = values[4];
        return string.IsNullOrWhiteSpace(grade)
            && string.IsNullOrWhiteSpace(name)
            && string.IsNullOrWhiteSpace(code);
    }

    private static string RequiredCell(IXLRow row, HeaderMap headerMap, string header)
    {
        var value = row.Cell(headerMap.Columns[NormalizeHeader(header)]).GetString().Trim();
        if (string.IsNullOrWhiteSpace(value))
            Fail($"필수 입력 누락 '{header}' ({row.RowNumber()}행)");
        return value;
    }

    private static int? OptionalPositiveInt(IXLRow row, HeaderMap headerMap, string header, int rowNumber)
    {
        if (!headerMap.Columns.TryGetValue(NormalizeHeader(header), out var column))
            return null;
        var value = row.Cell(column).GetString().Trim();
        if (string.IsNullOrWhiteSpace(value))
            return null;
        var parsed = ParseRequiredInt(value, header, rowNumber);
        if (header == "시수" && parsed <= 0) Fail($"{rowNumber}행: 시수는 양수여야 합니다.");
        return parsed > 0 ? parsed : null;
    }

    private static int ParseRequiredInt(string raw, string header, int rowNumber)
    {
        if (int.TryParse(raw, out var value))
            return value;
        if (double.TryParse(raw, out var doubleValue) && Math.Abs(doubleValue - Math.Truncate(doubleValue)) < 0.000001)
            return (int)doubleValue;
        Fail($"정수로 입력해야 하는 항목 '{header}' ({rowNumber}행): {raw}");
        throw new UnreachableException();
    }

    private record ScheduleEntry(int Day, List<int> Periods, string Room);

    private static List<ScheduleEntry> ParseSchedule(string text, int rowNumber)
    {
        var result = new List<ScheduleEntry>();
        if (string.IsNullOrWhiteSpace(text))
            Fail($"{rowNumber}행: 강의시간을 입력하세요.");

        foreach (var part in SplitRegex.Split(text.Trim()))
        {
            if (string.IsNullOrEmpty(part)) continue;
            if (!part.Contains('/'))
                Fail($"{rowNumber}행: 요일·교시/강의실 형식으로 입력하세요: {part}");

            var slash = part.IndexOf('/');
            var timePart = part[..slash];
            var room = part[(slash + 1)..].Trim();
            if (string.IsNullOrWhiteSpace(room))
                Fail($"{rowNumber}행: 강의실을 입력하세요: {part}");

            var match = DayPeriodRegex.Match(timePart);
            if (!match.Success)
                Fail($"{rowNumber}행: 요일과 교시를 확인하세요: {part}");

            var day = DayMap[match.Groups[1].Value];
            var periods = match.Groups[2].Value.Select(ch => ch - '0').ToList();
            if (periods.Count == 0 || periods.Any(p => !SchedulePeriods.All.Contains(p)))
                Fail($"{rowNumber}행: 지원하지 않는 교시입니다: {part}");
            result.Add(new ScheduleEntry(day, periods, room));
        }

        return result;
    }

    private static void Fail(string message)
    {
        Debug.WriteLine($"[XLSX_IMPORT] {message}");
        throw new InvalidDataException(message);
    }
}
