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
    private readonly Dictionary<Button, string> _expandedContent = new();
    private readonly List<Button> _navigationButtons = new();

    public AppSidebar()
    {
        InitializeComponent();
        ProjectContextText.Text = SchoolOnboardingSettings.SchoolName;
        RegisterNavigationButtons();
        VisualStateManager.GoToState(this, "Expanded", false);
        SetSelectedRoute(AppRoute.ProjectList);
    }

    public event EventHandler<string>? NavigationRequested;
    public bool IsCompact { get; private set; }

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

        foreach ((Button button, string text) in _expandedContent)
        {
            button.Content = IsCompact && text.Length > 0 ? text[..1] : text;
            button.HorizontalContentAlignment = IsCompact
                ? HorizontalAlignment.Center
                : HorizontalAlignment.Left;
            button.Padding = IsCompact ? new Thickness(0) : new Thickness(28, 9, 20, 9);
        }

        UpdateCompactPresentation();
    }

    public void SetSelectedRoute(string? routeKey)
    {
        string? selectedKey = routeKey == AppRoute.NewProjectSetup ? AppRoute.NewProjectMethod : routeKey;
        Brush selectedBackground = (Brush)Application.Current.Resources["AccentLimeSoftBrush"];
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
            _expandedContent.Add(button, button.Content?.ToString() ?? string.Empty);
    }

    private void UpdateCompactPresentation()
    {
        Visibility descriptionVisibility = IsCompact ? Visibility.Collapsed : Visibility.Visible;
        BrandPanel.Visibility = Visibility.Visible;
        BrandText.Visibility = descriptionVisibility;
        ProductText.Visibility = descriptionVisibility;
        ProjectContextText.Visibility = descriptionVisibility;
        ProjectSectionText.Visibility = descriptionVisibility;
        TimetableSectionText.Visibility = !IsCompact && TimetableNavigationSection.Visibility == Visibility.Visible
            ? Visibility.Visible
            : Visibility.Collapsed;
        DataSectionText.Visibility = !IsCompact && DataNavigationSection.Visibility == Visibility.Visible
            ? Visibility.Visible
            : Visibility.Collapsed;
        SettingsSectionText.Visibility = descriptionVisibility;
        SupportSectionText.Visibility = descriptionVisibility;
    }
}
