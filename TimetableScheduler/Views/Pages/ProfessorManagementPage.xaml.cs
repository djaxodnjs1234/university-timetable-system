using System;
using System.Collections.ObjectModel;
using System.Linq;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using TimetableScheduler.Controls;
using TimetableScheduler.Services;
using TimetableScheduler.Solver;
using TimetableScheduler.ViewModel;
using TimetableScheduler.ViewModel.Editors;
using TimetableScheduler.ViewModel.Pages;

namespace TimetableScheduler.Views.Pages;

public sealed partial class ProfessorManagementPage : Page
{
    private static readonly IReadOnlyList<int> ProfessorUnavailablePeriods =
        Constants.Periods.Where(period => period < Constants.FirstNightPeriod).ToList();

    private readonly SchedulerAppContext _context = App.GetRequiredService<SchedulerAppContext>();
    private readonly ObservableCollection<ProfessorListRow> _professorsView = new();
    private readonly HashSet<string> _checkedProfessorIds = new(StringComparer.Ordinal);
    private bool _isRefreshing;
    private bool _hasRenderedList;
    private bool _isDeleteInProgress;
    private bool _returnToReadiness;
    private long _lastListRevision = -1;
    private string? _lastPreferredProfessorId;

    private ProfessorItem? SelectedProfessorItem { get; set; }
    private DataInputViewModel Input => _context.Input;

    public ProfessorManagementPage()
    {
        InitializeComponent();
        ActualThemeChanged += (_, _) => BuildDetail();
        ProfessorListView.ItemsSource = _professorsView;
        ProfessorPreferenceMatrixControl.Changed += ProfessorPreferenceMatrixControl_Changed;
        Input.SelectProfessorCommand.Execute(null);
        RefreshList();
    }

    protected override void OnNavigatedTo(Microsoft.UI.Xaml.Navigation.NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        _returnToReadiness = e.Parameter is InputManagementRequest { ReturnToReadiness: true };
        CompleteInputButton.Visibility = _context.IsTimetableCreationWorkflowActive ? Visibility.Visible : Visibility.Collapsed;
        if (Input.IsSessionMode)
            Input.UseProjectWorkspace();
        _context.RefreshInput();
        Input.SelectProfessorCommand.Execute(null);
        var entityId = (e.Parameter as InputManagementRequest)?.EntityId
            ?? (e.Parameter as InputEntityNavigationIntent)?.EntityId;
        if (!string.IsNullOrWhiteSpace(entityId))
            ProfessorSearchBox.Text = string.Empty;
        RefreshList(entityId, force: !string.IsNullOrWhiteSpace(entityId));
        if (!string.IsNullOrWhiteSpace(entityId) && ProfessorListView.SelectedItem != null)
            ListViewNavigationScroll.ScrollSelectedIntoViewAfterLoad(ProfessorListView);
    }

    private void ProfessorSearchBox_TextChanged(AutoSuggestBox sender, AutoSuggestBoxTextChangedEventArgs args)
    {
        if (args.Reason != AutoSuggestionBoxTextChangeReason.UserInput)
            return;

        RefreshList(force: true);
    }

    private void RefreshList(string? preferredProfessorId = null, bool force = false)
    {
        if (_isRefreshing)
            return;

        _isRefreshing = true;
        try
        {
            preferredProfessorId ??= SelectedProfessorItem?.Professor.Id;
            var revision = Input.Workspace.Revision;
            if (!force
                && _hasRenderedList
                && _lastListRevision == revision
                && string.Equals(_lastPreferredProfessorId, preferredProfessorId, StringComparison.Ordinal))
            {
                return;
            }

            var search = ProfessorSearchBox?.Text?.Trim() ?? string.Empty;
            var all = Input.ProfessorItems
                .OrderBy(item => SortNumericFirst(item.Professor.Id))
                .ToList();
            var rows = string.IsNullOrEmpty(search)
                ? all
                : all.Where(item =>
                    item.HeaderName.Contains(search, StringComparison.CurrentCultureIgnoreCase)
                    || item.HeaderId.Contains(search, StringComparison.CurrentCultureIgnoreCase))
                    .ToList();

            _checkedProfessorIds.IntersectWith(all.Select(item => item.Professor.Id));

            _professorsView.Clear();
            foreach (var row in rows)
                _professorsView.Add(new ProfessorListRow(row, _checkedProfessorIds.Contains(row.Professor.Id)));
            UpdateProfessorDeleteButton();

            ProfessorResultCountText.Text = rows.Count == all.Count
                ? $"{all.Count}명"
                : $"{all.Count}명 중 {rows.Count}명";

            ProfessorEmptyState.Visibility = _professorsView.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
            ProfessorListView.Visibility = _professorsView.Count == 0 ? Visibility.Collapsed : Visibility.Visible;

            var selectedRow = _professorsView.FirstOrDefault(row => string.Equals(row.Id, preferredProfessorId, StringComparison.Ordinal))
                ?? _professorsView.FirstOrDefault();
            SelectedProfessorItem = selectedRow?.Item;
            ProfessorListView.SelectedItem = selectedRow;
            BuildDetail();
            _hasRenderedList = true;
            _lastListRevision = revision;
            _lastPreferredProfessorId = preferredProfessorId;
        }
        finally
        {
            _isRefreshing = false;
        }
    }

    private void BuildDetail()
    {
        var item = SelectedProfessorItem;
        if (item == null)
        {
            ProfessorDetailTitleText.Text = "목록에서 교수를 선택하세요.";
            ProfessorDetailSummaryText.Text = "";
            ProfessorCodeText.Text = "-";
            ProfessorNameText.Text = "-";
            ProfessorPreferenceMatrixControl.IsEnabled = false;
            SaveProfessorPreferencesButton.IsEnabled = false;
            ToggleProfessorActiveButton.IsEnabled = false;
            return;
        }

        var assigned = Input.Workspace.Courses
            .Where(course => string.Equals(course.ProfessorId, item.Professor.Id, StringComparison.Ordinal))
            .Select(course => course.Name)
            .DefaultIfEmpty("없음");
        var coteach = Input.Workspace.Courses
            .Where(course => course.CoteachProfs.Contains(item.Professor.Id, StringComparer.Ordinal))
            .Select(course => course.Name)
            .DefaultIfEmpty("없음");
        ProfessorDetailTitleText.Text = $"{item.Professor.Name} 교수";
        ProfessorDetailSummaryText.Text = $"담당 과목: {string.Join(", ", assigned)} · 공동강의: {string.Join(", ", coteach)}";
        ProfessorCodeText.Text = item.Professor.Id;
        ProfessorNameText.Text = item.Professor.Name;
        ProfessorPreferenceMatrixControl.IsEnabled = true;
        ToggleProfessorActiveButton.IsEnabled = true;
        ToggleProfessorActiveButton.Content = item.Professor.IsActive ? "비활성화" : "활성화";
        LoadProfessorPreferenceMatrix(item.Professor.Id);
    }

    private void LoadProfessorPreferenceMatrix(string professorId)
    {
        ProfessorPreferenceMatrixControl.Load(Input.Workspace.GetProfessorTimePreferences(professorId));
        SaveProfessorPreferencesButton.IsEnabled = false;
        ProfessorMatrixStatusText.Text = "저장된 시간 상태를 불러왔습니다.";
    }

    private void ProfessorPreferenceMatrixControl_Changed(object? sender, EventArgs e)
    {
        SaveProfessorPreferencesButton.IsEnabled = SelectedProfessorItem is not null
            && ProfessorPreferenceMatrixControl.HasChanges;
        ProfessorMatrixStatusText.Text = ProfessorPreferenceMatrixControl.HasChanges
            ? "변경된 교수 시간 상태를 저장하세요."
            : "저장된 시간 상태와 같습니다.";
    }

    private async void SaveProfessorPreferencesButton_Click(object sender, RoutedEventArgs e)
    {
        var item = SelectedProfessorItem;
        if (item == null)
            return;

        try
        {
            var records = ProfessorPreferenceMatrixControl.GetRecords(Input.Workspace.ActiveProjectId, item.Professor.Id);
            var unavailableSlots = records
                .Where(record => record.State == TimetableScheduler.Data.ProjectInputState.Unavailable)
                .Select(record => new TimetableScheduler.Domain.TimeSlot((int)record.Day, (int)record.Period))
                .ToList();
            var conflict = InputConflictValidator.FindProfessorUnavailableConflict(
                Input.Workspace.Courses,
                item.Professor.Id,
                item.Professor.Name,
                unavailableSlots);
            if (conflict is not null)
            {
                await ShowMessageAsync("저장 불가", conflict);
                return;
            }

            Input.Workspace.SaveProfessorTimePreferences(item.Professor.Id, records);
            item.Professor.UnavailableSlots = unavailableSlots;
            Input.Workspace.UpdateProfessor(item.Professor);
            _context.InvalidateReadinessIssues();
            ProfessorPreferenceMatrixControl.AcceptChanges();
            ProfessorMatrixStatusText.Text = "교수 불가능 시간을 선택된 프로젝트에 저장했습니다.";
            SaveProfessorPreferencesButton.IsEnabled = false;
            RefreshList(item.Professor.Id);
            SuccessToastService.Show("교수 정보가 저장되었습니다.");
        }
        catch (Exception ex)
        {
            await ShowMessageAsync("저장 실패", $"알 수 없는 이유로 교수 정보를 저장할 수 없습니다.\n상세: {ex.Message}");
        }
    }

    private void ProfessorDeleteCheckBox_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not CheckBox { DataContext: ProfessorListRow row } checkBox)
            return;
        if (checkBox.IsChecked == true)
            _checkedProfessorIds.Add(row.Id);
        else
            _checkedProfessorIds.Remove(row.Id);
        UpdateProfessorDeleteButton();
    }

    private void UpdateProfessorDeleteButton()
    {
        DeleteCheckedProfessorsButton.IsEnabled = _checkedProfessorIds.Count > 0;
    }

    private async void ToggleProfessorActiveButton_Click(object sender, RoutedEventArgs e)
    {
        var item = SelectedProfessorItem;
        if (item == null)
            return;

        var professorId = item.Professor.Id;
        var activate = !item.Professor.IsActive;
        if (!activate)
        {
            var affectedCount = Input.Workspace.Courses.Count(course =>
                string.Equals(course.ProfessorId, professorId, StringComparison.Ordinal)
                || course.CoteachProfs.Contains(professorId, StringComparer.Ordinal));
            if (!await ConfirmAsync("교수 비활성화", $"'{item.Professor.Name}' 교수를 비활성화할까요? 연결된 교과목 {affectedCount}개에서 담당 교수와 팀티칭 지정이 해제됩니다.", "비활성화"))
                return;
        }

        Input.Workspace.SetProfessorActive(professorId, activate);
        _context.InvalidateReadinessIssues();
        _context.RefreshInput();
        RefreshList(professorId, force: true);
        SuccessToastService.Show(activate ? "교수를 활성화했습니다." : "교수를 비활성화하고 교과목 연결을 해제했습니다.");
    }

    private UIElement BuildActionPanel(ProfessorItem item)
    {
        var panel = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        if (!item.IsEditing)
        {
            var edit = new Button { Content = "수정", Style = (Style)Application.Current.Resources["OutlineButtonStyle"] };
            edit.Click += async (_, _) => await BeginProfessorEditAsync(item);
            panel.Children.Add(edit);
        }
        else
        {
            var save = new Button { Content = "완료", Style = (Style)Application.Current.Resources["AccentButtonStyle"] };
            save.Click += async (_, _) =>
            {
                try
                {
                    Execute(Input.SaveProfessorCommand, item);
                    _context.InvalidateReadinessIssues();
                    if (!item.IsEditing)
                        SuccessToastService.Show("교수 정보가 수정되었습니다.");
                    RefreshList(item.Professor.Id);
                }
                catch (Exception ex)
                {
                    await ShowMessageAsync("저장 실패", $"알 수 없는 이유로 교수 정보를 저장할 수 없습니다.\n상세: {ex.Message}");
                }
            };
            var cancel = new Button { Content = "취소", Style = (Style)Application.Current.Resources["OutlineButtonStyle"] };
            cancel.Click += (_, _) =>
            {
                Execute(Input.CancelProfessorCommand, item);
                RefreshList(item.Professor.Id);
            };
            panel.Children.Add(save);
            panel.Children.Add(cancel);
        }

        return panel;
    }

    private async void DeleteCheckedProfessorsButton_Click(object sender, RoutedEventArgs e)
    {
        if (_isDeleteInProgress)
            return;

        var items = Input.ProfessorItems.Where(item => _checkedProfessorIds.Contains(item.Professor.Id)).ToList();
        if (items.Count == 0)
            return;

        _isDeleteInProgress = true;
        try
        {
            var primaryCourseCount = Input.Workspace.Courses.Count(course =>
                _checkedProfessorIds.Contains(course.ProfessorId));
            var coteachCourseCount = Input.Workspace.Courses.Count(course =>
                course.CoteachProfs.Any(_checkedProfessorIds.Contains));
            var preferenceCount = items.Sum(item => Input.Workspace.GetProfessorTimePreferences(item.Professor.Id).Count);
            var impact = $"\n\n담당 교수 연결 {primaryCourseCount}개, 팀티칭 연결 {coteachCourseCount}개, 가능·불가 시간 설정 {preferenceCount}개가 함께 정리됩니다. 교과목 자체는 삭제되지 않습니다.";
            if (!await ConfirmAsync("삭제 확인", $"선택한 교수 {items.Count}명을 삭제할까요?{impact}", "삭제"))
                return;

            foreach (var item in items)
            {
                var revision = Input.Workspace.Revision;
                Input.StatusMessage = "";
                Execute(Input.DeleteProfessorItemCommand, item);
                if (Input.Workspace.Revision == revision)
                {
                    await ShowMessageAsync("삭제할 수 없음", string.IsNullOrWhiteSpace(Input.StatusMessage)
                        ? "이 교수는 현재 교과목에서 사용 중입니다. 담당 교수를 먼저 변경하세요."
                        : Input.StatusMessage);
                    break;
                }
                _checkedProfessorIds.Remove(item.Professor.Id);
            }

            SelectedProfessorItem = null;
            _context.RefreshInput();
            _context.InvalidateReadinessIssues();
            RefreshList(force: true);
        }
        catch (Exception ex)
        {
            await ShowMessageAsync("삭제 실패", $"교수를 삭제할 수 없습니다.\n상세: {ex.Message}");
        }
        finally { _isDeleteInProgress = false; }
    }

    private async Task BeginProfessorEditAsync(ProfessorItem item)
    {
        if (!ReferenceEquals(SelectedProfessorItem, item))
            return;

        try
        {
            Execute(Input.EditProfessorCommand, item);
            if (!item.IsEditing && !string.IsNullOrWhiteSpace(Input.StatusMessage))
            {
                await ShowMessageAsync("수정할 수 없음", Input.StatusMessage);
                return;
            }

            BuildDetail();
        }
        catch (Exception ex)
        {
            await ShowMessageAsync("수정 실패", $"교수 편집을 시작할 수 없습니다.\n상세: {ex.Message}");
        }
    }

    private Border Surface(UIElement child) =>
        new()
        {
            Background = ThemeBrushes.Get(this, "SurfaceSubtleBrush"),
            BorderThickness = new Thickness(0),
            CornerRadius = AppRadii.Input,
            Padding = new Thickness(12),
            Child = child,
        };

    private TextBlock SectionTitle(string text) =>
        new()
        {
            Text = text,
            FontSize = UiScale.Font(13),
            FontWeight = FontWeights.SemiBold,
            Foreground = ThemeBrushes.Get(this, "InkSecondaryBrush"),
        };

    private UIElement ReadOnlyValue(string text) =>
        new Border
        {
            Background = ThemeBrushes.Get(this, "SurfaceSubtleBrush"),
            BorderThickness = new Thickness(0),
            CornerRadius = AppRadii.Input,
            Padding = new Thickness(8, 6, 8, 6),
            Child = new TextBlock { Text = text, TextWrapping = TextWrapping.WrapWholeWords },
        };

    private UIElement ReadOnlyBlock(string text) =>
        new Border
        {
            Background = ThemeBrushes.Get(this, "SurfaceSubtleBrush"),
            BorderThickness = new Thickness(0),
            CornerRadius = AppRadii.Input,
            Padding = new Thickness(10),
            Child = new TextBlock { Text = text, TextWrapping = TextWrapping.WrapWholeWords },
        };

    private TextBlock StatusText(string text) =>
        new()
        {
            Text = text,
            TextWrapping = TextWrapping.WrapWholeWords,
            Foreground = ThemeBrushes.Get(this, "ErrorBrush"),
            FontSize = UiScale.Font(12),
        };

    private async Task<bool> ConfirmAsync(string title, string message, string primaryButtonText)
    {
        var dialog = new ContentDialog
        {
            Title = title,
            Content = new TextBlock { Text = message, TextWrapping = TextWrapping.WrapWholeWords },
            PrimaryButtonText = primaryButtonText,
            CloseButtonText = "취소",
            DefaultButton = ContentDialogButton.Close,
            XamlRoot = XamlRoot,
        };
        return await dialog.ShowAsync() == ContentDialogResult.Primary;
    }

    private async Task ShowMessageAsync(string title, string message)
    {
        var dialog = new ContentDialog
        {
            XamlRoot = XamlRoot,
            Title = title,
            Content = new TextBlock { Text = message, TextWrapping = TextWrapping.WrapWholeWords },
            CloseButtonText = "확인",
            DefaultButton = ContentDialogButton.Close,
        };
        await dialog.ShowAsync();
    }

    private static void Execute(System.Windows.Input.ICommand command, object? parameter)
    {
        if (command.CanExecute(parameter))
            command.Execute(parameter);
    }

    private static (int Kind, int Number, string Text) SortNumericFirst(string id) =>
        int.TryParse(id, out var number) ? (0, number, id) : (1, 0, id);

    private void ProfessorListView_SelectionChanged(object sender, SelectionChangedEventArgs args)
    {
        if (_isRefreshing)
            return;
        SelectedProfessorItem = (ProfessorListView.SelectedItem as ProfessorListRow)?.Item;
        BuildDetail();
    }

    private async void AddProfessorFloatingButton_Click(object sender, RoutedEventArgs e)
    {
        var nameTextBox = new TextBox { Header = "교수명 (필수)", PlaceholderText = "예: 홍길동" };
        var dialog = new ContentDialog
        {
            XamlRoot = XamlRoot,
            Title = "교수 추가",
            Content = nameTextBox,
            PrimaryButtonText = "추가",
            CloseButtonText = "취소",
        };
        var submittedByEnter = false;
        nameTextBox.KeyDown += (_, args) =>
        {
            if (args.Key != Windows.System.VirtualKey.Enter)
                return;

            args.Handled = true;
            if (string.IsNullOrWhiteSpace(nameTextBox.Text))
                return;

            submittedByEnter = true;
            dialog.Hide();
        };
        dialog.PrimaryButtonClick += (_, args) => args.Cancel = string.IsNullOrWhiteSpace(nameTextBox.Text);
        if (await dialog.ShowAsync() != ContentDialogResult.Primary && !submittedByEnter)
            return;

        var professorIds = Input.Workspace.Professors
            .Select(professor => professor.Id)
            .ToHashSet(StringComparer.Ordinal);
        Input.SelectProfessorCommand.Execute(null);
        Input.NewName = nameTextBox.Text.Trim();
        Execute(Input.AddNewCommand, null);
        var addedProfessor = Input.Workspace.Professors
            .FirstOrDefault(professor => !professorIds.Contains(professor.Id));
        if (addedProfessor is not null)
        {
            _context.RecordActivityForSelectedTimetable(
                "교수 추가",
                $"'{addedProfessor.Name}' 교수를 추가했습니다.",
                TimetableScheduler.Navigation.AppRoute.ProfessorManagement);
        }

        _context.InvalidateReadinessIssues();
        ProfessorSearchBox.Text = string.Empty;
        RefreshList(addedProfessor?.Id, force: true);
        if (ProfessorListView.SelectedItem is not null)
            ProfessorListView.ScrollIntoView(ProfessorListView.SelectedItem);
        SuccessToastService.Show("교수가 추가되었습니다.");
    }

    private void CompleteInputButton_Click(object sender, RoutedEventArgs e) =>
        NavigationService.Instance.Navigate(_returnToReadiness || _context.IsTimetableCreationWorkflowActive
            ? TimetableScheduler.Navigation.AppRoute.ProjectReadiness
            : TimetableScheduler.Navigation.AppRoute.RoomManagement);

    private sealed class ProfessorListRow
    {
        internal ProfessorItem Item { get; }
        public string Id => Item.Professor.Id;
        public bool IsChecked { get; set; }
        public string HeaderId => Item.HeaderId;
        public string HeaderName => Item.HeaderName;
        public string HeaderUnavailableSlots => Item.HeaderUnavailableSlots;
        public string ActiveLabel => Item.Professor.IsActive ? "활성" : "비활성";
        public string StatusVariant => Item.Professor.IsActive ? "Success" : "Neutral";

        public ProfessorListRow(ProfessorItem item, bool isChecked)
        {
            Item = item;
            IsChecked = isChecked;
        }
    }
}
