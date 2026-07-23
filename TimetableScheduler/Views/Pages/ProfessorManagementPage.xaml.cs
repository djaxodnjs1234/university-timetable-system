using System.Collections.ObjectModel;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using TimetableScheduler.Services;

namespace TimetableScheduler.Views.Pages;

public sealed partial class ProfessorManagementPage : Page
{
    private readonly SchedulerAppContext _context = App.GetRequiredService<SchedulerAppContext>();
    private bool _isInitialized;
    private bool _isApplyingFilters;
    private bool _isRestoringSelection;

    public ObservableCollection<ProfessorDisplayRow> FilteredProfessors { get; } = new();
    public ProfessorDisplayRow? SelectedProfessor { get; private set; }

    public ProfessorManagementPage()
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
        var rows = _context.Workspace.Professors.Select(professor => new ProfessorDisplayRow(professor, _context.Workspace)).ToList();
        SetOptions(ProfessorTypeFilterComboBox, rows.Select(row => row.ProfessorType));
        SetOptions(ProfessorDepartmentFilterComboBox, rows.Select(row => row.Department));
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
            var previous = SelectedProfessor?.Id;
            var workspace = _context.Workspace;
            var rows = workspace.Professors.Select(professor => new ProfessorDisplayRow(professor, workspace)).ToList();
            ProfessorTotalMetric.Value = rows.Count.ToString();
            ProfessorFullTimeMetric.Value = rows.Count(row => row.ProfessorType.Contains("전임", StringComparison.CurrentCultureIgnoreCase) || row.ProfessorType.Contains("full", StringComparison.CurrentCultureIgnoreCase)).ToString();
            ProfessorAdjunctMetric.Value = rows.Count(row => row.ProfessorType.Contains("외래", StringComparison.CurrentCultureIgnoreCase) || row.ProfessorType.Contains("adjunct", StringComparison.CurrentCultureIgnoreCase)).ToString();
            ProfessorUnavailableMetric.Value = rows.Count(row => row.HasUnavailable).ToString();
            var query = rows.Where(row =>
                Contains(row.SearchText, ProfessorSearchBox.Text)
                && (IsAll(V(ProfessorTypeFilterComboBox)) || row.ProfessorType == V(ProfessorTypeFilterComboBox))
                && (IsAll(V(ProfessorStatusFilterComboBox)) || row.Status == V(ProfessorStatusFilterComboBox))
                && (IsAll(V(ProfessorDepartmentFilterComboBox)) || row.Department == V(ProfessorDepartmentFilterComboBox))
                && MatchesBoolean(row.HasUnavailable, V(ProfessorUnavailableFilterComboBox))
                && MatchesBoolean(row.HasPreferred, V(ProfessorPreferredFilterComboBox))
                && MatchesBoolean(row.HasTeamTeaching, V(ProfessorTeamTeachingFilterComboBox)));

            FilteredProfessors.Clear();
            foreach (var row in query.OrderBy(row => row.Name))
                FilteredProfessors.Add(row);

            ProfessorResultCountText.Text = $"전체 {rows.Count}명 중 {FilteredProfessors.Count}명 표시";

            var selected = FilteredProfessors.FirstOrDefault(row => row.Id == previous)
                ?? FilteredProfessors.FirstOrDefault();
            _isRestoringSelection = true;
            SelectedProfessor = selected;
            ProfessorListView.SelectedItem = selected;
            _isRestoringSelection = false;

            ProfessorListView.Visibility = FilteredProfessors.Count == 0
                ? Microsoft.UI.Xaml.Visibility.Collapsed
                : Microsoft.UI.Xaml.Visibility.Visible;
            ProfessorEmptyState.Visibility = FilteredProfessors.Count == 0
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
        var row = SelectedProfessor;
        ProfessorDetailName.Text = row?.Name ?? "목록에서 항목을 선택하세요.";
        if (row is null)
        {
            ProfessorDetailInfo.Text = "";
            return;
        }

        var workspace = _context.Workspace;
        var assigned = workspace.Courses
            .Where(course => string.Equals(course.ProfessorId, row.Id, StringComparison.Ordinal))
            .Select(course => course.Name)
            .DefaultIfEmpty("없음");
        var team = workspace.Courses
            .Where(course => course.CoteachProfs.Contains(row.Id, StringComparer.Ordinal))
            .Select(course => course.Name)
            .DefaultIfEmpty("없음");

        ProfessorDetailInfo.Text =
            $"{row.Email}\n" +
            $"{row.Department} · {row.ProfessorType}\n" +
            $"담당: {string.Join(", ", assigned)}\n" +
            $"팀티칭: {string.Join(", ", team)}\n" +
            $"불가 시간 {row.Source.UnavailableSlots.Count}개\n" +
            $"상태: {row.Status}";
    }

    private void ResetFilters()
    {
        ProfessorSearchBox.Text = "";
        foreach (var comboBox in new[]
                 {
                     ProfessorTypeFilterComboBox,
                     ProfessorStatusFilterComboBox,
                     ProfessorDepartmentFilterComboBox,
                     ProfessorUnavailableFilterComboBox,
                     ProfessorPreferredFilterComboBox,
                     ProfessorTeamTeachingFilterComboBox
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

    private void ProfessorSearchBox_TextChanged(AutoSuggestBox sender, AutoSuggestBoxTextChangedEventArgs args) =>
        ApplyFilters();

    private void Filter_SelectionChanged(object sender, SelectionChangedEventArgs args) =>
        ApplyFilters();

    private void ResetProfessorFiltersButton_Click(object sender, Microsoft.UI.Xaml.RoutedEventArgs args) =>
        ResetFilters();

    private void ProfessorListView_SelectionChanged(object sender, SelectionChangedEventArgs args)
    {
        if (_isApplyingFilters || _isRestoringSelection)
            return;

        SelectedProfessor = ProfessorListView.SelectedItem as ProfessorDisplayRow;
        UpdateDetailPanel();
    }
}
