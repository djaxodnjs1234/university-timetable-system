using System;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using TimetableScheduler.Data;
using TimetableScheduler.Domain;
using TimetableScheduler.Navigation;
using TimetableScheduler.Services;
using TimetableScheduler.Solver;
using TimetableScheduler.ViewModel.Grid;

namespace TimetableScheduler.Views.Pages;

public sealed partial class TimetableViewerPage : Page
{
    private const double MinZoomScale = 0.5;
    private const double MaxZoomScale = 2.0;
    private const double ZoomStep = 0.1;
    private const double BaseVisualZoomScale = 1.0;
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
    private bool _isOpeningManualEdit;

    public TimetableViewerPage()
    {
        InitializeComponent();
        NavigationIntent.Attach(this);
        ViewerCourseSearchBox.TextChanged += (_, _) =>
        {
            if (_isPageReady && !_isUpdatingFilters)
                RenderCurrentView();
        };
        ViewerTimetableGrid.FitRowsToAvailableHeight = false;
        ViewerTimetableGrid.ShowAssignmentDetails = ViewerAssignmentDetailsToggle.IsOn;
        ApplyZoomScale(_zoomScale);
        _isPageReady = true;
        RenderTimetable();
    }

    protected override void OnNavigatedTo(Microsoft.UI.Xaml.Navigation.NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        if (e.Parameter is TimetableViewerRequest request)
        {
            _context.RefreshWorkspace(force: true);
            _context.Selection.SelectedTimetable = _context.Workspace.SavedTimetables
                .FirstOrDefault(item => string.Equals(item.Id, request.TimetableId, StringComparison.Ordinal));
        }
        else
        {
            _context.RefreshWorkspace();
        }
        RenderTimetable();
    }

    private void RenderTimetable()
    {
        try
        {
            RenderTimetableCore();
        }
        catch (Exception ex)
        {
            App.ReportUnhandledException(ex, "저장 시간표 조회 오류");
            _currentTimetable = null;
            ViewerTimetableGrid.SetGrid((UnifiedTimetableViewModel?)null, "");
            ViewerChangeHistoryButton.IsEnabled = false;
            OpenValidationReportButton.IsEnabled = false;
            ExportViewerExcelButton.IsEnabled = false;
            ViewerEditButton.IsEnabled = false;
            ViewerPageHeader.Title = "시간표 조회";
            ViewerSummaryText.Text = "저장 시간표를 표시하지 못했습니다. 목록에서 다시 선택해 주세요.";
        }
    }

    private void RenderTimetableCore()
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
            ViewerSummaryText.Text = "표시할 저장 시간표가 없습니다.";
            return;
        }

        _currentTimetable = record;
        var isFinalizedCollection = _context.IsFinalizedTimetableCollectionActive;
        ViewerChangeHistoryButton.IsEnabled = !isFinalizedCollection;
        OpenValidationReportButton.IsEnabled = !isFinalizedCollection;
        ExportViewerExcelButton.IsEnabled = record.StagedBlocks.Count == 0;
        ToolTipService.SetToolTip(ExportViewerExcelButton,
            record.StagedBlocks.Count == 0 ? "Excel 내보내기" : "보관함 수업을 배치한 뒤 내보낼 수 있습니다.");
        ViewerEditButton.IsEnabled = !isFinalizedCollection;
        _snapshot = SchedulerDisplayText.ResolveSavedSnapshot(record.SnapshotJson);
        if (_snapshot.Courses.Count == 0)
            _snapshot = _context.Workspace.SchedulingSnapshot();

        _assignments = SchedulerDisplayText.SavedAssignments(record);
        _courses = _snapshot.Courses;
        _professors = _snapshot.Professors;
        _rooms = _snapshot.Rooms;
        UpdateMinimumTimetableColumns();

        ViewerPageHeader.Title = record.Name;
        var savedRow = new SavedTimetableDisplayRow(record, _context.Workspace);
        ViewerSummaryText.Text =
            $"최근 편집 일시 {savedRow.UpdatedAtDisplay} · 수업 {savedRow.AssignmentCount}개"
            + (record.IsDraft ? $" · 임시 저장 · 보관함 {record.StagedBlocks.Count}개" : "");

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
            ViewerTimetableGrid.Visibility = Visibility.Collapsed;
            ViewerEmptyResultText.Visibility = Visibility.Visible;
            ViewerSummaryText.Text = "표시할 저장 시간표가 없습니다.";
            return;
        }

        var visibleCourses = BuildVisibleCourses().ToList();
        var visibleAssignments = BuildVisibleAssignments(visibleCourses).ToList();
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
        }
        else
        {
            _filteredGrid.Render(
                _assignments,
                _courses,
                BuildActiveFilterPredicate(),
                _professors,
                _rooms,
                _snapshot.SchedulePolicy,
                _currentTimetable.LunchPeriodsByDay);
            ViewerTimetableGrid.SetGrid(_filteredGrid, "");
        }

        var hasVisibleAssignments = _viewerMode == TimetableViewerMode.Unified
            ? _unifiedGrid.Cells.Count > 0
            : _filteredGrid.VisualGrid.Cells.Count > 0;
        ViewerTimetableGrid.Visibility = hasVisibleAssignments ? Visibility.Visible : Visibility.Collapsed;
        ViewerEmptyResultText.Visibility = hasVisibleAssignments ? Visibility.Collapsed : Visibility.Visible;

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

    private Func<Course, string, bool> BuildActiveFilterPredicate()
    {
        var grade = SelectedGradeFilter();
        var professorId = SelectedTag(ViewerProfessorFilterComboBox);
        var roomId = SelectedTag(ViewerRoomFilterComboBox);
        var section = SelectedSectionFilter();
        var searchText = ViewerCourseSearchBox.Text?.Trim() ?? "";

        return (course, assignmentRoomId) =>
            (grade is null || course.Grade == grade.Value)
            && (string.IsNullOrWhiteSpace(professorId)
                || string.Equals(course.ProfessorId, professorId, StringComparison.Ordinal)
                || course.CoteachProfs.Any(id => string.Equals(id, professorId, StringComparison.Ordinal)))
            && (section is null || course.Section == section.Value)
            && (string.IsNullOrWhiteSpace(roomId)
                || string.Equals(assignmentRoomId, roomId, StringComparison.Ordinal))
            && (string.IsNullOrWhiteSpace(searchText)
                || course.Id.Contains(searchText, StringComparison.CurrentCultureIgnoreCase)
                || course.Name.Contains(searchText, StringComparison.CurrentCultureIgnoreCase)
                || course.CourseType.Contains(searchText, StringComparison.CurrentCultureIgnoreCase));
    }

    private void PopulateFilterOptions()
    {
        var gradeId = SelectedGradeFilter()?.ToString();
        var professorId = SelectedTag(ViewerProfessorFilterComboBox);
        var roomId = SelectedTag(ViewerRoomFilterComboBox);
        var section = SelectedSectionFilter()?.ToString();

        _isUpdatingFilters = true;
        SetComboOptions(
            ViewerGradeFilterComboBox,
            AcademicLevels.Normalize(_snapshot.SchedulePolicy.AcademicLevels)
                .Select(level => (level.DisplayName, level.Grade.ToString())),
            gradeId);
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
        comboBox.Items.Add(CreateComboItem(comboBox.Name switch
        {
            "ViewerProfessorFilterComboBox" => "전체 교수",
            "ViewerRoomFilterComboBox" => "전체 강의실",
            "ViewerGradeFilterComboBox" => "전체 학년",
            "ViewerSectionFilterComboBox" => "전체 분반",
            _ => "전체 항목",
        }, ""));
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
        ViewerGradeFilterPanel.Visibility = _viewerMode == TimetableViewerMode.Grade ? Visibility.Visible : Visibility.Collapsed;
        ViewerProfessorFilterPanel.Visibility = _viewerMode == TimetableViewerMode.Professor ? Visibility.Visible : Visibility.Collapsed;
        ViewerRoomFilterPanel.Visibility = _viewerMode == TimetableViewerMode.Room ? Visibility.Visible : Visibility.Collapsed;
    }

    private static void ApplyViewButtonStyle(Button button, bool isActive)
    {
        var resourceKey = isActive ? "SegmentedButtonSelectedStyle" : "SegmentedButtonStyle";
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
        if (!_isPageReady)
            return;

        if (!_isUpdatingFilters)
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

    private void ViewerAssignmentDetailsToggle_Toggled(object sender, RoutedEventArgs e)
    {
        if (_isPageReady)
            ViewerTimetableGrid.ShowAssignmentDetails = ViewerAssignmentDetailsToggle.IsOn;
    }

    private void ExportViewerExcelButton_PointerEntered(object sender, PointerRoutedEventArgs e) =>
        SetViewerExportButtonContentForeground(new SolidColorBrush(Microsoft.UI.Colors.White));

    private void ExportViewerExcelButton_PointerExited(object sender, PointerRoutedEventArgs e) =>
        SetViewerExportButtonContentForeground(ThemeBrushes.Get(this, "InkOnAccentBrush"));

    private void SetViewerExportButtonContentForeground(Brush brush)
    {
        ExportViewerExcelIcon.Foreground = brush;
        ExportViewerExcelText.Foreground = brush;
    }

    private void ViewerChangeHistoryButton_Click(object sender, RoutedEventArgs e)
    {
        if (_context.IsFinalizedTimetableCollectionActive || _currentTimetable is null)
            return;

        _context.SelectSavedTimetable(_currentTimetable.Id);
        NavigationService.Instance.Navigate(AppRoute.ChangeHistory);
    }


    private async void ViewerEditButton_Click(object sender, RoutedEventArgs e)
    {
        if (_isOpeningManualEdit || _context.IsFinalizedTimetableCollectionActive || _currentTimetable is null)
            return;

        _isOpeningManualEdit = true;
        ViewerEditButton.IsEnabled = false;
        try
        {
            _context.RefreshWorkspace(force: true);
            var timetable = _context.Workspace.SavedTimetables
                .FirstOrDefault(item => string.Equals(item.Id, _currentTimetable.Id, StringComparison.Ordinal));
            if (timetable is null)
            {
                ViewerSummaryText.Text = "선택한 시간표가 삭제되었거나 더 이상 존재하지 않습니다. 목록에서 다시 선택하세요.";
                return;
            }

            if (!_context.StartManualEditFromSavedTimetable(timetable))
            {
                await ShowViewerMessageAsync("편집을 열 수 없음", "선택한 시간표를 수동 편집으로 준비하지 못했습니다. 목록에서 다시 선택해 주세요.");
                return;
            }

            NavigationService.Instance.Navigate(AppRoute.ManualEdit);
        }
        catch (Exception ex)
        {
            ViewerSummaryText.Text = "시간표 편집을 준비하지 못했습니다.";
            await ShowViewerMessageAsync("편집을 열 수 없음", $"시간표 편집을 준비하는 중 문제가 발생했습니다.\n상세: {ex.Message}");
        }
        finally
        {
            _isOpeningManualEdit = false;
            ViewerEditButton.IsEnabled = !_context.IsFinalizedTimetableCollectionActive && _currentTimetable is not null;
        }
    }

    private async System.Threading.Tasks.Task ShowViewerMessageAsync(string title, string message)
    {
        var dialog = new ContentDialog
        {
            XamlRoot = XamlRoot,
            Title = title,
            Content = new TextBlock { Text = message, TextWrapping = TextWrapping.WrapWholeWords },
            CloseButtonText = "확인",
            DefaultButton = ContentDialogButton.Close,
        };
        await dialog.ShowAsync();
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

    private async void RenameViewerTimetableButton_Click(object sender, RoutedEventArgs e)
    {
        if (_currentTimetable is null) return;
        var input = new TextBox { Text = _currentTimetable.Name, PlaceholderText = "시간표 이름" };
        var dialog = new ContentDialog { XamlRoot = XamlRoot, Title = "시간표 이름 변경", Content = input, PrimaryButtonText = "적용", CloseButtonText = "취소" };
        if (await dialog.ShowAsync() != ContentDialogResult.Primary || string.IsNullOrWhiteSpace(input.Text)) return;
        SavedTimetableRecord renamed;
        try
        {
            renamed = _context.Workspace.SaveTimetable(input.Text.Trim(), _assignments, _currentTimetable.ManualCrossLinks, _snapshot, _currentTimetable.Id, _currentTimetable.LunchPeriodsByDay, _currentTimetable.StagedBlocks);
        }
        catch (InvalidOperationException ex)
        {
            await new ContentDialog { XamlRoot = XamlRoot, Title = "이름을 바꿀 수 없습니다", Content = ex.Message, CloseButtonText = "확인" }.ShowAsync();
            return;
        }
        _currentTimetable = renamed;
        _context.SelectSavedTimetable(renamed.Id);
        RenderTimetable();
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
        var tag = SelectedTag(ViewerGradeFilterComboBox);
        return int.TryParse(tag, out var grade) ? grade : null;
    }

    private int? SelectedSectionFilter()
    {
        var tag = SelectedTag(ViewerSectionFilterComboBox);
        return int.TryParse(tag, out var section) ? section : null;
    }

    private string GradeLabel(int grade) =>
        AcademicLevels.DisplayName(grade, _snapshot.SchedulePolicy.AcademicLevels);
}
