using System.Collections.ObjectModel;
using System.Linq;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using TimetableScheduler.Services;
using TimetableScheduler.Utilities;

namespace TimetableScheduler.Views.Pages;

public sealed partial class CourseManagementPage : Page
{
    private readonly SchedulerAppContext _context;
    private bool _isInitialized;
    private bool _isApplyingFilters;
    private bool _isRestoringSelection;

    public ObservableCollection<CourseDisplayRow> FilteredCourses { get; } = new();
    public CourseDisplayRow? SelectedCourse { get; private set; }

    public CourseManagementPage()
    {
        InitializeComponent();
        _context = App.GetRequiredService<SchedulerAppContext>();
        _isInitialized = true;
        ApplyFilters();
    }

    private static string ValueOf(ComboBox comboBox) =>
        (comboBox.SelectedItem as ComboBoxItem)?.Content?.ToString() ?? "전체";

    private void ApplyFilters()
    {
        if (!_isInitialized || _isApplyingFilters)
            return;

        try
        {
            _isApplyingFilters = true;
            _context.RefreshInput();

            var previousId = SelectedCourse?.Id;
            var rows = _context.Workspace.Courses
                .Select(course => new CourseDisplayRow(course, _context.Workspace))
                .Where(MatchesFilters)
                .OrderBy(row => row.Grade)
                .ThenBy(row => row.Code)
                .ThenBy(row => row.Section)
                .ToList();

            FilteredCourses.Clear();
            foreach (var row in rows)
                FilteredCourses.Add(row);

            CourseResultCountText.Text = $"전체 {_context.Workspace.Courses.Count}개 중 {FilteredCourses.Count}개 표시";

            var selected = FilteredCourses.FirstOrDefault(row => row.Id == previousId) ?? FilteredCourses.FirstOrDefault();
            _isRestoringSelection = true;
            SelectedCourse = selected;
            CourseListView.SelectedItem = selected;
            _isRestoringSelection = false;

            CourseListView.Visibility = FilteredCourses.Count == 0 ? Visibility.Collapsed : Visibility.Visible;
            CourseEmptyState.Visibility = FilteredCourses.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
            UpdateDetailPanel();
        }
        finally
        {
            _isApplyingFilters = false;
        }
    }

    private bool MatchesFilters(CourseDisplayRow row)
    {
        return MockFilterHelper.ContainsIgnoreCase(row.SearchText, CourseSearchBox.Text)
            && (MockFilterHelper.IsAllOption(ValueOf(CourseGradeFilterComboBox)) || row.Grade.ToString() == ValueOf(CourseGradeFilterComboBox))
            && (MockFilterHelper.IsAllOption(ValueOf(CourseSectionFilterComboBox)) || row.Section == ValueOf(CourseSectionFilterComboBox))
            && (MockFilterHelper.IsAllOption(ValueOf(CourseHoursFilterComboBox)) || row.WeeklyHours.ToString() == ValueOf(CourseHoursFilterComboBox))
            && (MockFilterHelper.IsAllOption(ValueOf(CourseBlockFilterComboBox)) || row.BlockStructure == ValueOf(CourseBlockFilterComboBox))
            && (MockFilterHelper.IsAllOption(ValueOf(CourseTypeFilterComboBox)) || row.CourseType == ValueOf(CourseTypeFilterComboBox))
            && (MockFilterHelper.IsAllOption(ValueOf(CourseStatusFilterComboBox)) || row.Status == ValueOf(CourseStatusFilterComboBox))
            && MockFilterHelper.MatchesBooleanOption(row.HasTeamTeaching, ValueOf(CourseTeamTeachingFilterComboBox))
            && MockFilterHelper.MatchesBooleanOption(row.IsFixed, ValueOf(CourseFixedFilterComboBox));
    }

    private void UpdateDetailPanel()
    {
        var row = SelectedCourse;
        CourseDetailName.Text = row?.Name ?? "목록에서 항목을 선택하세요.";
        if (row is null)
        {
            CourseDetailInfo.Text = "";
            return;
        }

        var course = row.Source;
        CourseDetailInfo.Text =
            $"코드: {course.Id}\n" +
            $"{course.Grade}학년 · {course.SectionLabel}분반 · 주 {course.HoursPerWeek}시간\n" +
            $"블록: {row.BlockStructure} · 유형: {row.CourseType}\n" +
            $"담당 교수: {SchedulerDisplayText.ProfessorName(_context.Workspace, course.ProfessorId)}\n" +
            $"팀티칭: {SchedulerDisplayText.ProfessorNames(_context.Workspace, course.CoteachProfs)}\n" +
            $"예상 수강: {course.ExpectedEnrollment?.ToString() ?? "-"}명 · 고정: {(row.IsFixed ? "예" : "아니오")}\n" +
            $"고정 시간: {SchedulerDisplayText.FixedSlots(course.FixedSlots)}\n" +
            $"불가 강의실: {SchedulerDisplayText.RoomNames(_context.Workspace, course.UnavailableRooms)}\n" +
            $"고정 강의실: {SchedulerDisplayText.RoomNames(_context.Workspace, course.FixedRooms)}\n" +
            $"상태: {row.Status}";
    }

    private void ResetFilters()
    {
        CourseSearchBox.Text = "";
        foreach (var comboBox in new[]
        {
            CourseGradeFilterComboBox,
            CourseSectionFilterComboBox,
            CourseHoursFilterComboBox,
            CourseBlockFilterComboBox,
            CourseTypeFilterComboBox,
            CourseStatusFilterComboBox,
            CourseTeamTeachingFilterComboBox,
            CourseFixedFilterComboBox
        })
        {
            comboBox.SelectedIndex = 0;
        }

        ApplyFilters();
    }

    private void CourseSearchBox_TextChanged(AutoSuggestBox sender, AutoSuggestBoxTextChangedEventArgs args) => ApplyFilters();
    private void Filter_SelectionChanged(object sender, SelectionChangedEventArgs args) => ApplyFilters();
    private void ResetCourseFiltersButton_Click(object sender, RoutedEventArgs args) => ResetFilters();

    private void CourseListView_SelectionChanged(object sender, SelectionChangedEventArgs args)
    {
        if (_isApplyingFilters || _isRestoringSelection)
            return;

        SelectedCourse = CourseListView.SelectedItem as CourseDisplayRow;
        UpdateDetailPanel();
    }

    protected override void OnNavigatedTo(NavigationEventArgs args)
    {
        base.OnNavigatedTo(args);
        ApplyFilters();
    }
}
