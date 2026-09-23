using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using TimetableScheduler.Services;
using TimetableScheduler.ViewModel;

namespace TimetableScheduler.Controls;

public sealed partial class StepIndicator : UserControl
{
    private bool _isHostVisible = true;

    public static readonly DependencyProperty CurrentStepProperty = DependencyProperty.Register(
        nameof(CurrentStep), typeof(int), typeof(StepIndicator), new PropertyMetadata(1, OnCurrentStepChanged));

    public static readonly DependencyProperty IsHeaderModeProperty = DependencyProperty.Register(
        nameof(IsHeaderMode), typeof(bool), typeof(StepIndicator), new PropertyMetadata(false, OnHeaderModeChanged));

    public static readonly DependencyProperty IsNavigationManagedProperty = DependencyProperty.Register(
        nameof(IsNavigationManaged), typeof(bool), typeof(StepIndicator), new PropertyMetadata(false));

    public int CurrentStep
    {
        get => (int)GetValue(CurrentStepProperty);
        set => SetValue(CurrentStepProperty, value);
    }

    public StepIndicator()
    {
        InitializeComponent();
        SizeChanged += (_, args) => ApplyWidth(args.NewSize.Width);
        Loaded += (_, _) => RefreshForCurrentRoute();
        Unloaded += (_, _) => NavigationService.Instance.Navigated -= NavigationService_Navigated;
        ActualThemeChanged += (_, _) => ApplyCurrentStep();
        ApplyCurrentStep();
    }

    public bool IsHeaderMode
    {
        get => (bool)GetValue(IsHeaderModeProperty);
        set => SetValue(IsHeaderModeProperty, value);
    }

    public bool IsNavigationManaged
    {
        get => (bool)GetValue(IsNavigationManagedProperty);
        set => SetValue(IsNavigationManagedProperty, value);
    }

    private void RefreshForCurrentRoute()
    {
        if (!IsNavigationManaged)
        {
            Visibility = Visibility.Collapsed;
            return;
        }

        NavigationService.Instance.Navigated -= NavigationService_Navigated;
        NavigationService.Instance.Navigated += NavigationService_Navigated;
        ApplyRouteStep();
    }

    private void NavigationService_Navigated(object? sender, EventArgs e) => ApplyRouteStep();

    private void ApplyRouteStep()
    {
        if (!IsNavigationManaged)
            return;

        if (!_isHostVisible)
        {
            Visibility = Visibility.Collapsed;
            return;
        }

        var context = App.GetRequiredService<SchedulerAppContext>();
        if (!context.IsTimetableCreationWorkflowActive)
        {
            Visibility = Visibility.Collapsed;
            return;
        }

        var step = WorkflowStepResolver.Resolve(NavigationService.Instance.CurrentRouteKey);
        Visibility = step.HasValue ? Visibility.Visible : Visibility.Collapsed;
        if (step.HasValue)
            CurrentStep = step.Value;
    }

    private static void OnCurrentStepChanged(DependencyObject sender, DependencyPropertyChangedEventArgs args) =>
        ((StepIndicator)sender).ApplyCurrentStep();

    private static void OnHeaderModeChanged(DependencyObject sender, DependencyPropertyChangedEventArgs args)
    {
        var indicator = (StepIndicator)sender;
        indicator.ApplyHeaderLayout();
        indicator.ApplyWidth(indicator.ActualWidth);
    }

    private void ApplyWidth(double width)
    {
        // The application title bar is the primary workflow indicator. It must
        // always retain all four explicit steps instead of falling back to the
        // page-local compact summary.
        var compact = !IsHeaderMode && width < 760;
        StepLabels.Visibility = compact ? Visibility.Collapsed : Visibility.Visible;
        CompactStepText.Visibility = compact ? Visibility.Visible : Visibility.Collapsed;
    }

    public void SetAvailableWidth(double width) => ApplyWidth(width);

    public void SetHostVisible(bool isVisible)
    {
        _isHostVisible = isVisible;
        ApplyRouteStep();
    }

    private void ApplyCurrentStep()
    {
        if (Step1Badge is null) return;
        var badges = new[] { Step1Badge, Step2Badge, Step3Badge, Step4Badge };
        var texts = new[] { Step1Text, Step2Text, Step3Text, Step4Text };
        var labelTexts = new[] { Step1Label, Step2Label, Step3Label, Step4Label };
        var labels = new[] { "정보 입력", "자동 편성", "검토·수정", "저장·내보내기" };
        var current = Math.Clamp(CurrentStep, 1, 4);
        var activeBackground = ThemeBrushes.Get(this, "AccentLimeSoftBrush");
        var inactiveBackground = ThemeBrushes.Get(this, "SurfaceSubtleBrush");
        var ink = ThemeBrushes.Get(this, "InkBrush");
        var muted = ThemeBrushes.Get(this, "InkSecondaryBrush");

        for (var index = 0; index < badges.Length; index++)
        {
            var isCurrent = index + 1 == current;
            badges[index].Background = isCurrent ? activeBackground : inactiveBackground;
            texts[index].Text = (index + 1).ToString();
            texts[index].Foreground = isCurrent ? ink : muted;
            texts[index].FontWeight = isCurrent ? Microsoft.UI.Text.FontWeights.SemiBold : Microsoft.UI.Text.FontWeights.Normal;
            badges[index].Padding = new Thickness(0);
            badges[index].Width = IsHeaderMode ? 24 : 28;
            badges[index].Height = IsHeaderMode ? 24 : 28;
            badges[index].CornerRadius = new CornerRadius(IsHeaderMode ? 12 : 14);
            texts[index].HorizontalAlignment = HorizontalAlignment.Center;
            texts[index].VerticalAlignment = VerticalAlignment.Center;
            labelTexts[index].Visibility = isCurrent ? Visibility.Visible : Visibility.Collapsed;
            labelTexts[index].Foreground = isCurrent ? ink : muted;
            labelTexts[index].FontWeight = isCurrent ? Microsoft.UI.Text.FontWeights.SemiBold : Microsoft.UI.Text.FontWeights.Normal;
        }

        CompactStepText.Text = $"{current}/4  {labels[current - 1]}";
        AutomationProperties.SetName(this, $"진행 단계 {current}/4, {labels[current - 1]}");
    }

    private void ApplyHeaderLayout()
    {
        if (StepContainer is null || !IsHeaderMode)
            return;

        StepContainer.Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent);
        StepContainer.BorderThickness = new Thickness(0);
        StepContainer.Padding = new Thickness(0);
        StepLabels.Spacing = 6;
        foreach (var badge in new[] { Step1Badge, Step2Badge, Step3Badge, Step4Badge })
        {
            badge.Padding = new Thickness(0);
        }
        foreach (var text in new[] { Step1Text, Step2Text, Step3Text, Step4Text })
            text.FontSize = 12;
    }
}
