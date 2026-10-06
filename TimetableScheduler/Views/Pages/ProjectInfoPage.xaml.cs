using System;
using System.Linq;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using TimetableScheduler.Data;
using TimetableScheduler.Navigation;
using TimetableScheduler.Services;

namespace TimetableScheduler.Views.Pages;

public sealed partial class ProjectInfoPage : Page
{
    private readonly SchedulerAppContext _context = App.GetRequiredService<SchedulerAppContext>();
    private ProjectRecord? _project;

    public ProjectInfoPage()
    {
        InitializeComponent();
        NavigationIntent.Attach(this);
    }

    protected override void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        _context.RefreshWorkspace();
        LoadProject();
    }

    private void LoadProject()
    {
        _project = _context.Workspace.LoadProjects()
            .FirstOrDefault(project => string.Equals(project.Id, _context.CurrentProjectId, StringComparison.Ordinal));
        if (_project is null)
        {
            ProjectInfoBar.Message = "현재 선택된 프로젝트가 없습니다.";
            ProjectInfoBar.Severity = InfoBarSeverity.Warning;
            ProjectInfoBar.IsOpen = true;
            SaveProjectInfoButton.IsEnabled = false;
            return;
        }

        ProjectNameTextBox.Text = _project.Name;
        AcademicYearNumberBox.Value = _project.AcademicYear;
        SemesterComboBox.SelectedItem = SemesterComboBox.Items
            .OfType<ComboBoxItem>()
            .FirstOrDefault(item => string.Equals(item.Content?.ToString(), _project.SemesterName, StringComparison.OrdinalIgnoreCase));
        DepartmentTextBox.Text = _project.DepartmentName;
        CreatedAtTextBox.Text = _project.CreatedAt.ToString("yyyy-MM-dd HH:mm");
        ProjectInfoBar.IsOpen = false;
        SaveProjectInfoButton.IsEnabled = true;
    }

    private void SaveProjectInfoButton_Click(object sender, RoutedEventArgs e)
    {
        if (_project is null)
            return;
        if (double.IsNaN(AcademicYearNumberBox.Value) || SemesterComboBox.SelectedItem is not ComboBoxItem semester)
        {
            ShowMessage("학년도와 학기를 입력해 주세요.", InfoBarSeverity.Warning);
            return;
        }

        try
        {
            var updated = _context.Workspace.UpdateCurrentProject(
                ProjectNameTextBox.Text,
                (int)AcademicYearNumberBox.Value,
                semester.Content?.ToString() ?? _project.SemesterName);
            _context.RefreshWorkspace(force: true);
            _project = updated;
            LoadProject();
            ShowMessage("프로젝트 정보를 저장했습니다.", InfoBarSeverity.Success);
            SuccessToastService.Show("프로젝트 정보가 수정되었습니다.");
            NavigationService.Instance.Navigate(AppRoute.SavedTimetable);
        }
        catch (Exception ex)
        {
            ShowMessage(ex.Message, InfoBarSeverity.Error);
        }
    }

    private void CancelProjectInfoButton_Click(object sender, RoutedEventArgs e)
    {
        NavigationService.Instance.NavigateReplacingCurrent(AppRoute.SavedTimetable);
    }

    private void ShowMessage(string message, InfoBarSeverity severity)
    {
        ProjectInfoBar.Message = message;
        ProjectInfoBar.Severity = severity;
        ProjectInfoBar.IsOpen = true;
    }
}
