using System;
using System.Collections.Generic;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using TimetableScheduler.Navigation;

namespace TimetableScheduler.Controls;

public sealed partial class AppSidebar : UserControl
{
    private readonly Dictionary<Button, string> _expandedContent = new();
    private readonly List<Button> _navigationButtons = new();
    private readonly List<FrameworkElement> _compactHiddenElements = new();

    public AppSidebar()
    {
        InitializeComponent();
        RegisterNavigationButtons();
        SetSelectedRoute(AppRoute.Home);
    }

    public event EventHandler<string>? NavigationRequested;
    public event EventHandler? PaneToggleRequested;
    public bool IsCompact { get; private set; }

    public void TogglePane()
    {
        IsCompact = !IsCompact;
        Width = IsCompact ? 72 : double.NaN;
        SidebarPaneToggleButton.Content = IsCompact ? "»" : "«";
        ToolTipService.SetToolTip(SidebarPaneToggleButton, IsCompact ? "사이드바 확장" : "사이드바 축소");

        foreach (FrameworkElement element in _compactHiddenElements)
            element.Visibility = IsCompact ? Visibility.Collapsed : Visibility.Visible;

        foreach ((Button button, string text) in _expandedContent)
            button.Content = IsCompact ? text[..1] : text;
    }

    public void SetSelectedRoute(string? routeKey)
    {
        string? selectedKey = routeKey == AppRoute.NewProjectSetup ? AppRoute.NewProjectMethod : routeKey;
        Brush selectedBackground = (Brush)Application.Current.Resources["AccentLimeSoftBrush"];
        foreach (Button button in _navigationButtons)
        {
            bool isSelected = button.Tag as string == selectedKey;
            button.Background = isSelected ? selectedBackground : null;
        }
    }

    private void NavigationButton_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { Tag: string routeKey })
            NavigationRequested?.Invoke(this, routeKey);
    }

    private void SidebarPaneToggleButton_Click(object sender, RoutedEventArgs e) => PaneToggleRequested?.Invoke(this, EventArgs.Empty);

    private void RegisterNavigationButtons()
    {
        Button[] buttons =
        [
            HomeNavigationButton, ProjectListNavigationButton, NewProjectNavigationButton, ProjectReadinessNavigationButton, ProjectInfoNavigationButton,
            CourseManagementNavigationButton, ProfessorManagementNavigationButton, RoomManagementNavigationButton, SchedulingRulesNavigationButton, ExcelImportNavigationButton, ReadinessIssuesNavigationButton,
            AutoScheduleSettingsNavigationButton, AutoScheduleProgressNavigationButton, AutoScheduleFailureNavigationButton, SolutionComparisonNavigationButton, SolutionPreviewNavigationButton,
            SavedTimetableNavigationButton, TimetableViewerNavigationButton, ManualEditNavigationButton, ValidationReportNavigationButton, ApprovalNavigationButton, ExportNavigationButton,
            SemesterSettingsNavigationButton, UserManagementNavigationButton, ChangeHistoryNavigationButton, BackupRestoreNavigationButton, AppSettingsNavigationButton, HelpNavigationButton,
            NoticeNavigationButton, KeyboardShortcutsNavigationButton
        ];

        _navigationButtons.AddRange(buttons);
        foreach (Button button in buttons)
            _expandedContent.Add(button, button.Content?.ToString() ?? string.Empty);

        _compactHiddenElements.AddRange(
        [
            BrandText, ProductText, ProjectContextText, HomeSectionText, ProjectSectionText, DataSectionText,
            ScheduleSectionText, TimetableSectionText, SettingsSectionText, SupportSectionText, SidebarUserText
        ]);
    }
}
