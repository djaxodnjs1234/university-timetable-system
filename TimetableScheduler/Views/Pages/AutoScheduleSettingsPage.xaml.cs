using System;
using System.Linq;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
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
        ManualCrossGradeComboBox.ItemsSource = _context.Input.GradeOptions;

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
        ManualCrossCourseListView.SelectionChanged += ManualCrossCourseListView_SelectionChanged;
        ManualCrossGroupListView.SelectionChanged += ManualCrossGroupListView_SelectionChanged;
        ConsiderRetakeStudentsCheckBox.Checked += Settings_CheckChanged;
        ConsiderRetakeStudentsCheckBox.Unchecked += Settings_CheckChanged;
        UseSc01Toggle.Toggled += Settings_CheckChanged;
        UseSc02Toggle.Toggled += Settings_CheckChanged;
        UseSc03Toggle.Toggled += Settings_CheckChanged;
        UseSc04Toggle.Toggled += Settings_CheckChanged;
    }

    protected override void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        _context.RefreshWorkspace();
        _context.Input.UseProjectWorkspace();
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
            UseSc01Toggle.IsOn = input.UseSc01;
            UseSc02Toggle.IsOn = input.UseSc02;
            UseSc03Toggle.IsOn = input.UseSc03;
            UseSc04Toggle.IsOn = input.UseSc04;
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
        input.UseSc01 = UseSc01Toggle.IsOn;
        input.UseSc02 = UseSc02Toggle.IsOn;
        input.UseSc03 = UseSc03Toggle.IsOn;
        input.UseSc04 = UseSc04Toggle.IsOn;
    }

    private void UpdateSummary(IReadOnlyList<ReadinessIssueDisplayRow> issues)
    {
        var workspace = _context.Workspace;
        var blockingIssues = issues.Count(issue => issue.BlocksSave);
        InputSummaryText.Text =
            $"교과목 {workspace.Courses.Count}개 · 교수 {workspace.Professors.Count(professor => professor.IsActive)}명 · 강의실 {workspace.Rooms.Count}개\n" +
            $"후보 {Math.Max(1, _context.Input.TotalSolutions)}개 · 제한 {_context.Input.TimeLimitSec}초 · 수동 교차 과목 {workspace.CrossGroups.Count}개\n" +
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

    private void RebuildManualCrossSection(
        bool resetCourseSelection = false,
        bool resetGroupSelection = false,
        IReadOnlyList<string>? selectedCourseIds = null)
    {
        _isUpdatingManualCrossControls = true;
        try
        {
            if (ManualCrossGradeComboBox.SelectedItem is not AcademicLevel)
                ManualCrossGradeComboBox.SelectedItem = _context.Input.GradeOptions.FirstOrDefault();

            var grade = SelectedManualCrossGrade();
            var previousCourseIds = resetCourseSelection
                ? Array.Empty<string>()
                : selectedCourseIds
                    ?? ManualCrossCourseListView.SelectedItems
                        .OfType<ManualCrossCourseListItem>()
                        .Select(item => item.BaseId)
                        .ToArray();
            var checkedCrossGroupIds = resetGroupSelection
                ? new HashSet<string>(StringComparer.Ordinal)
                : ManualCrossGroupListView.SelectedItems
                    .OfType<ManualCrossGroupOption>()
                    .Select(option => option.Id)
                    .ToHashSet(StringComparer.Ordinal);

            var allOptions = _manualCrossManager.GetCourseOptions(grade);
            var availableBaseIds = _manualCrossManager.GetFirstCourseOptions(grade)
                .Select(option => option.BaseId)
                .ToHashSet(StringComparer.Ordinal);
            var retainedCourseIds = RetainEligibleManualCrossCourseIds(
                previousCourseIds, allOptions, availableBaseIds);
            var courseItems = allOptions
                .Select(option => BuildManualCrossCourseListItem(option, retainedCourseIds, availableBaseIds))
                .ToList();
            ManualCrossCourseListView.SelectedItems.Clear();
            ManualCrossCourseListView.ItemsSource = courseItems;
            foreach (var item in courseItems.Where(item => retainedCourseIds.Contains(item.BaseId, StringComparer.Ordinal)))
                ManualCrossCourseListView.SelectedItems.Add(item);

            var registered = _manualCrossManager.GetRegisteredCrossGroups();
            ManualCrossGroupListView.SelectedItems.Clear();
            ManualCrossGroupListView.ItemsSource = registered;
            foreach (var option in registered.Where(option => checkedCrossGroupIds.Contains(option.Id)))
                ManualCrossGroupListView.SelectedItems.Add(option);
        }
        finally
        {
            _isUpdatingManualCrossControls = false;
        }

        UpdateManualCrossActionState();
    }

    private IReadOnlyList<string> RetainEligibleManualCrossCourseIds(
        IEnumerable<string> requestedCourseIds,
        IReadOnlyList<ManualCrossCourseOption> allOptions,
        IReadOnlySet<string> availableBaseIds)
    {
        var retained = new List<string>(2);
        foreach (var courseId in requestedCourseIds.Distinct(StringComparer.Ordinal))
        {
            if (!allOptions.Any(option => string.Equals(option.BaseId, courseId, StringComparison.Ordinal)))
                continue;

            if (retained.Count == 0)
            {
                if (availableBaseIds.Contains(courseId))
                    retained.Add(courseId);
                continue;
            }

            if (retained.Count == 1 && _manualCrossManager.ValidatePair(retained[0], courseId).CanAdd)
                retained.Add(courseId);

            if (retained.Count == 2)
                break;
        }

        return retained;
    }

    private ManualCrossCourseListItem BuildManualCrossCourseListItem(
        ManualCrossCourseOption option,
        IReadOnlyList<string> selectedCourseIds,
        IReadOnlySet<string> availableBaseIds)
    {
        if (selectedCourseIds.Contains(option.BaseId, StringComparer.Ordinal))
            return new ManualCrossCourseListItem(option, true, "", true);

        if (selectedCourseIds.Count == 0)
        {
            return availableBaseIds.Contains(option.BaseId)
                ? new ManualCrossCourseListItem(option, true, "", false)
                : new ManualCrossCourseListItem(
                    option,
                    false,
                    "이미 등록되었거나 교차 과목 조건을 만족하지 않는 과목입니다.",
                    false);
        }

        if (selectedCourseIds.Count == 1)
        {
            var validation = _manualCrossManager.ValidatePair(selectedCourseIds[0], option.BaseId);
            return new ManualCrossCourseListItem(
                option,
                validation.CanAdd,
                validation.CanAdd ? "" : "선택한 과목과 교차 과목으로 묶을 수 없습니다.",
                false);
        }

        return new ManualCrossCourseListItem(option, false, "선택을 해제한 뒤 다른 과목을 선택하세요.", false);
    }

    private int SelectedManualCrossGrade() =>
        ManualCrossGradeComboBox.SelectedItem is AcademicLevel level
            ? level.Grade
            : _context.Input.GradeOptions.First().Grade;

    private void RefreshAfterManualCrossChange()
    {
        _context.RefreshInput();
        _context.InvalidateReadinessIssues();
        UpdateSummary(_context.GetReadinessIssues(force: true));
    }

    private void UpdateManualCrossActionState()
    {
        var selectedCourseIds = SelectedEnabledManualCrossCourseIds();
        var validation = _manualCrossManager.ValidatePair(
            selectedCourseIds.ElementAtOrDefault(0),
            selectedCourseIds.ElementAtOrDefault(1));

        AddManualCrossButton.IsEnabled = validation.CanAdd;
        ToolTipService.SetToolTip(
            AddManualCrossButton,
            validation.CanAdd ? "선택한 두 과목을 수동 교차 과목으로 등록합니다." : validation.Message);

        var canDelete = ManualCrossGroupListView.SelectedItems.Count > 0;
        DeleteManualCrossButton.IsEnabled = canDelete;
        ToolTipService.SetToolTip(
            DeleteManualCrossButton,
            canDelete ? "선택한 교차 과목을 삭제합니다." : "삭제할 교차 과목을 선택하세요.");
    }

    private void ManualCrossGradeComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_isUpdatingManualCrossControls)
            return;

        ManualCrossStatusText.Text = "";
        RebuildManualCrossSection(resetCourseSelection: true);
    }

    private void ManualCrossCourseListView_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_isUpdatingManualCrossControls)
            return;

        ManualCrossStatusText.Text = "";
        var selectedCourseIds = ManualCrossCourseListView.SelectedItems
            .OfType<ManualCrossCourseListItem>()
            .Where(item => item.IsEnabled)
            .Select(item => item.BaseId)
            .Distinct(StringComparer.Ordinal)
            .Take(2)
            .ToArray();
        RebuildManualCrossSection(selectedCourseIds: selectedCourseIds);
    }

    private void ManualCrossGroupListView_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!_isUpdatingManualCrossControls)
            UpdateManualCrossActionState();
    }

    private void AddManualCrossButton_Click(object sender, RoutedEventArgs e)
    {
        var selectedCourseIds = SelectedEnabledManualCrossCourseIds();
        var result = _manualCrossManager.TryAddCross(
            selectedCourseIds.ElementAtOrDefault(0),
            selectedCourseIds.ElementAtOrDefault(1));
        ManualCrossStatusText.Text = result.Message;
        if (!result.Success)
        {
            UpdateManualCrossActionState();
            return;
        }

        RebuildManualCrossSection(resetCourseSelection: true, resetGroupSelection: true);
        RefreshAfterManualCrossChange();
    }

    private string[] SelectedEnabledManualCrossCourseIds() => ManualCrossCourseListView.SelectedItems
            .OfType<ManualCrossCourseListItem>()
            .Where(item => item.IsEnabled)
            .Select(item => item.BaseId)
            .Distinct(StringComparer.Ordinal)
            .Take(2)
            .ToArray();

    private async void DeleteManualCrossButton_Click(object sender, RoutedEventArgs e)
    {
        var selected = ManualCrossGroupListView.SelectedItems.OfType<ManualCrossGroupOption>().ToList();
        if (selected.Count == 0)
        {
            ManualCrossStatusText.Text = "삭제할 교차 과목을 선택하세요.";
            UpdateManualCrossActionState();
            return;
        }

        var dialog = new ContentDialog
        {
            XamlRoot = XamlRoot,
            Title = "교차 과목 삭제",
            Content = $"선택한 교차 과목 {selected.Count}개를 삭제할까요?",
            PrimaryButtonText = "삭제",
            CloseButtonText = "취소",
            DefaultButton = ContentDialogButton.Close,
        };
        if (await dialog.ShowAsync() != ContentDialogResult.Primary)
            return;

        var deleted = selected.Count(group => _manualCrossManager.DeleteCrossGroup(group.Id));
        ManualCrossStatusText.Text = deleted > 0
            ? $"교차 과목 {deleted}개를 삭제했습니다."
            : "삭제할 교차 과목을 찾을 수 없습니다.";
        RebuildManualCrossSection(resetCourseSelection: true);
        if (deleted > 0)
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

    private sealed record ManualCrossCourseListItem(
        ManualCrossCourseOption Course,
        bool IsEnabled,
        string DisabledReason,
        bool IsSelected)
    {
        public string BaseId => Course.BaseId;
        public string CourseName => Course.Name;
        public string BlockDisplay => Course.BlockStructure;
        public double Opacity => 1;
        public Windows.UI.Text.FontWeight FontWeight => IsSelected ? FontWeights.SemiBold : FontWeights.Normal;
        public Brush CheckboxBackgroundBrush => IsSelected
            ? ResourceBrush("ManualCrossSelectedBrush")
            : IsEnabled ? ResourceBrush("ManualCrossCheckboxBrush") : ResourceBrush("ManualCrossDisabledBrush");
        public Brush CheckboxBorderBrush => IsSelected
            ? ResourceBrush("AccentLimeBrush")
            : IsEnabled ? ResourceBrush("BorderSubtleBrush") : ResourceBrush("ManualCrossDisabledBorderBrush");
        public Brush ForegroundBrush => IsEnabled ? ResourceBrush("InkBrush") : ResourceBrush("InkMutedBrush");
        public Visibility CheckmarkVisibility => IsSelected ? Visibility.Visible : Visibility.Collapsed;

        private static Brush ResourceBrush(string key) =>
            Application.Current.Resources[key] as Brush
            ?? throw new InvalidOperationException($"Missing required brush resource: {key}");
    }
}
