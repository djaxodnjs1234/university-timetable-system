using System;
using System.Linq;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using TimetableScheduler.Navigation;
using TimetableScheduler.Services;

namespace TimetableScheduler.Views.Pages;

public sealed partial class AutoScheduleSettingsPage : Page
{
    private readonly SchedulerAppContext _context;

    public AutoScheduleSettingsPage()
    {
        InitializeComponent();
        _context = App.GetRequiredService<SchedulerAppContext>();
        InitializeOptions();
        WireButtons();
        RefreshSettings();
    }

    private void InitializeOptions()
    {
        FillCombo(CandidateCountComboBox, new[] { "3개", "5개", "10개" });
        FillCombo(TimeLimitComboBox, new[] { "1분", "2분", "5분", "10분" });
        BaseTimetableComboBox.Items.Clear();
        BaseTimetableComboBox.Items.Add(new ComboBoxItem { Content = "새 시간표" });
        foreach (var record in _context.Workspace.SavedTimetables)
            BaseTimetableComboBox.Items.Add(new ComboBoxItem { Content = record.Name });
        BaseTimetableComboBox.SelectedIndex = 0;
    }

    private static void FillCombo(ComboBox comboBox, IEnumerable<string> values)
    {
        comboBox.Items.Clear();
        foreach (var value in values)
            comboBox.Items.Add(new ComboBoxItem { Content = value });
        comboBox.SelectedIndex = 0;
    }

    private void WireButtons()
    {
        StartAutoScheduleButton.Click += StartAutoScheduleButton_Click;
        RecheckSchedulingDataButton.Click += RecheckSchedulingDataButton_Click;
        CancelAutoScheduleSettingsButton.Click += CancelAutoScheduleSettingsButton_Click;
        RestoreAutoScheduleDefaultsButton.Click += RestoreAutoScheduleDefaultsButton_Click;
    }

    private void RefreshSettings()
    {
        SelectCombo(CandidateCountComboBox, $"{_context.Input.TotalSolutions}개");
        SelectCombo(TimeLimitComboBox, $"{Math.Max(1, _context.Input.TimeLimitSec / 60)}분");
        MaxStoredSolutionsNumberBox.Value = _context.Input.TotalSolutions;
    }

    private static void SelectCombo(ComboBox comboBox, string content)
    {
        for (var index = 0; index < comboBox.Items.Count; index++)
        {
            if ((comboBox.Items[index] as ComboBoxItem)?.Content?.ToString() == content)
            {
                comboBox.SelectedIndex = index;
                return;
            }
        }
    }

    private void ApplySettings()
    {
        _context.Input.TotalSolutions = ParseNumber(CandidateCountComboBox, 3);
        _context.Input.TimeLimitSec = ParseNumber(TimeLimitComboBox, 2) * 60;
    }

    private static int ParseNumber(ComboBox comboBox, int fallback)
    {
        var text = (comboBox.SelectedItem as ComboBoxItem)?.Content?.ToString() ?? "";
        var digits = new string(text.Where(char.IsDigit).ToArray());
        return int.TryParse(digits, out var value) ? value : fallback;
    }

    private void StartAutoScheduleButton_Click(object sender, RoutedEventArgs args)
    {
        ApplySettings();
        var blockingIssues = SchedulerDisplayText.BuildReadinessIssues(_context).Where(issue => issue.BlocksSave).ToList();
        if (blockingIssues.Count > 0)
        {
            NavigationService.Instance.Navigate(AppRoute.ReadinessIssues);
            return;
        }

        NavigationService.Instance.Navigate(AppRoute.AutoScheduleProgress);
    }

    private void RecheckSchedulingDataButton_Click(object sender, RoutedEventArgs args) => NavigationService.Instance.Navigate(AppRoute.ProjectReadiness);
    private void CancelAutoScheduleSettingsButton_Click(object sender, RoutedEventArgs args) => NavigationService.Instance.Navigate(AppRoute.ProjectReadiness);

    private void RestoreAutoScheduleDefaultsButton_Click(object sender, RoutedEventArgs args)
    {
        _context.Input.TotalSolutions = 3;
        _context.Input.TimeLimitSec = 120;
        RefreshSettings();
    }

    protected override void OnNavigatedTo(NavigationEventArgs args)
    {
        base.OnNavigatedTo(args);
        InitializeOptions();
        RefreshSettings();
    }
}
