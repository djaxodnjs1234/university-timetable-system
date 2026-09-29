using System;
using System.Collections.Generic;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using TimetableScheduler.Navigation;
using TimetableScheduler.Services;

namespace TimetableScheduler.Controls;

public sealed partial class AppSidebar : UserControl
{
    private readonly Dictionary<Button, TextBlock> _navigationLabels = new();
    private readonly Dictionary<Button, Grid> _navigationRows = new();
    private readonly List<Button> _navigationButtons = new();
    private string? _selectedRouteKey;

    public AppSidebar()
    {
        InitializeComponent();
        RefreshSchoolIdentity();
        RegisterNavigationButtons();
        VisualStateManager.GoToState(this, "Expanded", false);
        ActualThemeChanged += (_, _) => SetSelectedRoute(_selectedRouteKey);
        SetSelectedRoute(AppRoute.ProjectList);
    }

    public event EventHandler<string>? NavigationRequested;
    public bool IsCompact { get; private set; }

    public void RefreshSchoolIdentity()
    {
        var schoolName = SchoolOnboardingSettings.SchoolName;
        var contactPersonName = SchoolOnboardingSettings.ContactPersonName;
        ProjectContextText.Text = string.IsNullOrWhiteSpace(schoolName)
            ? $"담당: {contactPersonName}"
            : $"학교: {schoolName}{Environment.NewLine}담당: {contactPersonName}";
        ProjectContextText.Visibility = string.IsNullOrWhiteSpace(schoolName)
            && string.IsNullOrWhiteSpace(contactPersonName)
            ? Visibility.Collapsed
            : Visibility.Visible;
    }

    public void SetProjectNavigationVisible(bool isVisible, bool showDataNavigation)
    {
        TimetableNavigationSection.Visibility = isVisible ? Visibility.Visible : Visibility.Collapsed;
        DataNavigationSection.Visibility = isVisible && showDataNavigation
            ? Visibility.Visible
            : Visibility.Collapsed;

        FrameworkElement[] projectNavigationElements =
        [
            TimetableListNavigationButton,
            ChangeHistoryNavigationButton,
            SemesterSettingsNavigationButton,
            BackupRestoreNavigationButton,
        ];

        foreach (FrameworkElement element in projectNavigationElements)
            element.Visibility = isVisible ? Visibility.Visible : Visibility.Collapsed;

        UpdateCompactPresentation();
    }

    public void TogglePane()
    {
        SetCompact(!IsCompact);
    }

    public void SetCompact(bool compact)
    {
        if (IsCompact == compact)
            return;

        IsCompact = compact;
        VisualStateManager.GoToState(this, IsCompact ? "Compact" : "Expanded", true);

        foreach ((Button button, TextBlock label) in _navigationLabels)
        {
            // Compact hides the label. The row grid also has to stop stretching, or its second
            // column keeps the width and the icon stays pinned to the left edge.
            label.Visibility = IsCompact ? Visibility.Collapsed : Visibility.Visible;
            button.HorizontalContentAlignment = IsCompact
                ? HorizontalAlignment.Center
                : HorizontalAlignment.Stretch;
            button.Padding = IsCompact ? new Thickness(0, 9, 0, 9) : new Thickness(12, 8, 12, 8);

            if (!_navigationRows.TryGetValue(button, out var row))
                continue;

            row.HorizontalAlignment = IsCompact ? HorizontalAlignment.Center : HorizontalAlignment.Stretch;
            row.ColumnSpacing = IsCompact ? 0 : 12;
        }

        BrandRow.HorizontalAlignment = IsCompact ? HorizontalAlignment.Center : HorizontalAlignment.Left;
        BrandRow.Spacing = IsCompact ? 0 : 12;
        BrandPanel.Padding = IsCompact
            ? new Thickness(0, 20, 0, 14)
            : new Thickness(20, 20, 16, 14);

        UpdateCompactPresentation();
    }

    public void SetSelectedRoute(string? routeKey)
    {
        _selectedRouteKey = routeKey;
        string? selectedKey = routeKey == AppRoute.NewProjectSetup ? AppRoute.NewProjectMethod : routeKey;
        Brush selectedBackground = ThemeBrushes.Get(this, "SelectionBrush");
        foreach (Button button in _navigationButtons)
        {
            bool isSelected = button.Tag as string == selectedKey;
            if (isSelected)
                button.Background = selectedBackground;
            else
                button.ClearValue(Control.BackgroundProperty);
        }
    }

    private void NavigationButton_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            if (sender is FrameworkElement { Tag: string routeKey }
                && AppRouteRegistry.TryGetByKey(routeKey, out _))
            {
                NavigationRequested?.Invoke(this, routeKey);
            }
        }
        catch (Exception ex)
        {
            App.ReportUnhandledException(ex, "사이드바 메뉴 이동 실패");
        }
    }

    private void RegisterNavigationButtons()
    {
        Button[] buttons =
        [
            ProjectListNavigationButton, TimetableListNavigationButton, CourseManagementNavigationButton, ProfessorManagementNavigationButton,
            RoomManagementNavigationButton, SchedulingRulesNavigationButton, ChangeHistoryNavigationButton,
            SemesterSettingsNavigationButton, BackupRestoreNavigationButton, AppSettingsNavigationButton, HelpNavigationButton
        ];

        _navigationButtons.AddRange(buttons);
        foreach (Button button in buttons)
        {
            // Each row is a Grid of [FontIcon, TextBlock]; keep both for compact mode.
            if (button.Content is Grid { Children: [_, TextBlock label] } row)
            {
                _navigationLabels.Add(button, label);
                _navigationRows.Add(button, row);
            }
        }
    }

    private void UpdateCompactPresentation()
    {
        Visibility descriptionVisibility = IsCompact ? Visibility.Collapsed : Visibility.Visible;
        BrandPanel.Visibility = Visibility.Visible;
        BrandText.Visibility = descriptionVisibility;
        ProjectContextText.Visibility = descriptionVisibility == Visibility.Visible
            && !string.IsNullOrWhiteSpace(ProjectContextText.Text)
                ? Visibility.Visible
                : Visibility.Collapsed;
        ProjectSectionText.Visibility = descriptionVisibility;
        TimetableSectionText.Visibility = !IsCompact && TimetableNavigationSection.Visibility == Visibility.Visible
            ? Visibility.Visible
            : Visibility.Collapsed;
        SettingsSectionText.Visibility = descriptionVisibility;
    }
}
