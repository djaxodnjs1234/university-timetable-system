using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using TimetableScheduler.Controls;
using TimetableScheduler.Domain;
using TimetableScheduler.Mock;
using TimetableScheduler.Mock.Models;
using TimetableScheduler.Solver;
using TimetableScheduler.ViewModel.Grid;

namespace TimetableScheduler.Views.Pages;

public sealed partial class TimetableViewerPage : Page
{
    private const double MinZoomScale = 0.5;
    private const double MaxZoomScale = 2.0;
    private const double ZoomStep = 0.1;

    private enum TimetableViewerMode
    {
        Unified,
        Grade,
        Professor,
        Room,
    }

    private static readonly IReadOnlyDictionary<string, string> CourseNames = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["CSE101"] = "객체지향프로그래밍",
        ["CSE201"] = "자료구조",
        ["CSE202"] = "웹프로그래밍",
        ["CSE203"] = "컴퓨터구조",
        ["CSE204"] = "모바일프로그래밍",
        ["CSE205"] = "오픈소스SW",
        ["CSE301"] = "알고리즘",
        ["CSE302"] = "운영체제",
        ["CSE303"] = "데이터베이스",
        ["CSE304"] = "소프트웨어공학",
        ["CSE305"] = "정보보호",
        ["CSE306"] = "프로그래밍언어론",
        ["CSE401"] = "컴퓨터네트워크",
        ["CSE402"] = "인공지능",
        ["CSE403"] = "머신러닝",
        ["CSE404"] = "캡스톤디자인",
        ["CSE405"] = "클라우드컴퓨팅",
        ["CSE406"] = "졸업프로젝트",
        ["CSE407"] = "빅데이터분석",
        ["CSE408"] = "전공세미나",
    };

    private static readonly IReadOnlyDictionary<string, string> ProfessorNames = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["prof-kim"] = "김교수",
        ["prof-lee"] = "이교수",
        ["prof-park"] = "박교수",
        ["prof-choi"] = "최교수",
        ["prof-jung"] = "정교수",
        ["prof-han"] = "한교수",
        ["prof-yoon"] = "윤교수",
        ["prof-cho"] = "조교수",
        ["prof-jang"] = "장교수",
        ["prof-lim"] = "임교수",
    };

    private readonly MockDataStore _mockData = MockDataStore.Instance;
    private readonly UnifiedTimetableViewModel _unifiedGrid = new() { ExpandAllGrades = true };
    private readonly TimetableGridViewModel _filteredGrid = new();
    private MockTimetable? _currentTimetable;
    private IReadOnlyList<SolutionAssignment> _assignments = Array.Empty<SolutionAssignment>();
    private IReadOnlyList<Course> _courses = Array.Empty<Course>();
    private IReadOnlyList<Professor> _professors = Array.Empty<Professor>();
    private IReadOnlyList<Room> _rooms = Array.Empty<Room>();
    private TimetableViewerMode _viewerMode = TimetableViewerMode.Unified;
    private double _zoomScale = 1.0;
    private bool _isPageReady;
    private bool _isUpdatingFilters;

    public TimetableViewerPage()
    {
        InitializeComponent();
        NavigationIntent.Attach(this);
        ViewerTimetableGrid.CellTapped += ViewerTimetableGrid_CellTapped;
        ViewerCourseSearchBox.TextChanged += (_, _) =>
        {
            if (_isPageReady && !_isUpdatingFilters)
                RenderCurrentView();
        };
        ApplyZoomScale(_zoomScale);
        _isPageReady = true;
        RenderTimetable();
    }

    private void RenderTimetable()
    {
        var timetable = _mockData.CurrentTimetable
            ?? _mockData.Timetables.FirstOrDefault(item => item.Assignments.Count > 0);

        if (timetable is null)
        {
            _currentTimetable = null;
            _assignments = Array.Empty<SolutionAssignment>();
            _courses = Array.Empty<Course>();
            _professors = Array.Empty<Professor>();
            _rooms = Array.Empty<Room>();
            ViewerTimetableGrid.SetGrid((UnifiedTimetableViewModel?)null, "");
            ViewerSummaryText.Text = "표시할 저장 시간표가 없습니다.";
            return;
        }

        _mockData.SetCurrentTimetable(timetable.Id);
        _currentTimetable = timetable;
        _assignments = BuildAssignments(timetable).ToList();
        _courses = _mockData.Courses.Select(ToDomainCourse).ToList();
        _professors = _mockData.Professors.Select(ToDomainProfessor).ToList();
        _rooms = _mockData.Rooms.Select(ToDomainRoom).ToList();

        PopulateFilterOptions();
        RenderCurrentView();
    }

    private void RenderCurrentView()
    {
        if (!_isPageReady)
            return;

        if (_currentTimetable is null)
        {
            ViewerTimetableGrid.SetGrid((UnifiedTimetableViewModel?)null, "");
            ViewerSummaryText.Text = "표시할 저장 시간표가 없습니다.";
            return;
        }

        var visibleCourses = BuildVisibleCourses().ToList();
        var visibleAssignments = BuildVisibleAssignments(visibleCourses).ToList();
        var columnCount = 7;

        if (_viewerMode == TimetableViewerMode.Unified)
        {
            _unifiedGrid.Render(visibleAssignments, visibleCourses, _professors, _rooms);
            _unifiedGrid.SetConflictVisuals(BuildViolationLabels(_currentTimetable), Array.Empty<ConflictConnector>());
            ViewerTimetableGrid.SetGrid(_unifiedGrid, "");
            columnCount = _unifiedGrid.DayGroups.Sum(day => Math.Max(1, day.TotalWidth)) + 2;
        }
        else
        {
            _filteredGrid.Render(
                visibleAssignments,
                visibleCourses,
                BuildModeAcceptPredicate(),
                _professors,
                _rooms);
            ViewerTimetableGrid.SetGrid(_filteredGrid, "");
        }

        ViewerTimetableGrid.ZoomScale = _zoomScale;
        UpdateModeButtons();
        UpdateSummary(visibleAssignments, visibleCourses, columnCount);
    }

    private IEnumerable<Course> BuildVisibleCourses()
    {
        var grade = SelectedGradeFilter();
        var professorId = SelectedTag(ViewerProfessorFilterComboBox);
        var section = SelectedSectionFilter();
        var searchText = ViewerCourseSearchBox.Text?.Trim() ?? "";

        return _courses.Where(course =>
            (grade is null || course.Grade == grade.Value)
            && (string.IsNullOrWhiteSpace(professorId)
                || string.Equals(course.ProfessorId, professorId, StringComparison.Ordinal)
                || course.CoteachProfs.Any(id => string.Equals(id, professorId, StringComparison.Ordinal)))
            && (section is null || course.Section == section.Value)
            && (string.IsNullOrWhiteSpace(searchText)
                || course.Id.Contains(searchText, StringComparison.CurrentCultureIgnoreCase)
                || course.Name.Contains(searchText, StringComparison.CurrentCultureIgnoreCase)
                || course.CourseType.Contains(searchText, StringComparison.CurrentCultureIgnoreCase)));
    }

    private IEnumerable<SolutionAssignment> BuildVisibleAssignments(IReadOnlyList<Course> visibleCourses)
    {
        var courseIds = visibleCourses.Select(course => course.Id).ToHashSet(StringComparer.Ordinal);
        var roomId = SelectedTag(ViewerRoomFilterComboBox);
        var status = SelectedStatusFilter();

        return _assignments.Where(assignment =>
            courseIds.Contains(assignment.CourseId)
            && (string.IsNullOrWhiteSpace(roomId)
                || string.Equals(assignment.RoomId, roomId, StringComparison.Ordinal))
            && StatusMatches(assignment, status));
    }

    private Func<Course, string, bool>? BuildModeAcceptPredicate()
    {
        return _viewerMode switch
        {
            TimetableViewerMode.Grade when SelectedGradeFilter() is int grade =>
                (course, _) => course.Grade == grade,
            TimetableViewerMode.Professor when !string.IsNullOrWhiteSpace(SelectedTag(ViewerProfessorFilterComboBox)) =>
                (course, _) =>
                    string.Equals(course.ProfessorId, SelectedTag(ViewerProfessorFilterComboBox), StringComparison.Ordinal)
                    || course.CoteachProfs.Any(id => string.Equals(id, SelectedTag(ViewerProfessorFilterComboBox), StringComparison.Ordinal)),
            TimetableViewerMode.Room when !string.IsNullOrWhiteSpace(SelectedTag(ViewerRoomFilterComboBox)) =>
                (_, roomId) => string.Equals(roomId, SelectedTag(ViewerRoomFilterComboBox), StringComparison.Ordinal),
            _ => null,
        };
    }

    private bool StatusMatches(SolutionAssignment assignment, string status)
    {
        if (string.IsNullOrWhiteSpace(status))
            return true;

        var savedAssignment = _currentTimetable?.Assignments.FirstOrDefault(item =>
            string.Equals(item.Id, assignment.AssignmentId, StringComparison.Ordinal));

        return status switch
        {
            "error" => savedAssignment?.HasError == true,
            "warning" => savedAssignment?.HasWarning == true && savedAssignment?.HasError != true,
            "normal" => savedAssignment is not null && !savedAssignment.HasError && !savedAssignment.HasWarning,
            _ => true,
        };
    }

    private void PopulateFilterOptions()
    {
        var professorId = SelectedTag(ViewerProfessorFilterComboBox);
        var roomId = SelectedTag(ViewerRoomFilterComboBox);
        var section = SelectedSectionFilter()?.ToString();
        var status = SelectedStatusFilter();

        _isUpdatingFilters = true;
        SetComboOptions(
            ViewerProfessorFilterComboBox,
            _professors
                .OrderBy(professor => professor.Name, StringComparer.CurrentCulture)
                .Select(professor => (professor.Name, professor.Id)),
            professorId);
        SetComboOptions(
            ViewerRoomFilterComboBox,
            _rooms
                .OrderBy(room => room.Name, StringComparer.CurrentCulture)
                .Select(room => (room.Name, room.Id)),
            roomId);
        SetComboOptions(
            ViewerSectionFilterComboBox,
            _courses
                .Where(course => course.Section > 0)
                .Select(course => course.Section)
                .Distinct()
                .OrderBy(value => value)
                .Select(value => ($"{(char)('A' + value - 1)}분반", value.ToString())),
            section);
        SetComboOptions(
            ViewerStatusFilterComboBox,
            new[]
            {
                ("정상", "normal"),
                ("경고", "warning"),
                ("오류", "error"),
            },
            status);
        _isUpdatingFilters = false;
    }

    private static void SetComboOptions(
        ComboBox comboBox,
        IEnumerable<(string Label, string Tag)> options,
        string? selectedTag)
    {
        comboBox.Items.Clear();
        comboBox.Items.Add(CreateComboItem("전체", ""));
        foreach (var option in options)
            comboBox.Items.Add(CreateComboItem(option.Label, option.Tag));

        comboBox.SelectedIndex = 0;
        if (string.IsNullOrWhiteSpace(selectedTag))
            return;

        foreach (var item in comboBox.Items.OfType<ComboBoxItem>())
        {
            if (string.Equals(item.Tag?.ToString(), selectedTag, StringComparison.Ordinal))
            {
                comboBox.SelectedItem = item;
                return;
            }
        }
    }

    private static ComboBoxItem CreateComboItem(string label, string tag) =>
        new()
        {
            Content = label,
            Tag = tag,
        };

    private void SetViewerMode(TimetableViewerMode mode)
    {
        _viewerMode = mode;
        EnsureScopedFilterForMode();
        RenderCurrentView();
    }

    private void EnsureScopedFilterForMode()
    {
        _isUpdatingFilters = true;
        if (_viewerMode == TimetableViewerMode.Grade && SelectedGradeFilter() is null)
            SelectComboIndexIfAvailable(ViewerGradeFilterComboBox, 1);
        if (_viewerMode == TimetableViewerMode.Professor && string.IsNullOrWhiteSpace(SelectedTag(ViewerProfessorFilterComboBox)))
            SelectComboIndexIfAvailable(ViewerProfessorFilterComboBox, 1);
        if (_viewerMode == TimetableViewerMode.Room && string.IsNullOrWhiteSpace(SelectedTag(ViewerRoomFilterComboBox)))
            SelectComboIndexIfAvailable(ViewerRoomFilterComboBox, 1);
        _isUpdatingFilters = false;
    }

    private static void SelectComboIndexIfAvailable(ComboBox comboBox, int index)
    {
        if (comboBox.Items.Count > index)
            comboBox.SelectedIndex = index;
    }

    private void UpdateModeButtons()
    {
        ViewerModeText.Text = $"현재 보기: {ModeLabel(_viewerMode)}";
        ApplyViewButtonStyle(ViewerUnifiedViewButton, _viewerMode == TimetableViewerMode.Unified);
        ApplyViewButtonStyle(ViewerGradeViewButton, _viewerMode == TimetableViewerMode.Grade);
        ApplyViewButtonStyle(ViewerProfessorViewButton, _viewerMode == TimetableViewerMode.Professor);
        ApplyViewButtonStyle(ViewerRoomViewButton, _viewerMode == TimetableViewerMode.Room);
    }

    private static void ApplyViewButtonStyle(Button button, bool isActive)
    {
        var resourceKey = isActive ? "AccentButtonStyle" : "GhostButtonStyle";
        if (Application.Current.Resources.TryGetValue(resourceKey, out var value)
            && value is Style style)
        {
            button.Style = style;
        }
    }

    private void UpdateSummary(
        IReadOnlyList<SolutionAssignment> visibleAssignments,
        IReadOnlyList<Course> visibleCourses,
        int columnCount)
    {
        var blockCount = visibleAssignments
            .Select(assignment => assignment.AssignmentId)
            .Where(id => !string.IsNullOrWhiteSpace(id))
            .Distinct(StringComparer.Ordinal)
            .Count();
        ViewerSummaryText.Text =
            $"{_currentTimetable?.Name ?? "시간표"} · {ModeLabel(_viewerMode)} {ModeScopeLabel()} · " +
            $"{visibleAssignments.Count}개 교시 배정 · {blockCount}개 수업 블록 · {visibleCourses.Count}개 과목 · " +
            $"{columnCount}열 · 15행 · {Math.Round(_zoomScale * 100):0}%";
    }

    private void ApplyZoomScale(double scale)
    {
        _zoomScale = Math.Clamp(Math.Round(scale * 10) / 10, MinZoomScale, MaxZoomScale);
        ViewerTimetableGrid.ZoomScale = _zoomScale;
        ViewerZoomPercentText.Text = $"{Math.Round(_zoomScale * 100):0}%";
    }

    private void ViewerUnifiedViewButton_Click(object sender, RoutedEventArgs e) =>
        SetViewerMode(TimetableViewerMode.Unified);

    private void ViewerGradeViewButton_Click(object sender, RoutedEventArgs e) =>
        SetViewerMode(TimetableViewerMode.Grade);

    private void ViewerProfessorViewButton_Click(object sender, RoutedEventArgs e) =>
        SetViewerMode(TimetableViewerMode.Professor);

    private void ViewerRoomViewButton_Click(object sender, RoutedEventArgs e) =>
        SetViewerMode(TimetableViewerMode.Room);

    private void ViewerFilterComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_isPageReady && !_isUpdatingFilters)
            RenderCurrentView();
    }

    private void ViewerZoomInButton_Click(object sender, RoutedEventArgs e)
    {
        ApplyZoomScale(_zoomScale + ZoomStep);
        RenderCurrentView();
    }

    private void ViewerZoomOutButton_Click(object sender, RoutedEventArgs e)
    {
        ApplyZoomScale(_zoomScale - ZoomStep);
        RenderCurrentView();
    }

    private void ViewerFitButton_Click(object sender, RoutedEventArgs e)
    {
        ApplyZoomScale(1.0);
        RenderCurrentView();
    }

    private void ViewerLegendButton_Click(object sender, RoutedEventArgs e)
    {
        ViewerGradeLegendPanel.Visibility = ViewerGradeLegendPanel.Visibility == Visibility.Visible
            ? Visibility.Collapsed
            : Visibility.Visible;
    }

    private void ViewerSafeCommandButton_Click(object sender, RoutedEventArgs e)
    {
        var commandName = sender is Button button ? button.Content?.ToString() : "선택한 기능";
        SelectedClassTitleText.Text = $"{commandName}";
        SelectedClassDetailText.Text =
            "이 조회 화면에서는 시간표 표시가 우선이라, 해당 부가 기능은 앱이 종료되지 않도록 안전 처리했습니다.";
    }

    private static string? SelectedTag(ComboBox comboBox)
    {
        if (comboBox.SelectedItem is not ComboBoxItem item)
            return null;

        var tag = item.Tag?.ToString();
        return string.IsNullOrWhiteSpace(tag) ? null : tag;
    }

    private int? SelectedGradeFilter()
    {
        if (ViewerGradeFilterComboBox.SelectedItem is not ComboBoxItem item)
            return null;

        return item.Content?.ToString() switch
        {
            "1학년" => 1,
            "2학년" => 2,
            "3학년" => 3,
            "4학년" => 4,
            "대학원" => AcademicLevels.GraduateGrade,
            _ => null,
        };
    }

    private int? SelectedSectionFilter()
    {
        var tag = SelectedTag(ViewerSectionFilterComboBox);
        return int.TryParse(tag, out var section) ? section : null;
    }

    private string SelectedStatusFilter() => SelectedTag(ViewerStatusFilterComboBox) ?? "";

    private static string ModeLabel(TimetableViewerMode mode) =>
        mode switch
        {
            TimetableViewerMode.Grade => "학년별",
            TimetableViewerMode.Professor => "교수별",
            TimetableViewerMode.Room => "강의실별",
            _ => "통합",
        };

    private string ModeScopeLabel()
    {
        return _viewerMode switch
        {
            TimetableViewerMode.Grade => $"({GradeScopeLabel(SelectedGradeFilter())})",
            TimetableViewerMode.Professor => $"({SelectedLabel(ViewerProfessorFilterComboBox)})",
            TimetableViewerMode.Room => $"({SelectedLabel(ViewerRoomFilterComboBox)})",
            _ => "",
        };
    }

    private static string SelectedLabel(ComboBox comboBox) =>
        comboBox.SelectedItem is ComboBoxItem item && item.Content is not null
            ? item.Content.ToString() ?? "전체"
            : "전체";

    private static string GradeScopeLabel(int? grade) =>
        grade is int value ? GradeLabel(value) : "전체";

    private static IEnumerable<SolutionAssignment> BuildAssignments(MockTimetable timetable)
    {
        foreach (var assignment in timetable.Assignments)
        {
            var day = DayIndex(assignment.Day);
            if (day < 0)
                continue;

            var duration = Math.Max(1, assignment.Duration);
            foreach (var period in Enumerable.Range(assignment.StartPeriod, duration)
                         .Where(period => period >= 1 && period <= SchedulePeriods.LastPeriod))
            {
                foreach (var roomId in assignment.RoomIds.DefaultIfEmpty(string.Empty))
                    yield return new SolutionAssignment(
                        assignment.CourseId,
                        day,
                        period,
                        roomId,
                        assignment.Id);
            }
        }
    }

    private static Course ToDomainCourse(MockCourse course) =>
        new()
        {
            Id = course.Id,
            Name = CourseNames.TryGetValue(course.Code, out var cleanName) ? cleanName : course.Name,
            Grade = course.Grade,
            HoursPerWeek = course.WeeklyHours,
            CourseType = RequiredCourseCodes.Contains(course.Code) ? "전공필수" : "전공선택",
            ProfessorId = course.PrimaryProfessorId,
            ExpectedEnrollment = course.ExpectedEnrollment,
            Section = SectionNumber(course.Section),
            Department = "컴퓨터공학과",
            FixedRooms = course.FixedRoomIds.ToList(),
            UnavailableRooms = course.UnavailableRoomIds.ToList(),
            BlockStructure = ParseBlockStructure(course.BlockStructure).ToList(),
            IsFixed = course.IsFixed,
            CoteachProfs = course.CoteachProfessorIds.ToList(),
        };

    private static Professor ToDomainProfessor(MockProfessor professor) =>
        new()
        {
            Id = professor.Id,
            Name = ProfessorNames.TryGetValue(professor.Id, out var cleanName) ? cleanName : professor.Name,
        };

    private static Room ToDomainRoom(MockRoom room) =>
        new()
        {
            Id = room.Id,
            Name = CleanRoomName(room),
            Capacity = room.Capacity,
            IsLab = room.IsLaboratory,
        };

    private IReadOnlyDictionary<UnifiedCellKey, string> BuildViolationLabels(MockTimetable timetable)
    {
        var labelsByAssignmentId = timetable.Assignments
            .Where(assignment => assignment.HasError || assignment.HasWarning)
            .ToDictionary(
                assignment => assignment.Id,
                assignment => assignment.HasError
                    ? "오류"
                    : string.IsNullOrWhiteSpace(assignment.WarningCode) ? "경고" : assignment.WarningCode,
                StringComparer.Ordinal);

        var labels = new Dictionary<UnifiedCellKey, string>();
        foreach (var cell in _unifiedGrid.Cells)
        {
            if (labelsByAssignmentId.TryGetValue(cell.Assignment.AssignmentId, out var label))
                labels[new UnifiedCellKey(cell.Day, cell.Period, cell.Grade, cell.SubColumnIdx)] = label;
        }

        return labels;
    }

    private void ViewerTimetableGrid_CellTapped(object? sender, TimetableGridCellTappedEventArgs args)
    {
        if (args.Assignment is null)
        {
            SelectedClassTitleText.Text = $"{DayLabel(args.Day)} {args.Period}교시";
            SelectedClassDetailText.Text = "선택한 칸에는 배정된 수업이 없습니다.";
            return;
        }

        var assignment = args.Assignment;
        SelectedClassTitleText.Text = AssignmentTitle(assignment);
        SelectedClassDetailText.Text =
            $"{DayLabel(args.Day)} {args.Period}교시\n" +
            $"{GradeLabel(args.Grade)} · {assignment.CourseType}\n" +
            $"교수: {BlankFallback(assignment.ProfessorLine, "미지정")}\n" +
            $"강의실: {BlankFallback(assignment.RoomsLabel.Replace("\n", ", "), "미지정")}";
    }

    private static readonly IReadOnlySet<string> RequiredCourseCodes = new HashSet<string>(StringComparer.Ordinal)
    {
        "CSE101",
        "CSE201",
        "CSE301",
        "CSE302",
        "CSE401",
    };

    private static IEnumerable<int> ParseBlockStructure(string value)
    {
        foreach (var part in value.Split('+', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            if (int.TryParse(part, out var length) && length > 0)
                yield return length;
    }

    private static int SectionNumber(string section)
    {
        var text = (section ?? string.Empty).Trim();
        if (text.Length == 0)
            return 1;
        var first = char.ToUpperInvariant(text[0]);
        return first is >= 'A' and <= 'Z' ? first - 'A' + 1 : 1;
    }

    private static int DayIndex(string day) =>
        day switch
        {
            "MON" => 0,
            "TUE" => 1,
            "WED" => 2,
            "THU" => 3,
            "FRI" => 4,
            _ => -1,
        };

    private static string CleanRoomName(MockRoom room)
    {
        var building = room.Id.Contains("-sci-", StringComparison.Ordinal)
            ? "자연관"
            : room.Id.Contains("-conv-", StringComparison.Ordinal)
                ? "통합관"
                : "공학관";
        return $"{building} {room.Number}";
    }

    private static string AssignmentTitle(CellAssignment assignment)
    {
        var section = assignment.ShowSectionLabel && assignment.Section >= 1
            ? $" {((char)('A' + assignment.Section - 1))}"
            : "";
        return $"{assignment.CourseName}{section}";
    }

    private static string DayLabel(int day) =>
        day switch
        {
            0 => "월요일",
            1 => "화요일",
            2 => "수요일",
            3 => "목요일",
            4 => "금요일",
            _ => $"{day}일",
        };

    private static string GradeLabel(int grade) =>
        grade == AcademicLevels.GraduateGrade ? "대학원" : $"{grade}학년";

    private static string BlankFallback(string value, string fallback) =>
        string.IsNullOrWhiteSpace(value) ? fallback : value;
}
