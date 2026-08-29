using System;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using TimetableScheduler.Data;
using TimetableScheduler.Domain;
using TimetableScheduler.Navigation;
using TimetableScheduler.Services;
using TimetableScheduler.Solver;
using TimetableScheduler.ViewModel.Grid;

namespace TimetableScheduler.Views.Pages;

public sealed partial class TimetableViewerPage : Page
{
    private const double MinZoomScale = 0.7;
    private const double MaxZoomScale = 2.8;
    private const double ZoomStep = 0.1;
    private const double BaseVisualZoomScale = 0.7;
    private const double OverviewZoomScale = 1.0;

    private enum TimetableViewerMode
    {
        Unified,
        Grade,
        Professor,
        Room,
    }

    private readonly SchedulerAppContext _context = App.GetRequiredService<SchedulerAppContext>();
    private readonly UnifiedTimetableViewModel _unifiedGrid = new() { ExpandAllGrades = true };
    private readonly UnifiedTimetableViewModel _layoutReferenceGrid = new() { ExpandAllGrades = true };
    private readonly TimetableGridViewModel _filteredGrid = new();
    private SavedTimetableRecord? _currentTimetable;
    private AppData _snapshot = AppData.Empty();
    private IReadOnlyList<SolutionAssignment> _assignments = Array.Empty<SolutionAssignment>();
    private IReadOnlyList<Course> _courses = Array.Empty<Course>();
    private IReadOnlyList<Professor> _professors = Array.Empty<Professor>();
    private IReadOnlyList<Room> _rooms = Array.Empty<Room>();
    private TimetableViewerMode _viewerMode = TimetableViewerMode.Unified;
    private double _zoomScale = OverviewZoomScale;
    private bool _isPageReady;
    private bool _isUpdatingFilters;
    private bool _areViewerFiltersVisible;

    public TimetableViewerPage()
    {
        InitializeComponent();
        SizeChanged += (_, args) => ViewerStepIndicator.SetAvailableWidth(args.NewSize.Width);
        NavigationIntent.Attach(this);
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
            ViewerTimetableGrid.MinimumTimetableColumns = 0;
            ViewerTimetableGrid.SetGrid((UnifiedTimetableViewModel?)null, "");
            ViewerChangeHistoryButton.IsEnabled = false;
            OpenValidationReportButton.IsEnabled = false;
            ExportViewerExcelButton.IsEnabled = false;
            ViewerEditButton.IsEnabled = false;
            ViewerPageHeader.Title = "시간표 조회";
            ViewerPageHeader.Description = "표시할 저장 시간표가 없습니다.";
            return;
        }

        _currentTimetable = record;
        var isFinalizedCollection = _context.IsFinalizedTimetableCollectionActive;
        ViewerChangeHistoryButton.IsEnabled = !isFinalizedCollection;
        OpenValidationReportButton.IsEnabled = !isFinalizedCollection;
        ExportViewerExcelButton.IsEnabled = true;
        ViewerEditButton.IsEnabled = !isFinalizedCollection;
        _snapshot = SchedulerDisplayText.ResolveSavedSnapshot(record.SnapshotJson);
        if (_snapshot.Courses.Count == 0)
            _snapshot = _context.Workspace.SchedulingSnapshot();

        _assignments = SchedulerDisplayText.SavedAssignments(record);
        _courses = _snapshot.Courses;
        _professors = _snapshot.Professors;
        _rooms = _snapshot.Rooms;
        UpdateMinimumTimetableColumns();

        var savedRow = new SavedTimetableDisplayRow(record, _context.Workspace);
        ViewerPageHeader.Title = record.Name;
        ViewerPageHeader.Description =
            $"만든 날짜 {record.CreatedAt:yyyy-MM-dd HH:mm} · 수업 {savedRow.AssignmentCount}개 · " +
            $"오류 {savedRow.ErrorCount}건 · 경고 {savedRow.WarningCount}건";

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
            ViewerPageHeader.Description = "표시할 저장 시간표가 없습니다.";
            return;
        }

        var visibleCourses = BuildVisibleCourses().ToList();
        var visibleAssignments = BuildVisibleAssignments(visibleCourses).ToList();
        var keptUnifiedFallback = _viewerMode != TimetableViewerMode.Unified
            && visibleAssignments.Count == 0
            && _assignments.Count > 0;

        if (_viewerMode == TimetableViewerMode.Unified || keptUnifiedFallback)
        {
            _unifiedGrid.Render(
                keptUnifiedFallback ? _assignments : visibleAssignments,
                keptUnifiedFallback ? _courses : visibleCourses,
                _professors,
                _rooms,
                _snapshot.SchedulePolicy,
                _currentTimetable.LunchPeriodsByDay);
            ViewerTimetableGrid.SetGrid(_unifiedGrid, "");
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

        ApplyZoomScale(_zoomScale);
        UpdateModeButtons();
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

        return _assignments.Where(assignment =>
            courseIds.Contains(assignment.CourseId)
            && (string.IsNullOrWhiteSpace(roomId)
                || string.Equals(assignment.RoomId, roomId, StringComparison.Ordinal)));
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

    private void PopulateFilterOptions()
    {
        var professorId = SelectedTag(ViewerProfessorFilterComboBox);
        var roomId = SelectedTag(ViewerRoomFilterComboBox);
        var section = SelectedSectionFilter()?.ToString();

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
        SetViewerFiltersVisible(mode != TimetableViewerMode.Unified);
        EnsureScopedFilterForMode();
        RenderCurrentView();
    }

    private void EnsureScopedFilterForMode()
    {
        _isUpdatingFilters = true;
        try
        {
            if (_viewerMode == TimetableViewerMode.Unified)
            {
                SelectComboIndexIfAvailable(ViewerGradeFilterComboBox, 0);
                SelectComboIndexIfAvailable(ViewerProfessorFilterComboBox, 0);
                SelectComboIndexIfAvailable(ViewerRoomFilterComboBox, 0);
                SelectComboIndexIfAvailable(ViewerSectionFilterComboBox, 0);
                return;
            }

            if (_viewerMode == TimetableViewerMode.Grade)
            {
                if (SelectedGradeFilter() is null)
                    SelectComboIndexIfAvailable(ViewerGradeFilterComboBox, 1);
                SelectComboIndexIfAvailable(ViewerProfessorFilterComboBox, 0);
                SelectComboIndexIfAvailable(ViewerRoomFilterComboBox, 0);
            }
            else if (_viewerMode == TimetableViewerMode.Professor)
            {
                SelectComboIndexIfAvailable(ViewerGradeFilterComboBox, 0);
                if (string.IsNullOrWhiteSpace(SelectedTag(ViewerProfessorFilterComboBox)))
                    SelectComboIndexIfAvailable(ViewerProfessorFilterComboBox, 1);
                SelectComboIndexIfAvailable(ViewerRoomFilterComboBox, 0);
            }
            else if (_viewerMode == TimetableViewerMode.Room)
            {
                SelectComboIndexIfAvailable(ViewerGradeFilterComboBox, 0);
                SelectComboIndexIfAvailable(ViewerProfessorFilterComboBox, 0);
                if (string.IsNullOrWhiteSpace(SelectedTag(ViewerRoomFilterComboBox)))
                    SelectComboIndexIfAvailable(ViewerRoomFilterComboBox, 1);
            }
        }
        finally
        {
            _isUpdatingFilters = false;
        }
    }

    private static void SelectComboIndexIfAvailable(ComboBox comboBox, int index)
    {
        if (comboBox.Items.Count > index)
            comboBox.SelectedIndex = index;
    }

    private void UpdateModeButtons()
    {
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

    private void ApplyZoomScale(double scale)
    {
        _zoomScale = Math.Clamp(Math.Round(scale * 10) / 10, MinZoomScale, MaxZoomScale);
        ViewerTimetableGrid.ZoomScale = _zoomScale * BaseVisualZoomScale;
        ViewerZoomPercentText.Text = $"{Math.Round(_zoomScale * 100):0}%";
    }

    private void UpdateMinimumTimetableColumns()
    {
        if (_assignments.Count == 0 || _courses.Count == 0)
        {
            ViewerTimetableGrid.MinimumTimetableColumns = 0;
            return;
        }

        _layoutReferenceGrid.Render(
            _assignments,
            _courses,
            _professors,
            _rooms,
            _snapshot.SchedulePolicy,
            _currentTimetable?.LunchPeriodsByDay);
        ViewerTimetableGrid.MinimumTimetableColumns = _layoutReferenceGrid.DayGroups
            .Sum(group => Math.Max(1, group.TotalWidth));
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
        ApplyZoomScale(OverviewZoomScale);
        RenderCurrentView();
    }

    private void ViewerChangeHistoryButton_Click(object sender, RoutedEventArgs e)
    {
        if (_context.IsFinalizedTimetableCollectionActive || _currentTimetable is null)
            return;

        _context.SelectSavedTimetable(_currentTimetable.Id);
        NavigationService.Instance.Navigate(AppRoute.ChangeHistory);
    }

    private void ToggleViewerFiltersButton_Click(object sender, RoutedEventArgs e)
    {
        SetViewerFiltersVisible(!_areViewerFiltersVisible);
    }

    private void SetViewerFiltersVisible(bool isVisible)
    {
        _areViewerFiltersVisible = isVisible;
        ViewerFiltersScrollViewer.Visibility = isVisible ? Visibility.Visible : Visibility.Collapsed;
        ToggleViewerFiltersButton.Content = isVisible ? "필터 접기" : "필터 펼치기";
    }

    private void ViewerEditButton_Click(object sender, RoutedEventArgs e)
    {
        if (_context.IsFinalizedTimetableCollectionActive
            || _currentTimetable is null
            || !_context.StartManualEditFromSavedTimetable(_currentTimetable))
            return;

        NavigationService.Instance.Navigate(AppRoute.ManualEdit);
    }

    private void OpenValidationReportButton_Click(object sender, RoutedEventArgs e)
    {
        if (_context.IsFinalizedTimetableCollectionActive || _currentTimetable is null)
            return;

        _context.SelectSavedTimetable(_currentTimetable.Id);
        NavigationService.Instance.Navigate(AppRoute.ValidationReport);
    }

    private void ViewerListButton_Click(object sender, RoutedEventArgs e) =>
        NavigationService.Instance.Navigate(
            AppRoute.SavedTimetable,
            _context.IsFinalizedTimetableCollectionActive ? new FinalizedTimetableCollectionRequest() : null);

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

    private static string GradeLabel(int grade) =>
        grade == AcademicLevels.GraduateGrade ? "대학원" : $"{grade}학년";
}
