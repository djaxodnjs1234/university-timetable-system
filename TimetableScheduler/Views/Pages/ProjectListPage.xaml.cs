using System.Collections.ObjectModel;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using TimetableScheduler.Services;

namespace TimetableScheduler.Views.Pages;

public sealed partial class ProjectListPage : Page
{
    private readonly SchedulerAppContext _context = App.GetRequiredService<SchedulerAppContext>();
    private bool _ready;
    private bool _isApplying;

    public ObservableCollection<ProjectDisplayRow> FilteredProjects { get; } = new();

    public ProjectListPage()
    {
        InitializeComponent();
        _ready = true;
        ApplyFilters();
    }

    protected override void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        _context.RefreshWorkspace();
        ApplyFilters();
    }

    private void ApplyFilters()
    {
        if (!_ready || _isApplying)
            return;

        try
        {
            _isApplying = true;
            var selected = ProjectListView.SelectedItem as ProjectDisplayRow;
            var rows = _context.Workspace.LoadProjects()
                .Select(project => new ProjectDisplayRow(
                    project,
                    project.Id == _context.Workspace.ActiveProjectId,
                    _context.Workspace.LoadProjectSnapshot(project.Id)))
                .ToArray();
            var status = (ProjectStatusFilterComboBox.SelectedItem as ComboBoxItem)?.Content?.ToString();
            var query = rows.Where(row =>
                Contains(row.SearchText, ProjectSearchBox.Text)
                && (IsAll(status) || row.Status == status));

            FilteredProjects.Clear();
            foreach (var item in query)
                FilteredProjects.Add(item);

            ProjectResultCountText.Text = $"전체 {rows.Length}개 중 {FilteredProjects.Count}개 표시";
            ProjectEmptyState.Visibility = FilteredProjects.Count == 0
                ? Microsoft.UI.Xaml.Visibility.Visible
                : Microsoft.UI.Xaml.Visibility.Collapsed;
            ProjectListView.Visibility = FilteredProjects.Count == 0
                ? Microsoft.UI.Xaml.Visibility.Collapsed
                : Microsoft.UI.Xaml.Visibility.Visible;

            var restore = FilteredProjects.FirstOrDefault(row => row.Id == selected?.Id)
                ?? FilteredProjects.FirstOrDefault(row => row.Id == _context.Workspace.ActiveProjectId)
                ?? FilteredProjects.FirstOrDefault();
            ProjectListView.SelectedItem = restore;
            UpdateDetail(restore);
        }
        finally
        {
            _isApplying = false;
        }
    }

    private void UpdateDetail(ProjectDisplayRow? row)
    {
        if (row is null)
        {
            ProjectDetailName.Text = "목록에서 항목을 선택하세요.";
            ProjectDetailInfo.Text = "";
            ProjectDetailStatus.Text = "";
            OpenSelectedProjectButton.IsEnabled = false;
            return;
        }

        ProjectDetailName.Text = row.Name;
        ProjectDetailInfo.Text =
            $"{row.Description}\n" +
            $"{row.University} · {row.Department}\n" +
            $"{row.AcademicTermDisplay}\n" +
            $"수정: {row.UpdatedAtDisplay}\n" +
            $"진행률 {row.ProgressPercent}%";
        ProjectDetailStatus.Text = $"{row.Status} · 오류 {row.ErrorCount} · 경고 {row.WarningCount}";
        OpenSelectedProjectButton.IsEnabled = row.Id != _context.Workspace.ActiveProjectId;
    }

    private static bool Contains(string? source, string? query) =>
        string.IsNullOrWhiteSpace(query)
        || source?.Contains(query.Trim(), StringComparison.CurrentCultureIgnoreCase) == true;

    private static bool IsAll(string? value) =>
        string.IsNullOrWhiteSpace(value)
        || value.Contains("전체", StringComparison.CurrentCultureIgnoreCase)
        || value.Contains("모든", StringComparison.CurrentCultureIgnoreCase)
        || value.Equals("all", StringComparison.CurrentCultureIgnoreCase);

    private void ProjectSearchBox_TextChanged(AutoSuggestBox sender, AutoSuggestBoxTextChangedEventArgs args) =>
        ApplyFilters();

    private void Filter_SelectionChanged(object sender, SelectionChangedEventArgs args) =>
        ApplyFilters();

    private void ResetProjectFiltersButton_Click(object sender, Microsoft.UI.Xaml.RoutedEventArgs args)
    {
        ProjectSearchBox.Text = "";
        ProjectStatusFilterComboBox.SelectedIndex = 0;
        ApplyFilters();
    }

    private void ProjectListView_SelectionChanged(object sender, SelectionChangedEventArgs args)
    {
        if (!_isApplying)
            UpdateDetail(ProjectListView.SelectedItem as ProjectDisplayRow);
    }

    private void OpenSelectedProjectButton_Click(object sender, Microsoft.UI.Xaml.RoutedEventArgs args)
    {
        if (ProjectListView.SelectedItem is not ProjectDisplayRow row)
            return;

        _context.SelectProject(row.Id);
        ApplyFilters();
    }
}
