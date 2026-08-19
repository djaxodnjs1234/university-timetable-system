using System.Collections.ObjectModel;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using TimetableScheduler.Data;
using TimetableScheduler.Navigation;
using TimetableScheduler.Services;

namespace TimetableScheduler.Views.Pages;

public enum NewProjectStartMethod
{
    Blank,
    Duplicate,
    Excel,
}

public sealed record NewProjectSetupRequest(NewProjectStartMethod Method, string? SourceProjectId = null);

public sealed partial class NewProjectMethodPage : Page
{
    private readonly SchedulerAppContext _context = App.GetRequiredService<SchedulerAppContext>();
    private NewProjectStartMethod _selectedMethod = NewProjectStartMethod.Blank;

    public ObservableCollection<ProjectRecord> SourceProjects { get; } = new();

    public NewProjectMethodPage()
    {
        InitializeComponent();
        NavigationIntent.Attach(this);
    }

    protected override void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        SourceProjects.Clear();
        foreach (var project in _context.Workspace.LoadProjects())
            SourceProjects.Add(project);
        SetSelectedMethod(_selectedMethod);
    }

    private void SelectBlankProjectMethodButton_Click(object sender, RoutedEventArgs e) =>
        SetSelectedMethod(NewProjectStartMethod.Blank);

    private void SelectDuplicateProjectMethodButton_Click(object sender, RoutedEventArgs e) =>
        SetSelectedMethod(NewProjectStartMethod.Duplicate);

    private void SelectExcelImportMethodButton_Click(object sender, RoutedEventArgs e) =>
        SetSelectedMethod(NewProjectStartMethod.Excel);

    private void SetSelectedMethod(NewProjectStartMethod method)
    {
        _selectedMethod = method;
        var isDuplicate = method == NewProjectStartMethod.Duplicate;
        SourceProjectComboBox.Visibility = isDuplicate ? Visibility.Visible : Visibility.Collapsed;
        if (isDuplicate && SourceProjectComboBox.SelectedItem is null)
            SourceProjectComboBox.SelectedItem = SourceProjects.FirstOrDefault(project => project.Id == _context.Workspace.ActiveProjectId)
                ?? SourceProjects.FirstOrDefault();

        SelectedMethodText.Text = method switch
        {
            NewProjectStartMethod.Blank => "새 프로젝트를 빈 상태로 만든 뒤 교과목·교수·강의실을 입력합니다.",
            NewProjectStartMethod.Duplicate => "원본 프로젝트의 입력 데이터와 프로젝트별 규칙을 새 프로젝트로 복사합니다.",
            NewProjectStartMethod.Excel => "빈 프로젝트를 만든 뒤 Excel 파일의 데이터를 그 프로젝트에 가져옵니다.",
            _ => string.Empty,
        };
    }

    private void NextNewProjectButton_Click(object sender, RoutedEventArgs e)
    {
        var sourceProjectId = (SourceProjectComboBox.SelectedItem as ProjectRecord)?.Id;
        if (_selectedMethod == NewProjectStartMethod.Duplicate && string.IsNullOrWhiteSpace(sourceProjectId))
        {
            SelectedMethodText.Text = "복제할 원본 프로젝트를 선택하세요.";
            return;
        }

        NavigationService.Instance.Navigate(
            AppRoute.NewProjectSetup,
            new NewProjectSetupRequest(_selectedMethod, sourceProjectId));
    }
}
