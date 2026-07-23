using System.Collections.ObjectModel;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using TimetableScheduler.Services;

namespace TimetableScheduler.Views.Pages;

public sealed partial class CourseManagementPage : Page
{
    private readonly SchedulerAppContext _context = App.GetRequiredService<SchedulerAppContext>();
    private bool _isInitialized;
    private bool _isApplyingFilters;
    private bool _isRestoringSelection;

    public ObservableCollection<CourseDisplayRow> FilteredCourses { get; } = new();
    public CourseDisplayRow? SelectedCourse { get; private set; }

    public CourseManagementPage()
    {
        InitializeComponent();
        InitializeFilterOptions();
        _isInitialized = true;
        ApplyFilters();
    }

    protected override void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        _context.RefreshWorkspace();
        InitializeFilterOptions();
        ApplyFilters();
    }

    private void InitializeFilterOptions()
    {
        var rows = _context.Workspace.Courses.Select(course => new CourseDisplayRow(course, _context.Workspace)).ToList();
        SetOptions(CourseSectionFilterComboBox, rows.Select(row => row.Section));
        SetOptions(CourseTypeFilterComboBox, rows.Select(row => row.CourseType));
        SetOptions(CourseBlockFilterComboBox, rows.Select(row => row.BlockStructure));
        SetOptions(CourseHoursFilterComboBox, rows.Select(row => row.WeeklyHours.ToString()));
    }

    private static void SetOptions(ComboBox comboBox, IEnumerable<string> values)
    {
        var selected = (comboBox.SelectedItem as ComboBoxItem)?.Content?.ToString();
        comboBox.Items.Clear();
        comboBox.Items.Add(new ComboBoxItem { Content = "전체" });
        foreach (var value in values.Where(value => !string.IsNullOrWhiteSpace(value)).Distinct().OrderBy(value => value))
            comboBox.Items.Add(new ComboBoxItem { Content = value });
        comboBox.SelectedIndex = 0;

        if (string.IsNullOrWhiteSpace(selected))
            return;

        foreach (var item in comboBox.Items.OfType<ComboBoxItem>())
        {
            if (string.Equals(item.Content?.ToString(), selected, StringComparison.Ordinal))
            {
                comboBox.SelectedItem = item;
                return;
            }
        }
    }

    private string V(ComboBox comboBox) =>
        (comboBox.SelectedItem as ComboBoxItem)?.Content?.ToString() ?? "전체";

    private void ApplyFilters()
    {
        if (!_isInitialized || _isApplyingFilters)
            return;

        try
        {
            _isApplyingFilters = true;
            var previous = SelectedCourse?.Id;
            var workspace = _context.Workspace;
            var rows = workspace.Courses.Select(course => new CourseDisplayRow(course, workspace)).ToList();
            CourseTotalMetric.Value = rows.Count.ToString();
            CourseTeamTeachingMetric.Value = rows.Count(row => row.HasTeamTeaching).ToString();
            CourseFixedMetric.Value = rows.Count(row => row.IsFixed).ToString();
            CourseEnrollmentMetric.Value = workspace.Courses.Sum(course => course.ExpectedEnrollment ?? 0).ToString();

            var query = rows.Where(row =>
                Contains(row.SearchText, CourseSearchBox.Text)
                && (IsAll(V(CourseGradeFilterComboBox)) || row.Grade.ToString() == V(CourseGradeFilterComboBox))
                && (IsAll(V(CourseSectionFilterComboBox)) || row.Section == V(CourseSectionFilterComboBox))
                && (IsAll(V(CourseHoursFilterComboBox)) || row.WeeklyHours.ToString() == V(CourseHoursFilterComboBox))
                && (IsAll(V(CourseBlockFilterComboBox)) || row.BlockStructure == V(CourseBlockFilterComboBox))
                && (IsAll(V(CourseTypeFilterComboBox)) || row.CourseType == V(CourseTypeFilterComboBox))
                && (IsAll(V(CourseStatusFilterComboBox)) || row.Status == V(CourseStatusFilterComboBox))
                && MatchesBoolean(row.HasTeamTeaching, V(CourseTeamTeachingFilterComboBox))
                && MatchesBoolean(row.IsFixed, V(CourseFixedFilterComboBox)));

            FilteredCourses.Clear();
            foreach (var row in query.OrderBy(row => row.Code).ThenBy(row => row.Source.Section))
                FilteredCourses.Add(row);

            CourseResultCountText.Text = $"전체 {rows.Count}개 중 {FilteredCourses.Count}개 표시";

            var selected = FilteredCourses.FirstOrDefault(row => row.Id == previous)
                ?? FilteredCourses.FirstOrDefault();
            _isRestoringSelection = true;
            SelectedCourse = selected;
            CourseListView.SelectedItem = selected;
            _isRestoringSelection = false;

            CourseListView.Visibility = FilteredCourses.Count == 0
                ? Microsoft.UI.Xaml.Visibility.Collapsed
                : Microsoft.UI.Xaml.Visibility.Visible;
            CourseEmptyState.Visibility = FilteredCourses.Count == 0
                ? Microsoft.UI.Xaml.Visibility.Visible
                : Microsoft.UI.Xaml.Visibility.Collapsed;
            UpdateDetailPanel();
        }
        finally
        {
            _isApplyingFilters = false;
        }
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
        var workspace = _context.Workspace;
        CourseDetailInfo.Text =
            $"코드: {row.Code}\n" +
            $"{row.Grade}학년 · {row.Section}분반 · 주 {row.WeeklyHours}시간\n" +
            $"블록: {row.BlockStructure} · 유형: {row.CourseType}\n" +
            $"담당 교수: {SchedulerDisplayText.ProfessorName(workspace, course.ProfessorId)}\n" +
            $"팀티칭: {SchedulerDisplayText.ProfessorNames(workspace, course.CoteachProfs)}\n" +
            $"예상 수강: {course.ExpectedEnrollment?.ToString() ?? "-"}명 · 고정: {(row.IsFixed ? "예" : "아니오")}\n" +
            $"불가 강의실: {SchedulerDisplayText.RoomNames(workspace, course.UnavailableRooms)}\n" +
            $"고정 강의실: {SchedulerDisplayText.RoomNames(workspace, course.FixedRooms)}\n" +
            $"고정 시간: {SchedulerDisplayText.FixedSlots(course.FixedSlots)}\n" +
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

    private static bool Contains(string? source, string? query) =>
        string.IsNullOrWhiteSpace(query)
        || source?.Contains(query.Trim(), StringComparison.CurrentCultureIgnoreCase) == true;

    private static bool IsAll(string? value) =>
        string.IsNullOrWhiteSpace(value)
        || value.Contains("전체", StringComparison.CurrentCultureIgnoreCase)
        || value.Contains("모든", StringComparison.CurrentCultureIgnoreCase)
        || value.Equals("all", StringComparison.CurrentCultureIgnoreCase);

    private static bool MatchesBoolean(bool actual, string? option)
    {
        if (IsAll(option))
            return true;

        return option switch
        {
            not null when option.Contains("예", StringComparison.CurrentCultureIgnoreCase)
                || option.Contains("있음", StringComparison.CurrentCultureIgnoreCase)
                || option.Contains("활성", StringComparison.CurrentCultureIgnoreCase) => actual,
            not null when option.Contains("아니오", StringComparison.CurrentCultureIgnoreCase)
                || option.Contains("없음", StringComparison.CurrentCultureIgnoreCase)
                || option.Contains("비활성", StringComparison.CurrentCultureIgnoreCase) => !actual,
            _ => true,
        };
    }

    private void CourseSearchBox_TextChanged(AutoSuggestBox sender, AutoSuggestBoxTextChangedEventArgs args) =>
        ApplyFilters();

    private void Filter_SelectionChanged(object sender, SelectionChangedEventArgs args) =>
        ApplyFilters();

    private void ResetCourseFiltersButton_Click(object sender, Microsoft.UI.Xaml.RoutedEventArgs args) =>
        ResetFilters();

    private void CourseListView_SelectionChanged(object sender, SelectionChangedEventArgs args)
    {
        if (_isApplyingFilters || _isRestoringSelection)
            return;

        SelectedCourse = CourseListView.SelectedItem as CourseDisplayRow;
        UpdateDetailPanel();
    }
}
