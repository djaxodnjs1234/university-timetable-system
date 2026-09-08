using System;
using System.Linq;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using TimetableScheduler.Domain;
using TimetableScheduler.Navigation;
using TimetableScheduler.Services;
using TimetableScheduler.ViewModel;
using TimetableScheduler.ViewModel.Pages;

namespace TimetableScheduler.Views.Pages;

public sealed partial class AutoScheduleSettingsPage : Page
{
    private readonly SchedulerAppContext _context = App.GetRequiredService<SchedulerAppContext>();
    private readonly ManualCrossManager _manualCrossManager;
    private bool _isUpdatingControls;
    private bool _isUpdatingManualCrossControls;

    public AutoScheduleSettingsPage()
    {
        _manualCrossManager = new ManualCrossManager(_context.Workspace);
        InitializeComponent();
        SizeChanged += (_, args) => ApplyResponsiveLayout(args.NewSize.Width);
        NavigationIntent.Attach(this);
        LunchPolicyComboBox.ItemsSource = _context.Input.LunchPolicyOptions;
        ManualCrossGradeComboBox.ItemsSource = AcademicLevels.All;

        StartAutoScheduleButton.Click += StartAutoScheduleButton_Click;
        AddManualCrossButton.Click += AddManualCrossButton_Click;
        DeleteManualCrossButton.Click += DeleteManualCrossButton_Click;
        CandidateCountNumberBox.ValueChanged += Settings_ValueChanged;
        TimeLimitSecondsNumberBox.ValueChanged += Settings_ValueChanged;
        DiversityLevelNumberBox.ValueChanged += Settings_ValueChanged;
        RandomSeedNumberBox.ValueChanged += Settings_ValueChanged;
        RetentionRateNumberBox.ValueChanged += Settings_ValueChanged;
        PreferenceWeightNumberBox.ValueChanged += Settings_ValueChanged;
        LunchPolicyComboBox.SelectionChanged += Settings_SelectionChanged;
        ManualCrossGradeComboBox.SelectionChanged += ManualCrossGradeComboBox_SelectionChanged;
        ManualCrossFirstCourseListView.SelectionChanged += ManualCrossFirstCourseListView_SelectionChanged;
        ManualCrossSecondCourseListView.SelectionChanged += ManualCrossSecondCourseListView_SelectionChanged;
        ManualCrossGroupListView.SelectionChanged += ManualCrossGroupListView_SelectionChanged;
        ConsiderRetakeStudentsCheckBox.Checked += Settings_CheckChanged;
        ConsiderRetakeStudentsCheckBox.Unchecked += Settings_CheckChanged;
        UseSc01CheckBox.Checked += Settings_CheckChanged;
        UseSc01CheckBox.Unchecked += Settings_CheckChanged;
        UseSc02CheckBox.Checked += Settings_CheckChanged;
        UseSc02CheckBox.Unchecked += Settings_CheckChanged;
        UseSc03CheckBox.Checked += Settings_CheckChanged;
        UseSc03CheckBox.Unchecked += Settings_CheckChanged;
        UseSc04CheckBox.Checked += Settings_CheckChanged;
        UseSc04CheckBox.Unchecked += Settings_CheckChanged;
    }

    protected override void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        _context.RefreshWorkspace();
        _context.RefreshInput();
        LoadControlsFromInput();
        RebuildManualCrossSection(resetCourseSelection: true);
        UpdateSummary(_context.GetReadinessIssues());
    }

    private void LoadControlsFromInput()
    {
        _isUpdatingControls = true;
        try
        {
            var input = _context.Input;
            CandidateCountNumberBox.Value = Math.Max(1, input.TotalSolutions);
            TimeLimitSecondsNumberBox.Value = Math.Max(1, input.TimeLimitSec);
            DiversityLevelNumberBox.Value = Math.Clamp(input.DiversityLevel, 1, 3);
            RandomSeedNumberBox.Value = input.RandomSeed;
            RetentionRateNumberBox.Value = Math.Clamp(input.ExistingTimetableRetentionRate, 0, 100);
            PreferenceWeightNumberBox.Value = Math.Max(0, input.PreferenceWeight);
            LunchPolicyComboBox.SelectedItem = input.SelectedLunchPolicy;
            ConsiderRetakeStudentsCheckBox.IsChecked = input.ConsiderRetakeStudents;
            UseSc01CheckBox.IsChecked = input.UseSc01;
            UseSc02CheckBox.IsChecked = input.UseSc02;
            UseSc03CheckBox.IsChecked = input.UseSc03;
            UseSc04CheckBox.IsChecked = input.UseSc04;
        }
        finally
        {
            _isUpdatingControls = false;
        }
    }

    private void SyncInputsFromControls()
    {
        var input = _context.Input;
        input.TotalSolutions = ReadPositiveInt(CandidateCountNumberBox.Value, input.TotalSolutions);
        input.TimeLimitSec = ReadPositiveInt(TimeLimitSecondsNumberBox.Value, input.TimeLimitSec);
        input.DiversityLevel = Math.Clamp(ReadInt(DiversityLevelNumberBox.Value, input.DiversityLevel), 1, 3);
        input.RandomSeed = ReadInt(RandomSeedNumberBox.Value, input.RandomSeed);
        input.ExistingTimetableRetentionRate = Math.Clamp(ReadDouble(RetentionRateNumberBox.Value, input.ExistingTimetableRetentionRate), 0, 100);
        input.PreferenceWeight = Math.Max(0, ReadDouble(PreferenceWeightNumberBox.Value, input.PreferenceWeight));
        if (LunchPolicyComboBox.SelectedItem is LunchPolicyOption lunchPolicy)
            input.SelectedLunchPolicy = lunchPolicy;
        input.ConsiderRetakeStudents = ConsiderRetakeStudentsCheckBox.IsChecked == true;
        input.UseSc01 = UseSc01CheckBox.IsChecked == true;
        input.UseSc02 = UseSc02CheckBox.IsChecked == true;
        input.UseSc03 = UseSc03CheckBox.IsChecked == true;
        input.UseSc04 = UseSc04CheckBox.IsChecked == true;
    }

    private void UpdateSummary(IReadOnlyList<ReadinessIssueDisplayRow> issues)
    {
        var workspace = _context.Workspace;
        var blockingIssues = issues.Count(issue => issue.BlocksSave);
        InputSummaryText.Text =
            $"교과목 {workspace.Courses.Count}개 · 교수 {workspace.Professors.Count}명 · 강의실 {workspace.Rooms.Count}개\n" +
            $"후보 {Math.Max(1, _context.Input.TotalSolutions)}개 · 제한 {_context.Input.TimeLimitSec}초 · 수동 Cross {workspace.CrossGroups.Count}개\n" +
            $"점심시간: {_context.Input.SelectedLunchPolicy?.Display ?? "미선택"}";
        InputStatusBadge.Value = blockingIssues == 0 ? "생성 가능" : "입력 확인 필요";
        InputStatusBadge.Variant = blockingIssues == 0 ? "Success" : "Warning";
        InputIssueSummaryText.Text = blockingIssues == 0
            ? "생성을 차단하는 입력 오류가 없습니다."
            : $"생성을 차단하는 오류 {blockingIssues}건을 준비 오류 화면에서 확인하세요.";
        StartAutoScheduleButton.IsEnabled = blockingIssues == 0;
        ToolTipService.SetToolTip(StartAutoScheduleButton, blockingIssues == 0
            ? "현재 설정으로 후보 생성을 시작합니다."
            : "준비 오류를 해결한 뒤 자동 편성을 시작할 수 있습니다.");
    }

    private void StartAutoScheduleButton_Click(object sender, RoutedEventArgs e)
    {
        SyncInputsFromControls();
        _context.RefreshInput();
        var issues = _context.GetReadinessIssues(force: true);
        UpdateSummary(issues);
        if (issues.Any(issue => issue.BlocksSave))
        {
            NavigationService.Instance.Navigate(AppRoute.ReadinessIssues);
            return;
        }

        _context.BeginSchedulingRun();
        NavigationService.Instance.Navigate(AppRoute.AutoScheduleProgress);
    }

    private void RebuildManualCrossSection(bool resetCourseSelection = false, string? selectedCrossGroupId = null)
    {
        _isUpdatingManualCrossControls = true;
        try
        {
            if (ManualCrossGradeComboBox.SelectedItem is not AcademicLevel)
                ManualCrossGradeComboBox.SelectedItem = AcademicLevels.All.FirstOrDefault();

            var grade = SelectedManualCrossGrade();
            var previousFirstId = resetCourseSelection
                ? null
                : (ManualCrossFirstCourseListView.SelectedItem as ManualCrossCourseOption)?.BaseId;
            var previousSecondId = resetCourseSelection
                ? null
                : (ManualCrossSecondCourseListView.SelectedItem as ManualCrossCourseOption)?.BaseId;
            var previousCrossGroupId = selectedCrossGroupId
                ?? (ManualCrossGroupListView.SelectedItem as ManualCrossGroupOption)?.Id;

            var firstOptions = _manualCrossManager.GetFirstCourseOptions(grade);
            ManualCrossFirstCourseListView.ItemsSource = firstOptions;
            var firstSelection = firstOptions.FirstOrDefault(option =>
                string.Equals(option.BaseId, previousFirstId, StringComparison.Ordinal));
            ManualCrossFirstCourseListView.SelectedItem = firstSelection;

            var secondOptions = firstSelection is null
                ? Array.Empty<ManualCrossCourseOption>()
                : _manualCrossManager.GetSecondCourseOptions(grade, firstSelection.BaseId);
            ManualCrossSecondCourseListView.ItemsSource = secondOptions;
            ManualCrossSecondCourseListView.SelectedItem = secondOptions.FirstOrDefault(option =>
                string.Equals(option.BaseId, previousSecondId, StringComparison.Ordinal));

            var registered = _manualCrossManager.GetRegisteredCrossGroups();
            ManualCrossGroupListView.ItemsSource = registered;
            ManualCrossGroupListView.SelectedItem = registered.FirstOrDefault(option =>
                string.Equals(option.Id, previousCrossGroupId, StringComparison.Ordinal));
        }
        finally
        {
            _isUpdatingManualCrossControls = false;
        }

        UpdateManualCrossActionState();
    }

    private int SelectedManualCrossGrade() =>
        ManualCrossGradeComboBox.SelectedItem is AcademicLevel level
            ? level.Grade
            : AcademicLevels.All.First().Grade;

    private void RefreshAfterManualCrossChange()
    {
        _context.RefreshInput();
        _context.InvalidateReadinessIssues();
        UpdateSummary(_context.GetReadinessIssues(force: true));
    }

    private void UpdateManualCrossActionState()
    {
        var first = ManualCrossFirstCourseListView.SelectedItem as ManualCrossCourseOption;
        var second = ManualCrossSecondCourseListView.SelectedItem as ManualCrossCourseOption;
        var validation = _manualCrossManager.ValidatePair(first?.BaseId, second?.BaseId);

        AddManualCrossButton.IsEnabled = validation.CanAdd;
        ToolTipService.SetToolTip(
            AddManualCrossButton,
            validation.CanAdd ? "선택한 두 과목을 수동 Cross로 등록합니다." : validation.Message);

        var canDelete = ManualCrossGroupListView.SelectedItem is ManualCrossGroupOption;
        DeleteManualCrossButton.IsEnabled = canDelete;
        ToolTipService.SetToolTip(
            DeleteManualCrossButton,
            canDelete ? "선택한 Cross를 삭제합니다." : "삭제할 Cross를 선택하세요.");
    }

    private void ManualCrossGradeComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_isUpdatingManualCrossControls)
            return;

        ManualCrossStatusText.Text = "";
        RebuildManualCrossSection(resetCourseSelection: true);
    }

    private void ManualCrossFirstCourseListView_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_isUpdatingManualCrossControls)
            return;

        ManualCrossStatusText.Text = "";
        RebuildManualCrossSection();
    }

    private void ManualCrossSecondCourseListView_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!_isUpdatingManualCrossControls)
            UpdateManualCrossActionState();
    }

    private void ManualCrossGroupListView_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!_isUpdatingManualCrossControls)
            UpdateManualCrossActionState();
    }

    private void AddManualCrossButton_Click(object sender, RoutedEventArgs e)
    {
        var first = ManualCrossFirstCourseListView.SelectedItem as ManualCrossCourseOption;
        var second = ManualCrossSecondCourseListView.SelectedItem as ManualCrossCourseOption;
        var result = _manualCrossManager.TryAddCross(first?.BaseId, second?.BaseId);
        ManualCrossStatusText.Text = result.Message;
        if (!result.Success)
        {
            UpdateManualCrossActionState();
            return;
        }

        RebuildManualCrossSection(resetCourseSelection: true, selectedCrossGroupId: result.CrossGroup?.Id);
        RefreshAfterManualCrossChange();
    }

    private void DeleteManualCrossButton_Click(object sender, RoutedEventArgs e)
    {
        if (ManualCrossGroupListView.SelectedItem is not ManualCrossGroupOption selected)
        {
            ManualCrossStatusText.Text = "삭제할 Cross를 선택하세요.";
            UpdateManualCrossActionState();
            return;
        }

        var deleted = _manualCrossManager.DeleteCrossGroup(selected.Id);
        ManualCrossStatusText.Text = deleted
            ? "선택한 Cross를 삭제했습니다."
            : "삭제할 Cross를 찾을 수 없습니다.";
        RebuildManualCrossSection(resetCourseSelection: true);
        if (deleted)
            RefreshAfterManualCrossChange();
    }

    private void Settings_ValueChanged(NumberBox sender, NumberBoxValueChangedEventArgs args)
    {
        if (!_isUpdatingControls)
        {
            SyncInputsFromControls();
            UpdateSummary(_context.GetReadinessIssues());
        }
    }

    private void Settings_SelectionChanged(object sender, SelectionChangedEventArgs args)
    {
        if (!_isUpdatingControls)
        {
            SyncInputsFromControls();
            _context.InvalidateReadinessIssues();
            UpdateSummary(_context.GetReadinessIssues(force: true));
        }
    }

    private void Settings_CheckChanged(object sender, RoutedEventArgs e)
    {
        if (!_isUpdatingControls)
        {
            SyncInputsFromControls();
            UpdateSummary(_context.GetReadinessIssues());
        }
    }

    private static int ReadPositiveInt(double value, int fallback)
    {
        if (double.IsNaN(value) || double.IsInfinity(value))
            return Math.Max(1, fallback);

        return Math.Max(1, (int)Math.Round(value));
    }

    private void ApplyResponsiveLayout(double width)
    {
        SettingsStepIndicator.SetAvailableWidth(width);
        var narrow = width < 900;
        SettingsInspectorColumn.Width = narrow ? new GridLength(0) : new GridLength(2, GridUnitType.Star);
        Grid.SetRow(SettingsInspector, narrow ? 1 : 0);
        Grid.SetColumn(SettingsInspector, narrow ? 0 : 1);
        SettingsInspector.Margin = narrow ? new Thickness(0, 16, 0, 0) : new Thickness(0);
    }

    private static int ReadInt(double value, int fallback) =>
        double.IsNaN(value) || double.IsInfinity(value) ? fallback : (int)Math.Round(value);

    private static double ReadDouble(double value, double fallback) =>
        double.IsNaN(value) || double.IsInfinity(value) ? fallback : value;
}
