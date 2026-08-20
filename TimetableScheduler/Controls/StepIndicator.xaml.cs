using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace TimetableScheduler.Controls;

public sealed partial class StepIndicator : UserControl
{
    public static readonly DependencyProperty CurrentStepProperty = DependencyProperty.Register(
        nameof(CurrentStep), typeof(int), typeof(StepIndicator), new PropertyMetadata(1, OnCurrentStepChanged));

    public int CurrentStep
    {
        get => (int)GetValue(CurrentStepProperty);
        set => SetValue(CurrentStepProperty, value);
    }

    public StepIndicator()
    {
        InitializeComponent();
        SizeChanged += (_, args) => ApplyWidth(args.NewSize.Width);
        ApplyCurrentStep();
    }

    private static void OnCurrentStepChanged(DependencyObject sender, DependencyPropertyChangedEventArgs args) =>
        ((StepIndicator)sender).ApplyCurrentStep();

    private void ApplyWidth(double width)
    {
        var compact = width < 760;
        StepLabels.Visibility = compact ? Visibility.Collapsed : Visibility.Visible;
        CompactStepText.Visibility = compact ? Visibility.Visible : Visibility.Collapsed;
    }

    public void SetAvailableWidth(double width) => ApplyWidth(width);

    private void ApplyCurrentStep()
    {
        if (Step1Badge is null) return;
        var badges = new[] { Step1Badge, Step2Badge, Step3Badge, Step4Badge };
        var texts = new[] { Step1Text, Step2Text, Step3Text, Step4Text };
        var labels = new[] { "정보 입력", "자동 편성", "검토·수정", "저장·내보내기" };
        var current = Math.Clamp(CurrentStep, 1, 4);
        var activeBackground = (Brush)Application.Current.Resources["AccentLimeBrush"];
        var completeBackground = (Brush)Application.Current.Resources["AccentLimeSoftBrush"];
        var inactiveBackground = (Brush)Application.Current.Resources["SurfaceSubtleBrush"];
        var ink = (Brush)Application.Current.Resources["InkBrush"];
        var muted = (Brush)Application.Current.Resources["InkSecondaryBrush"];

        for (var index = 0; index < badges.Length; index++)
        {
            badges[index].Background = index + 1 == current ? activeBackground : index + 1 < current ? completeBackground : inactiveBackground;
            texts[index].Foreground = index + 1 <= current ? ink : muted;
            texts[index].FontWeight = index + 1 == current ? Microsoft.UI.Text.FontWeights.SemiBold : Microsoft.UI.Text.FontWeights.Normal;
        }

        CompactStepText.Text = $"{current}/4  {labels[current - 1]}";
        AutomationProperties.SetName(this, $"진행 단계 {current}/4, {labels[current - 1]}");
    }
}
