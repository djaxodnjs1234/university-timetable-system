using System;
using System.Linq;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using TimetableScheduler.Navigation;
using TimetableScheduler.Services;
using TimetableScheduler.ViewModel.Pages;

namespace TimetableScheduler.Views.Pages;

public sealed partial class AutoScheduleSettingsPage : Page
{
    private readonly SchedulerAppContext _context = App.GetRequiredService<SchedulerAppContext>();
    private bool _isUpdatingControls;

    public AutoScheduleSettingsPage()
    {
        InitializeComponent();
        SizeChanged += (_, args) => ApplyResponsiveLayout(args.NewSize.Width);
        NavigationIntent.Attach(this);
        LunchPolicyComboBox.ItemsSource = _context.Input.LunchPolicyOptions;

        StartAutoScheduleButton.Click += StartAutoScheduleButton_Click;
        RecheckSchedulingDataButton.Click += RecheckSchedulingDataButton_Click;
        CandidateCountNumberBox.ValueChanged += Settings_ValueChanged;
        TimeLimitSecondsNumberBox.ValueChanged += Settings_ValueChanged;
        DiversityLevelNumberBox.ValueChanged += Settings_ValueChanged;
        RandomSeedNumberBox.ValueChanged += Settings_ValueChanged;
        RetentionRateNumberBox.ValueChanged += Settings_ValueChanged;
        PreferenceWeightNumberBox.ValueChanged += Settings_ValueChanged;
        LunchPolicyComboBox.SelectionChanged += Settings_SelectionChanged;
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
        CourseCountMetric.Value = workspace.Courses.Count.ToString();
        ProfessorCountMetric.Value = workspace.Professors.Count.ToString();
        RoomCountMetric.Value = workspace.Rooms.Count.ToString();
        IssueCountMetric.Value = blockingIssues.ToString();

        InputSummaryText.Text =
            $"교과목 {workspace.Courses.Count}개 · 교수 {workspace.Professors.Count}명 · 강의실 {workspace.Rooms.Count}개\n" +
            $"후보 {Math.Max(1, _context.Input.TotalSolutions)}개 · 제한 {_context.Input.TimeLimitSec}초\n" +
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

    private void RecheckSchedulingDataButton_Click(object sender, RoutedEventArgs e)
    {
        SyncInputsFromControls();
        _context.RefreshWorkspace(force: true);
        _context.RefreshInput();
        UpdateSummary(_context.GetReadinessIssues(force: true));
    }

    private void Settings_ValueChanged(NumberBox sender, NumberBoxValueChangedEventArgs args)
    {
        if (!_isUpdatingControls)
            SyncInputsFromControls();
    }

    private void Settings_SelectionChanged(object sender, SelectionChangedEventArgs args)
    {
        if (!_isUpdatingControls)
            SyncInputsFromControls();
    }

    private void Settings_CheckChanged(object sender, RoutedEventArgs e)
    {
        if (!_isUpdatingControls)
            SyncInputsFromControls();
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
        SettingsMetricColumn3.Width = narrow ? new GridLength(0) : new GridLength(1, GridUnitType.Star);
        SettingsMetricColumn4.Width = narrow ? new GridLength(0) : new GridLength(1, GridUnitType.Star);
        Grid.SetRow(RoomCountMetric, narrow ? 1 : 0);
        Grid.SetColumn(RoomCountMetric, narrow ? 0 : 2);
        Grid.SetRow(IssueCountMetric, narrow ? 1 : 0);
        Grid.SetColumn(IssueCountMetric, narrow ? 1 : 3);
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
