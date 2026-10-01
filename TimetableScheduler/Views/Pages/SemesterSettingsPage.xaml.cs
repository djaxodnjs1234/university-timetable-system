using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Navigation;
using TimetableScheduler.Domain;
using TimetableScheduler.Navigation;
using TimetableScheduler.Services;
using TimetableScheduler.ViewModel.Pages;
using Windows.UI;

namespace TimetableScheduler.Views.Pages;

public sealed partial class SemesterSettingsPage : Page
{
    private readonly SchedulerAppContext _context = App.GetRequiredService<SchedulerAppContext>();
    private bool _isRendering;

    public SemesterSettingsPage()
    {
        InitializeComponent();
        NavigationIntent.Attach(this);
        LunchPolicyComboBox.ItemsSource = _context.Input.LunchPolicyOptions;
    }

    protected override void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        _context.RefreshWorkspace();
        _context.RefreshInput();
        Render();
    }

    private void Render()
    {
        _isRendering = true;
        var workspace = _context.Workspace;
        var appliedPolicy = _context.Input.LunchPolicyOptions
            .FirstOrDefault(option => option.Mode == workspace.SchedulePolicy.LunchMode);
        LunchPolicyComboBox.SelectedItem = appliedPolicy;
        SchedulePolicyDescriptionText.Text = appliedPolicy?.Display ?? workspace.SchedulePolicy.LunchMode.ToString();

        var project = workspace.LoadProjects()
            .FirstOrDefault(item => item.Id == workspace.ActiveProjectId);
        SemesterProjectContextText.Text = project is null
            ? "선택된 프로젝트가 없습니다."
            : $"{project.Name} · {project.AcademicYear}년도 {project.SemesterName}";
        SemesterStatusBadge.Value = workspace.Courses.Count == 0 ? "교과목 입력 없음" : "DB 정책 불러옴";
        SemesterStatusBadge.Variant = workspace.Courses.Count == 0 ? "Warning" : "Success";
        SemesterScopeText.Text = $"교과목 {workspace.Courses.Count}개 · 교수 {workspace.Professors.Count}명 · 강의실 {workspace.Rooms.Count}개\n저장 시간표 {workspace.SavedTimetables.Count}개";
        RenderAcademicLevels();
        _isRendering = false;
    }

    private void RenderAcademicLevels()
    {
        AcademicLevelsPanel.Children.Clear();
        foreach (var level in AcademicLevels.Normalize(_context.Workspace.SchedulePolicy.AcademicLevels))
        {
            var row = new Grid { ColumnSpacing = 12 };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            row.Children.Add(new Border
            {
                Width = 24,
                Height = 24,
                CornerRadius = new CornerRadius(6),
                Background = new SolidColorBrush(ParseColor(level.ColorHex)),
                BorderBrush = ThemeBrushes.Get(this, "BorderBrush"),
                BorderThickness = new Thickness(1),
                VerticalAlignment = VerticalAlignment.Center,
            });

            var description = new StackPanel { Spacing = 2 };
            Grid.SetColumn(description, 1);
            description.Children.Add(new TextBlock
            {
                Text = level.DisplayName,
                Style = (Style)Application.Current.Resources["BodyStrongTextStyle"],
            });
            description.Children.Add(new TextBlock
            {
                Text = level.Kind == AcademicLevelKind.Graduate ? "대학원 · 전용 편성 규칙" : "일반 학년",
                Style = (Style)Application.Current.Resources["CaptionTextStyle"],
            });
            row.Children.Add(description);

            var actions = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
            Grid.SetColumn(actions, 2);
            var edit = new Button
            {
                Content = "수정",
                Style = (Style)Application.Current.Resources["OutlineButtonStyle"],
            };
            edit.Click += async (_, _) => await ShowAcademicLevelEditorAsync(level);
            actions.Children.Add(edit);
            var delete = new Button
            {
                Content = "삭제",
                Style = (Style)Application.Current.Resources["OutlineButtonStyle"],
                IsEnabled = level.Kind != AcademicLevelKind.Graduate,
            };
            if (level.Kind == AcademicLevelKind.Graduate)
                ToolTipService.SetToolTip(delete, "대학원은 전용 편성 규칙을 사용하므로 삭제할 수 없습니다.");
            else
                delete.Click += async (_, _) => await DeleteAcademicLevelAsync(level);
            actions.Children.Add(delete);
            row.Children.Add(actions);

            AcademicLevelsPanel.Children.Add(new Border
            {
                Style = (Style)Application.Current.Resources["InsetSurfaceStyle"],
                Child = row,
            });
        }
    }

    private async void AddAcademicLevelButton_Click(object sender, RoutedEventArgs e) =>
        await ShowAcademicLevelEditorAsync(null);

    private async Task ShowAcademicLevelEditorAsync(AcademicLevelDefinition? existing)
    {
        var name = new TextBox
        {
            Header = "학년 이름",
            Text = existing?.DisplayName ?? "",
            PlaceholderText = "예: 5학년",
        };
        var picker = new ColorPicker
        {
            Color = ParseColor(existing?.ColorHex ?? "#E2DDD7"),
            IsAlphaEnabled = false,
            IsColorChannelTextInputVisible = true,
            IsHexInputVisible = true,
        };
        var content = new StackPanel { Spacing = 12 };
        content.Children.Add(name);
        content.Children.Add(picker);
        var dialog = new ContentDialog
        {
            XamlRoot = XamlRoot,
            Title = existing is null ? "학년 추가" : "학년 수정",
            Content = content,
            PrimaryButtonText = existing is null ? "추가" : "저장",
            CloseButtonText = "취소",
            DefaultButton = ContentDialogButton.Primary,
        };
        if (await dialog.ShowAsync() != ContentDialogResult.Primary)
            return;

        try
        {
            var colorHex = $"#{picker.Color.R:X2}{picker.Color.G:X2}{picker.Color.B:X2}";
            if (existing is null)
                _context.Workspace.AddAcademicLevel(name.Text, colorHex);
            else
                _context.Workspace.UpdateAcademicLevel(existing.Grade, name.Text, colorHex);
            _context.RefreshInput();
            Render();
        }
        catch (InvalidOperationException ex)
        {
            await ShowAcademicLevelErrorAsync(ex.Message);
        }
    }

    private async Task DeleteAcademicLevelAsync(AcademicLevelDefinition level)
    {
        var dialog = new ContentDialog
        {
            XamlRoot = XamlRoot,
            Title = "학년 삭제",
            Content = $"'{level.DisplayName}'을 삭제하시겠습니까?",
            PrimaryButtonText = "삭제",
            CloseButtonText = "취소",
            DefaultButton = ContentDialogButton.Close,
        };
        if (await dialog.ShowAsync() != ContentDialogResult.Primary)
            return;
        try
        {
            _context.Workspace.DeleteAcademicLevel(level.Grade);
            _context.RefreshInput();
            Render();
        }
        catch (InvalidOperationException ex)
        {
            await ShowAcademicLevelErrorAsync(ex.Message);
        }
    }

    private async Task ShowAcademicLevelErrorAsync(string message)
    {
        var dialog = new ContentDialog
        {
            XamlRoot = XamlRoot,
            Title = "학년 설정을 저장할 수 없습니다.",
            Content = message,
            CloseButtonText = "확인",
        };
        await dialog.ShowAsync();
    }

    private static Color ParseColor(string value)
    {
        var normalized = AcademicLevels.NormalizeColor(value);
        return Color.FromArgb(
            255,
            Convert.ToByte(normalized.Substring(1, 2), 16),
            Convert.ToByte(normalized.Substring(3, 2), 16),
            Convert.ToByte(normalized.Substring(5, 2), 16));
    }

    private void LunchPolicyComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_isRendering || LunchPolicyComboBox.SelectedItem is not LunchPolicyOption option)
            return;

        _context.Input.SelectedLunchPolicy = option;
        Render();
    }
}
