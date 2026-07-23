using System;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using TimetableScheduler.Controls;
using TimetableScheduler.Data;
using TimetableScheduler.Domain;
using TimetableScheduler.Services;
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

    private readonly SchedulerAppContext _context = App.GetRequiredService<SchedulerAppContext>();
    private readonly UnifiedTimetableViewModel _unifiedGrid = new() { ExpandAllGrades = true };
    private readonly TimetableGridViewModel _filteredGrid = new();
    private SavedTimetableRecord? _currentTimetable;
    private AppData _snapshot = AppData.Empty();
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

    protected override void OnNavigatedTo(Microsoft.UI.Xaml.Navigation.NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        _context.RefreshWorkspace();
        RenderTimetable();
    }

    private void RenderTimetable()
    {
        var record = _context.SelectSavedTimetable(
            _context.Selection.SelectedTimetable?.Id
            ?? _context.LastGeneratedTimetable?.Id);

        if (record is null)
        {
            _currentTimetable = null;
            _snapshot = AppData.Empty();
            _assignments = Array.Empty<SolutionAssignment>();
            _courses = Array.Empty<Course>();
            _professors = Array.Empty<Professor>();
            _rooms = Array.Empty<Room>();
            ViewerTimetableGrid.SetGrid((UnifiedTimetableViewModel?)null, "");
            ViewerSummaryText.Text = "표시할 저장 시간표가 없습니다.";
            ViewerPageHeader.Title = "저장 시간표";
            ViewerDataStatusBadge.Value = "저장 시간표 없음";
            ViewerDataStatusBadge.Variant = "Warning";
            ViewerErrorBadge.Value = "오류 -";
            ViewerWarningBadge.Value = "경고 -";
            return;
        }

        _currentTimetable = record;
        _snapshot = SchedulerDisplayText.ResolveSavedSnapshot(record.SnapshotJson);
        if (_snapshot.Courses.Count == 0)
            _snapshot = _context.Workspace.SchedulingSnapshot();

        _assignments = SchedulerDisplayText.SavedAssignments(record);
        _courses = _snapshot.Courses;
        _professors = _snapshot.Professors;
        _rooms = _snapshot.Rooms;

        var savedRow = new SavedTimetableDisplayRow(record, _context.Workspace);
        ViewerPageHeader.Title = record.Name;
        ViewerDataStatusBadge.Value = savedRow.Status;
        ViewerDataStatusBadge.Variant = savedRow.ErrorCount == 0 ? "Success" : "Error";
        ViewerErrorBadge.Value = savedRow.ErrorCount == 0 ? "오류 없음" : $"오류 {savedRow.ErrorCount}건";
        ViewerErrorBadge.Variant = savedRow.ErrorCount == 0 ? "Success" : "Error";
        ViewerWarningBadge.Value = savedRow.WarningCount == 0 ? "경고 없음" : $"경고 {savedRow.WarningCount}건";
        ViewerWarningBadge.Variant = savedRow.WarningCount == 0 ? "Success" : "Warning";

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
            _unifiedGrid.Render(
                visibleAssignments,
                visibleCourses,
                _professors,
                _rooms,
                _snapshot.SchedulePolicy,
                _currentTimetable.LunchPeriodsByDay);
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
                _rooms,
                _snapshot.SchedulePolicy,
                _currentTimetable.LunchPeriodsByDay);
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
            && StatusMatches(status));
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

    private static bool StatusMatches(string status) =>
        string.IsNullOrWhiteSpace(status) || status == "normal";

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
            new[] { ("정상", "normal") },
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
        new() { Content = label, Tag = tag };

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
            button.Style = style;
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
            $"{columnCount}열 · {Math.Round(_zoomScale * 100):0}%";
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
        var commandName = sender is Button button ? button.Content?.ToString() : "선택 기능";
        SelectedClassTitleText.Text = $"{commandName}";
        SelectedClassDetailText.Text = "이 기능은 화면 이동 또는 후속 작업으로 안전하게 처리됩니다.";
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

    private string ModeScopeLabel() =>
        _viewerMode switch
        {
            TimetableViewerMode.Grade => $"({GradeScopeLabel(SelectedGradeFilter())})",
            TimetableViewerMode.Professor => $"({SelectedLabel(ViewerProfessorFilterComboBox)})",
            TimetableViewerMode.Room => $"({SelectedLabel(ViewerRoomFilterComboBox)})",
            _ => "",
        };

    private static string SelectedLabel(ComboBox comboBox) =>
        comboBox.SelectedItem is ComboBoxItem item && item.Content is not null
            ? item.Content.ToString() ?? "전체"
            : "전체";

    private static string GradeScopeLabel(int? grade) =>
        grade is int value ? GradeLabel(value) : "전체";

    private void ViewerTimetableGrid_CellTapped(object? sender, TimetableGridCellTappedEventArgs args)
    {
        if (args.Assignment is null)
        {
            SelectedClassTitleText.Text = $"{DayLabel(args.Day)} {args.Period}교시";
            SelectedClassDetailText.Text = "선택한 칸에 배정된 수업이 없습니다.";
            return;
        }

        var assignment = args.Assignment;
        SelectedClassTitleText.Text = AssignmentTitle(assignment);
        SelectedClassDetailText.Text =
            $"{DayLabel(args.Day)} {args.Period}교시\n" +
            $"{GradeLabel(args.Grade)} · {assignment.CourseType}\n" +
            $"교수: {BlankFallback(assignment.ProfessorLine, "미정")}\n" +
            $"강의실: {BlankFallback(assignment.RoomsLabel.Replace("\n", ", "), "미정")}";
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
