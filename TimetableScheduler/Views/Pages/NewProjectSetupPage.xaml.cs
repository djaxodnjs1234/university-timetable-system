using System.IO;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using TimetableScheduler.Data;
using TimetableScheduler.Navigation;
using TimetableScheduler.Services;
using TimetableScheduler.ViewModel;
using Windows.Storage.Pickers;
using WinRT.Interop;

namespace TimetableScheduler.Views.Pages;

public sealed partial class NewProjectSetupPage : Page
{
    private readonly SchedulerAppContext _context = App.GetRequiredService<SchedulerAppContext>();
    private NewProjectSetupRequest _request = new(NewProjectStartMethod.Blank);
    private bool _isCreating;
    private bool _isRendering;
    private bool _termInitialized;
    private bool _isApplyingProjectNameSuggestion;
    private bool _projectNameEditedByUser;
    private string? _excelPreviewPath;
    private XlsxLoadResult? _excelPreview;

    public NewProjectSetupPage()
    {
        InitializeComponent();
        NavigationIntent.Attach(this);
        AcademicYearNumberBox.ValueChanged += (_, _) => ApplyDefaultProjectName();
        SemesterComboBox.SelectionChanged += (_, _) => ApplyDefaultProjectName();
        ProjectNameTextBox.TextChanged += (_, _) =>
        {
            if (!_isApplyingProjectNameSuggestion)
                _projectNameEditedByUser = true;
        };
    }

    protected override void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        if (e.Parameter is NewProjectSetupRequest request)
        {
            _request = request;
            _projectNameEditedByUser = false;
        }
        var draft = _context.NewProjectDraft;
        if (draft is not null && draft.Request == _request)
        {
            RestoreDraft(draft);
        }
        else if (!_termInitialized)
        {
            AcademicYearNumberBox.Value = DateTime.Now.Year;
            SemesterComboBox.SelectedIndex = DateTime.Now.Month switch
            {
                >= 7 and <= 11 => 2,
                12 => 3,
                _ => 0
            };
            _termInitialized = true;
        }
        _context.RefreshWorkspace();
        if (draft is null || draft.Request != _request)
            ApplyDefaultProjectName();
        Render();
    }

    protected override void OnNavigatedFrom(NavigationEventArgs e)
    {
        if (!_isCreating)
            SaveDraft();

        base.OnNavigatedFrom(e);
    }

    private void ApplyDefaultProjectName()
    {
        if (_isApplyingProjectNameSuggestion || double.IsNaN(AcademicYearNumberBox.Value)
            || SemesterComboBox.SelectedItem is not ComboBoxItem semesterItem)
        {
            return;
        }

        var suggestedName = _context.Workspace.SuggestAvailableProjectName(
            $"{(int)AcademicYearNumberBox.Value}년 {semesterItem.Content} - 새 프로젝트");
        ApplySuggestedProjectName(suggestedName);
    }

    private void Render()
    {
        if (_isRendering)
            return;

        _isRendering = true;
        try
        {
            var isDuplicate = _request.Method == NewProjectStartMethod.Duplicate;
            var isExcel = _request.Method == NewProjectStartMethod.Excel;
            ReselectExcelFileButton.Visibility = Visibility.Collapsed;
            CloneScopePanel.Visibility = isDuplicate || isExcel ? Visibility.Visible : Visibility.Collapsed;
            NextSetupButton.Content = "프로젝트 만들기";
            NextSetupButton.IsEnabled = _request.Method switch
            {
                NewProjectStartMethod.Duplicate => !string.IsNullOrWhiteSpace(_request.SourceProjectId),
                NewProjectStartMethod.Excel => !string.IsNullOrWhiteSpace(_request.ExcelFilePath),
                _ => true
            };

            if (_request.Method == NewProjectStartMethod.Blank)
            {
                SelectedStartMethodText.Text = "빈 프로젝트를 만들고 해당 프로젝트의 시간표 목록으로 이동합니다.";
                SetupDataScopeText.Text = "교과목, 교수, 강의실, Cross 그룹, 재수강 조건은 모두 빈 상태에서 시작합니다.";
                SetupDataStatusBadge.Value = "빈 프로젝트";
                SetupDataStatusBadge.Variant = "Info";
                return;
            }

            if (_request.Method == NewProjectStartMethod.Excel)
            {
                if (string.IsNullOrWhiteSpace(_request.ExcelFilePath) || !File.Exists(_request.ExcelFilePath))
                {
                    SelectedStartMethodText.Text = "Excel 파일을 다시 선택하세요.";
                    SetupDataScopeText.Text = "선택한 Excel 파일을 찾을 수 없습니다.";
                    SetupDataStatusBadge.Value = "파일 선택 필요";
                    SetupDataStatusBadge.Variant = "Warning";
                    ReselectExcelFileButton.Visibility = Visibility.Visible;
                    NextSetupButton.IsEnabled = false;
                    return;
                }

                if (!TryLoadExcelPreview(_request.ExcelFilePath, out var preview, out var previewError))
                {
                    CloneScopePanel.Visibility = Visibility.Collapsed;
                    SelectedStartMethodText.Text = "선택한 Excel 파일을 읽을 수 없습니다.";
                    SetupDataScopeText.Text = previewError;
                    SetupDataStatusBadge.Value = "파일 확인 필요";
                    SetupDataStatusBadge.Variant = "Warning";
                    NextSetupButton.IsEnabled = false;
                    return;
                }

                var fileName = Path.GetFileName(_request.ExcelFilePath);
                SelectedStartMethodText.Text = $"‘{fileName}’ 파일을 새 프로젝트로 가져옵니다.";
                SetupDataScopeText.Text = "프로젝트를 만든 뒤 Excel 미리보기에서 내용을 확인하고 입력 데이터를 적용합니다.";
                SetupDataStatusBadge.Value = "Excel 파일 선택됨";
                SetupDataStatusBadge.Variant = "Success";
                ShowExcelImportScope(preview);
                return;
            }

            var sourceProject = _context.Workspace.LoadProjects()
                .FirstOrDefault(project => project.Id == _request.SourceProjectId);
            if (sourceProject is null)
            {
                SelectedStartMethodText.Text = "전체 프로젝트에서 복제할 원본 프로젝트를 선택하세요.";
                SetupDataScopeText.Text = "원본 프로젝트를 다시 선택한 뒤 복제를 진행하세요.";
                SetupDataStatusBadge.Value = "원본 선택 필요";
                SetupDataStatusBadge.Variant = "Warning";
                NextSetupButton.IsEnabled = false;
                return;
            }

            AppData source;
            try
            {
                source = _context.Workspace.LoadProjectSnapshot(sourceProject.Id);
            }
            catch (Exception ex)
            {
                SelectedStartMethodText.Text = "선택한 원본 프로젝트를 읽을 수 없습니다.";
                SetupDataScopeText.Text = ex.Message;
                SetupDataStatusBadge.Value = "원본 확인 필요";
                SetupDataStatusBadge.Variant = "Warning";
                NextSetupButton.IsEnabled = false;
                return;
            }

            var unavailableSlots = source.Professors.Sum(professor => professor.UnavailableSlots.Count);
            SelectedStartMethodText.Text = $"‘{sourceProject.Name}’의 입력 데이터, 저장된 시간표와 관련 이력을 복제합니다.";
            SetupDataScopeText.Text =
                $"교과목: {source.Courses.Count}개\n" +
                $"교수: {source.Professors.Count}명 (불가 시간 {unavailableSlots}개)\n" +
                $"강의실: {source.Rooms.Count}개\n" +
                $"Cross 그룹: {source.CrossGroups.Count}개\n" +
                $"재수강 시나리오: {source.RetakeScenarios.Count}개";
            SetupDataStatusBadge.Value = "원본 데이터 복제";
            SetupDataStatusBadge.Variant = "Success";
            CopyCoursesCheckBox.Content = $"교과목 ({source.Courses.Count})";
            CopyProfessorsCheckBox.Content = $"교수 ({source.Professors.Count})";
            CopyProfessorAvailabilityCheckBox.Content = $"교수 불가 시간 ({unavailableSlots})";
            CopyRoomsCheckBox.Content = $"강의실 ({source.Rooms.Count})";
            CopyRulesCheckBox.Content = "프로젝트별 시간·강의실 조건";
            CopyCrossRelationsCheckBox.Content = $"Cross 그룹 ({source.CrossGroups.Count})";
            CopyLunchPolicyCheckBox.Content = $"점심시간 정책 ({source.SchedulePolicy.LunchMode})";
            ShowAllCopyScopeItems();
        }
        finally
        {
            _isRendering = false;
        }
    }

    private bool TryLoadExcelPreview(string path, out XlsxLoadResult preview, out string error)
    {
        if (string.Equals(_excelPreviewPath, path, StringComparison.Ordinal) && _excelPreview is not null)
        {
            preview = _excelPreview;
            error = string.Empty;
            return true;
        }

        try
        {
            preview = XlsxLoader.Load(path);
            _excelPreviewPath = path;
            _excelPreview = preview;
            error = string.Empty;
            return true;
        }
        catch (Exception ex)
        {
            preview = null!;
            error = ex.Message;
            return false;
        }
    }

    private void ShowExcelImportScope(XlsxLoadResult preview)
    {
        CopyCoursesCheckBox.Content = $"교과목 ({preview.Courses.Count})";
        CopyProfessorsCheckBox.Content = $"교수 ({preview.Professors.Count})";
        CopyRoomsCheckBox.Content = $"강의실 ({preview.Rooms.Count})";
        CopyCoursesCheckBox.Visibility = Visibility.Visible;
        CopyProfessorsCheckBox.Visibility = Visibility.Visible;
        CopyRoomsCheckBox.Visibility = Visibility.Visible;
        CopyProfessorAvailabilityCheckBox.Visibility = Visibility.Collapsed;
        CopyRulesCheckBox.Visibility = Visibility.Collapsed;
        CopyCrossRelationsCheckBox.Visibility = Visibility.Collapsed;
        CopyLunchPolicyCheckBox.Visibility = Visibility.Collapsed;
    }

    private void ShowAllCopyScopeItems()
    {
        CopyCoursesCheckBox.Visibility = Visibility.Visible;
        CopyProfessorsCheckBox.Visibility = Visibility.Visible;
        CopyProfessorAvailabilityCheckBox.Visibility = Visibility.Visible;
        CopyRoomsCheckBox.Visibility = Visibility.Visible;
        CopyRulesCheckBox.Visibility = Visibility.Visible;
        CopyCrossRelationsCheckBox.Visibility = Visibility.Visible;
        CopyLunchPolicyCheckBox.Visibility = Visibility.Visible;
    }

    private void ApplySuggestedProjectName(string suggestedName)
    {
        if (!_projectNameEditedByUser || string.IsNullOrWhiteSpace(ProjectNameTextBox.Text))
        {
            _isApplyingProjectNameSuggestion = true;
            try
            {
                ProjectNameTextBox.Text = suggestedName;
            }
            finally
            {
                _isApplyingProjectNameSuggestion = false;
            }
        }
    }

    private void RestoreDraft(NewProjectSetupDraft draft)
    {
        _isApplyingProjectNameSuggestion = true;
        try
        {
            _projectNameEditedByUser = draft.ProjectNameEditedByUser;
            AcademicYearNumberBox.Value = draft.AcademicYear;
            SemesterComboBox.SelectedItem = SemesterComboBox.Items.OfType<ComboBoxItem>()
                .FirstOrDefault(item => string.Equals(
                    item.Content?.ToString(), draft.SemesterName, StringComparison.Ordinal));
            ProjectNameTextBox.Text = draft.ProjectName;
            _termInitialized = true;
        }
        finally
        {
            _isApplyingProjectNameSuggestion = false;
        }
    }

    private void SaveDraft()
    {
        var semesterName = (SemesterComboBox.SelectedItem as ComboBoxItem)?.Content?.ToString();
        if (double.IsNaN(AcademicYearNumberBox.Value) || string.IsNullOrWhiteSpace(semesterName))
            return;

        _context.SaveNewProjectDraft(new NewProjectSetupDraft(
            _request,
            ProjectNameTextBox.Text?.Trim() ?? string.Empty,
            (int)AcademicYearNumberBox.Value,
            semesterName,
            _projectNameEditedByUser));
    }

    private async void ReselectExcelFileButton_Click(object sender, RoutedEventArgs e)
    {
        var picker = new FileOpenPicker();
        picker.FileTypeFilter.Add(".xlsx");
        if (App.MainWindow is not null)
            InitializeWithWindow.Initialize(picker, WindowNative.GetWindowHandle(App.MainWindow));

        var file = await picker.PickSingleFileAsync();
        if (file is null)
            return;

        _request = _request with { ExcelFilePath = file.Path };
        _excelPreviewPath = null;
        _excelPreview = null;
        Render();
        SaveDraft();
    }

    private void NextSetupButton_Click(object sender, RoutedEventArgs e)
    {
        if (_isCreating)
            return;

        var projectName = ProjectNameTextBox.Text?.Trim();
        if (string.IsNullOrWhiteSpace(projectName))
        {
            SelectedStartMethodText.Text = "프로젝트명을 입력하세요.";
            return;
        }

        var sourceProjectId = _request.SourceProjectId;
        if (_request.Method == NewProjectStartMethod.Duplicate && string.IsNullOrWhiteSpace(sourceProjectId))
        {
            SelectedStartMethodText.Text = "복제할 원본 프로젝트를 선택하세요.";
            return;
        }

        var excelFilePath = _request.ExcelFilePath;
        ExcelImportPreview? excelImportPreview = null;
        if (_request.Method == NewProjectStartMethod.Excel
            && (string.IsNullOrWhiteSpace(excelFilePath) || !File.Exists(excelFilePath)))
        {
            SelectedStartMethodText.Text = "Excel 파일을 다시 선택하세요.";
            return;
        }
        if (_request.Method == NewProjectStartMethod.Excel)
        {
            excelImportPreview = _context.Workspace.PrepareExcelImport(excelFilePath!);
            if (!excelImportPreview.CanApply)
            {
                SelectedStartMethodText.Text = excelImportPreview.Issues.FirstOrDefault()?.Message
                    ?? "Excel 파일을 적용할 수 없습니다.";
                return;
            }
        }

        if (double.IsNaN(AcademicYearNumberBox.Value)
            || AcademicYearNumberBox.Value != Math.Truncate(AcademicYearNumberBox.Value)
            || AcademicYearNumberBox.Value is < 2000 or > 2100
            || SemesterComboBox.SelectedItem is not ComboBoxItem semesterItem)
        {
            SelectedStartMethodText.Text = "학년도와 학기를 확인하세요.";
            return;
        }

        var academicYear = (int)AcademicYearNumberBox.Value;
        var semesterName = semesterItem.Content?.ToString() ?? "미지정 학기";

        _isCreating = true;
        NextSetupButton.IsEnabled = false;
        try
        {
            switch (_request.Method)
            {
                case NewProjectStartMethod.Blank:
                    _context.StartBlankProject(projectName, academicYear, semesterName);
                    _context.ClearNewProjectDraft();
                    NavigationService.Instance.NavigateReplacingCurrent(AppRoute.SavedTimetable);
                    break;
                case NewProjectStartMethod.Duplicate:
                    _context.CloneProject(sourceProjectId!, projectName, academicYear, semesterName);
                    _context.ClearNewProjectDraft();
                    NavigationService.Instance.NavigateReplacingCurrent(AppRoute.SavedTimetable);
                    break;
                case NewProjectStartMethod.Excel:
                    var project = _context.StartProjectFromExcel(projectName, academicYear, semesterName);
                    try
                    {
                        _context.Workspace.ApplyExcelImport(excelImportPreview!);
                    }
                    catch
                    {
                        _context.DeleteProject(project.Id);
                        throw;
                    }
                    _context.RefreshInput();
                    _context.InvalidateReadinessIssues();
                    _context.ClearNewProjectDraft();
                    NavigationService.Instance.NavigateReplacingCurrent(AppRoute.SavedTimetable);
                    break;
            }
        }
        catch (Exception ex)
        {
            SelectedStartMethodText.Text = $"프로젝트를 만들지 못했습니다: {ex.Message}";
            NextSetupButton.IsEnabled = true;
        }
        finally
        {
            _isCreating = false;
        }
    }
}
