using System.Collections.ObjectModel;
using System.Linq;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using TimetableScheduler.Services;
using TimetableScheduler.Utilities;

namespace TimetableScheduler.Views.Pages;

public sealed partial class ProfessorManagementPage : Page
{
    private readonly SchedulerAppContext _context;
    private bool _isInitialized;
    private bool _isApplyingFilters;
    private bool _isRestoringSelection;

    public ObservableCollection<ProfessorDisplayRow> FilteredProfessors { get; } = new();
    public ProfessorDisplayRow? SelectedProfessor { get; private set; }

    public ProfessorManagementPage()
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

            var previousId = SelectedProfessor?.Id;
            var rows = _context.Workspace.Professors
                .Select(professor => new ProfessorDisplayRow(professor, _context.Workspace))
                .Where(MatchesFilters)
                .OrderBy(row => row.Name)
                .ToList();

            FilteredProfessors.Clear();
            foreach (var row in rows)
                FilteredProfessors.Add(row);

            ProfessorResultCountText.Text = $"전체 {_context.Workspace.Professors.Count}명 중 {FilteredProfessors.Count}명 표시";

            var selected = FilteredProfessors.FirstOrDefault(row => row.Id == previousId) ?? FilteredProfessors.FirstOrDefault();
            _isRestoringSelection = true;
            SelectedProfessor = selected;
            ProfessorListView.SelectedItem = selected;
            _isRestoringSelection = false;

            ProfessorListView.Visibility = FilteredProfessors.Count == 0 ? Visibility.Collapsed : Visibility.Visible;
            ProfessorEmptyState.Visibility = FilteredProfessors.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
            UpdateDetailPanel();
        }
        finally
        {
            _isApplyingFilters = false;
        }
    }

    private bool MatchesFilters(ProfessorDisplayRow row)
    {
        return MockFilterHelper.ContainsIgnoreCase(row.SearchText, ProfessorSearchBox.Text)
            && (MockFilterHelper.IsAllOption(ValueOf(ProfessorTypeFilterComboBox)) || row.ProfessorType == ValueOf(ProfessorTypeFilterComboBox))
            && (MockFilterHelper.IsAllOption(ValueOf(ProfessorStatusFilterComboBox)) || row.Status == ValueOf(ProfessorStatusFilterComboBox))
            && (MockFilterHelper.IsAllOption(ValueOf(ProfessorDepartmentFilterComboBox)) || row.Department == ValueOf(ProfessorDepartmentFilterComboBox))
            && MockFilterHelper.MatchesBooleanOption(row.HasUnavailable, ValueOf(ProfessorUnavailableFilterComboBox))
            && MockFilterHelper.MatchesBooleanOption(row.HasPreferred, ValueOf(ProfessorPreferredFilterComboBox))
            && MockFilterHelper.MatchesBooleanOption(row.HasTeamTeaching, ValueOf(ProfessorTeamTeachingFilterComboBox));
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

        var assigned = _context.Workspace.Courses
            .Where(course => course.ProfessorId == row.Id)
            .Select(course => course.Name)
            .DefaultIfEmpty("없음");
        var team = _context.Workspace.Courses
            .Where(course => course.CoteachProfs.Contains(row.Id))
            .Select(course => course.Name)
            .DefaultIfEmpty("없음");

        ProfessorDetailInfo.Text =
            $"ID: {row.Id}\n" +
            $"담당: {string.Join(", ", assigned)}\n" +
            $"팀티칭: {string.Join(", ", team)}\n" +
            $"불가시간: {SchedulerDisplayText.FixedSlots(row.Source.UnavailableSlots)}\n" +
            $"불가 강의실: {SchedulerDisplayText.RoomNames(_context.Workspace, row.Source.UnavailableRooms)}\n" +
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

    private void ProfessorSearchBox_TextChanged(AutoSuggestBox sender, AutoSuggestBoxTextChangedEventArgs args) => ApplyFilters();
    private void Filter_SelectionChanged(object sender, SelectionChangedEventArgs args) => ApplyFilters();
    private void ResetProfessorFiltersButton_Click(object sender, RoutedEventArgs args) => ResetFilters();

    private void ProfessorListView_SelectionChanged(object sender, SelectionChangedEventArgs args)
    {
        if (_isApplyingFilters || _isRestoringSelection)
            return;

        SelectedProfessor = ProfessorListView.SelectedItem as ProfessorDisplayRow;
        UpdateDetailPanel();
    }

    protected override void OnNavigatedTo(NavigationEventArgs args)
    {
        base.OnNavigatedTo(args);
        ApplyFilters();
    }
}
