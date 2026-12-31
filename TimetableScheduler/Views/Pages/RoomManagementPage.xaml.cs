using System;
using System.Collections.ObjectModel;
using System.Linq;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using TimetableScheduler.Services;
using TimetableScheduler.ViewModel;
using TimetableScheduler.ViewModel.Pages;

namespace TimetableScheduler.Views.Pages;

public sealed partial class RoomManagementPage : Page
{
    private readonly SchedulerAppContext _context = App.GetRequiredService<SchedulerAppContext>();
    private readonly ObservableCollection<RoomListRow> _roomsView = new();
    private readonly HashSet<string> _checkedRoomIds = new(StringComparer.Ordinal);
    private bool _isRefreshing;
    private bool _hasRenderedList;
    private bool _isDeleteInProgress;
    private bool _returnToReadiness;
    private bool _isLoadingRoomInfo;
    private long _lastListRevision = -1;
    private string? _lastPreferredRoomId;

    private RoomItem? SelectedRoomItem { get; set; }
    private DataInputViewModel Input => _context.Input;

    public RoomManagementPage()
    {
        InitializeComponent();
        RoomAvailabilityMatrixControl.EnableNightPeriods();
        ActualThemeChanged += (_, _) => BuildDetail();
        RoomListView.ItemsSource = _roomsView;
        RoomIsLabToggle.Toggled += RoomInfoEditor_Changed;
        RoomCapacityNumberBox.ValueChanged += RoomInfoEditor_Changed;
        RoomAvailabilityMatrixControl.Changed += RoomAvailabilityMatrixControl_Changed;
        Input.SelectRoomCommand.Execute(null);
        RefreshList();
    }

    protected override void OnNavigatedTo(Microsoft.UI.Xaml.Navigation.NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        _returnToReadiness = e.Parameter is InputManagementRequest { ReturnToReadiness: true };
        CompleteInputButton.Visibility = _context.IsTimetableCreationWorkflowActive ? Visibility.Visible : Visibility.Collapsed;
        _context.RefreshInput();
        Input.SelectRoomCommand.Execute(null);
        var entityId = (e.Parameter as InputManagementRequest)?.EntityId
            ?? (e.Parameter as InputEntityNavigationIntent)?.EntityId;
        if (!string.IsNullOrWhiteSpace(entityId))
            RoomSearchBox.Text = string.Empty;
        RefreshList(entityId, force: !string.IsNullOrWhiteSpace(entityId));
        if (!string.IsNullOrWhiteSpace(entityId) && RoomListView.SelectedItem != null)
            ListViewNavigationScroll.ScrollSelectedIntoViewAfterLoad(RoomListView);
    }

    private void RoomSearchBox_TextChanged(AutoSuggestBox sender, AutoSuggestBoxTextChangedEventArgs args)
    {
        if (args.Reason != AutoSuggestionBoxTextChangeReason.UserInput)
            return;

        RefreshList(force: true);
    }

    private void RefreshList(string? preferredRoomId = null, bool force = false)
    {
        if (_isRefreshing)
            return;

        _isRefreshing = true;
        try
        {
            preferredRoomId ??= SelectedRoomItem?.Room.Id;
            var revision = Input.Workspace.Revision;
            if (!force
                && _hasRenderedList
                && _lastListRevision == revision
                && string.Equals(_lastPreferredRoomId, preferredRoomId, StringComparison.Ordinal))
            {
                return;
            }

            var search = RoomSearchBox?.Text?.Trim() ?? string.Empty;
            var all = Input.RoomItems
                .OrderBy(item => SortNumericFirst(item.Room.Id))
                .ToList();
            var rows = string.IsNullOrEmpty(search)
                ? all
                : all.Where(item =>
                    item.HeaderName.Contains(search, StringComparison.CurrentCultureIgnoreCase)
                    || item.HeaderId.Contains(search, StringComparison.CurrentCultureIgnoreCase))
                    .ToList();

            _checkedRoomIds.IntersectWith(all.Select(item => item.Room.Id));

            RoomResultCountText.Text = rows.Count == all.Count
                ? $"{all.Count}개"
                : $"{all.Count}개 중 {rows.Count}개";

            _roomsView.Clear();
            foreach (var row in rows)
                _roomsView.Add(new RoomListRow(row, _checkedRoomIds.Contains(row.Room.Id)));
            UpdateRoomDeleteButton();

            RoomEmptyState.Visibility = _roomsView.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
            RoomListView.Visibility = _roomsView.Count == 0 ? Visibility.Collapsed : Visibility.Visible;

            var selectedRow = _roomsView.FirstOrDefault(row => string.Equals(row.Id, preferredRoomId, StringComparison.Ordinal))
                ?? _roomsView.FirstOrDefault();
            SelectedRoomItem = selectedRow?.Item;
            RoomListView.SelectedItem = selectedRow;
            BuildDetail();
            _hasRenderedList = true;
            _lastListRevision = revision;
            _lastPreferredRoomId = preferredRoomId;
        }
        finally
        {
            _isRefreshing = false;
        }
    }

    private void BuildDetail()
    {
        var item = SelectedRoomItem;
        if (item == null)
        {
            _isLoadingRoomInfo = true;
            RoomDetailTitleText.Text = "목록에서 강의실을 선택하세요.";
            RoomCodeText.Text = "-";
            RoomIsLabToggle.IsOn = false;
            RoomCapacityNumberBox.Value = double.NaN;
            _isLoadingRoomInfo = false;
            SaveRoomInfoButton.IsEnabled = false;
            RoomAvailabilityMatrixControl.IsEnabled = false;
            RoomAvailabilityMatrixControl.LoadUnavailableSlots(Array.Empty<TimetableScheduler.Domain.TimeSlot>());
            SaveRoomAvailabilityButton.IsEnabled = false;
            RoomAvailabilityStatusText.Text = "";
            return;
        }
        _isLoadingRoomInfo = true;
        RoomDetailTitleText.Text = item.Room.Name;
        RoomCodeText.Text = item.Room.Id;
        RoomIsLabToggle.IsOn = item.Room.IsLab;
        RoomCapacityNumberBox.Value = item.Room.Capacity;
        _isLoadingRoomInfo = false;
        RoomAvailabilityMatrixControl.IsEnabled = true;
        RoomAvailabilityMatrixControl.LoadUnavailableSlots(item.Room.UnavailableSlots);
        SaveRoomAvailabilityButton.IsEnabled = false;
        RoomAvailabilityStatusText.Text = "저장된 가용시간을 불러왔습니다.";
        UpdateRoomInfoSaveState();
    }

    private void RoomAvailabilityMatrixControl_Changed(object? sender, EventArgs e)
    {
        SaveRoomAvailabilityButton.IsEnabled = SelectedRoomItem is not null
            && RoomAvailabilityMatrixControl.HasChanges;
        RoomAvailabilityStatusText.Text = RoomAvailabilityMatrixControl.HasChanges
            ? "변경된 강의실 가용시간을 저장하세요."
            : "저장된 가용시간과 같습니다.";
    }

    private async void SaveRoomAvailabilityButton_Click(object sender, RoutedEventArgs e)
    {
        var item = SelectedRoomItem;
        if (item is null) return;

        try
        {
            var updated = new TimetableScheduler.Domain.Room
            {
                Id = item.Room.Id,
                Name = item.Room.Name,
                IsLab = item.Room.IsLab,
                Capacity = item.Room.Capacity,
                IsImportedFromExcel = item.Room.IsImportedFromExcel,
                UnavailableSlots = RoomAvailabilityMatrixControl.GetUnavailableSlots().ToList(),
            };
            Input.Workspace.UpdateRoom(updated);
            item.Room.UnavailableSlots = updated.UnavailableSlots;
            _context.InvalidateReadinessIssues();
            RefreshList(updated.Id);
            SuccessToastService.Show("강의실 가용시간이 저장되었습니다.");
        }
        catch (Exception ex)
        {
            await ShowMessageAsync("저장 실패", $"강의실 가용시간을 저장할 수 없습니다.\n상세: {ex.Message}");
        }
    }

    private void RoomInfoEditor_Changed(object sender, object e)
    {
        if (!_isLoadingRoomInfo)
            UpdateRoomInfoSaveState();
    }

    private void UpdateRoomInfoSaveState()
    {
        var item = SelectedRoomItem;
        if (item is null)
        {
            SaveRoomInfoButton.IsEnabled = false;
            return;
        }

        var capacity = double.IsNaN(RoomCapacityNumberBox.Value)
            ? 0
            : Math.Max(0, (int)RoomCapacityNumberBox.Value);
        SaveRoomInfoButton.IsEnabled = item.Room.IsLab != RoomIsLabToggle.IsOn
            || item.Room.Capacity != capacity;
    }

    private async void SaveRoomInfoButton_Click(object sender, RoutedEventArgs e)
    {
        var item = SelectedRoomItem;
        if (item == null)
            return;

        try
        {
            item.Room.IsLab = RoomIsLabToggle.IsOn;
            item.Room.Capacity = double.IsNaN(RoomCapacityNumberBox.Value)
                ? 0
                : Math.Max(0, (int)RoomCapacityNumberBox.Value);
            Input.Workspace.UpdateRoom(item.Room);
            _context.InvalidateReadinessIssues();
            RefreshList(item.Room.Id);
            SuccessToastService.Show("강의실 정보가 저장되었습니다.");
        }
        catch (Exception ex)
        {
            await ShowMessageAsync("저장 실패", $"알 수 없는 이유로 강의실 정보를 저장할 수 없습니다.\n상세: {ex.Message}");
        }
    }

    private void RoomDeleteCheckBox_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not CheckBox { DataContext: RoomListRow row } checkBox)
            return;
        if (checkBox.IsChecked == true)
            _checkedRoomIds.Add(row.Id);
        else
            _checkedRoomIds.Remove(row.Id);
        UpdateRoomDeleteButton();
    }

    private void UpdateRoomDeleteButton()
    {
        DeleteCheckedRoomsButton.IsEnabled = _checkedRoomIds.Count > 0;
    }

    private UIElement BuildEditableFields(RoomItem item)
    {
        if (!item.IsEditing)
            return ReadOnlyValue($"유형: {item.HeaderLab} / 수용 인원: {item.HeaderCapacity}");

        var grid = new Grid { ColumnSpacing = 12, RowSpacing = 8 };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(120) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(140) });

        var lab = new CheckBox
        {
            Content = "실습실",
            IsChecked = item.Room.IsLab,
            VerticalAlignment = VerticalAlignment.Center,
        };
        lab.Checked += (_, _) => item.Room.IsLab = true;
        lab.Unchecked += (_, _) => item.Room.IsLab = false;
        Grid.SetColumn(lab, 0);
        grid.Children.Add(lab);

        var capacityLabel = new TextBlock
        {
            Text = "수용 인원",
            VerticalAlignment = VerticalAlignment.Center,
        };
        Grid.SetColumn(capacityLabel, 2);
        grid.Children.Add(capacityLabel);

        var capacity = new TextBox { Text = item.Room.Capacity.ToString() };
        capacity.TextChanged += (_, _) =>
        {
            if (int.TryParse(capacity.Text, out var value))
                item.Room.Capacity = Math.Max(0, value);
        };
        Grid.SetColumn(capacity, 3);
        grid.Children.Add(capacity);
        return grid;
    }

    private UIElement BuildActionPanel(RoomItem item)
    {
        var panel = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        if (!item.IsEditing)
        {
            var edit = new Button { Content = "수정", Style = (Style)Application.Current.Resources["OutlineButtonStyle"] };
            edit.Click += async (_, _) => await BeginRoomEditAsync(item);
            panel.Children.Add(edit);
        }
        else
        {
            var save = new Button { Content = "완료", Style = (Style)Application.Current.Resources["AccentButtonStyle"] };
            save.Click += async (_, _) =>
            {
                try
                {
                    Execute(Input.SaveRoomCommand, item);
                    _context.InvalidateReadinessIssues();
                    if (!item.IsEditing)
                        SuccessToastService.Show("강의실 정보가 수정되었습니다.");
                    RefreshList(item.Room.Id);
                }
                catch (Exception ex)
                {
                    await ShowMessageAsync("저장 실패", $"알 수 없는 이유로 강의실 정보를 저장할 수 없습니다.\n상세: {ex.Message}");
                }
            };
            var cancel = new Button { Content = "취소", Style = (Style)Application.Current.Resources["OutlineButtonStyle"] };
            cancel.Click += (_, _) =>
            {
                Execute(Input.CancelRoomCommand, item);
                RefreshList(item.Room.Id);
            };
            panel.Children.Add(save);
            panel.Children.Add(cancel);
        }

        return panel;
    }

    private async void DeleteCheckedRoomsButton_Click(object sender, RoutedEventArgs e)
    {
        if (_isDeleteInProgress)
            return;

        var items = Input.RoomItems.Where(item => _checkedRoomIds.Contains(item.Room.Id)).ToList();
        if (items.Count == 0)
            return;

        _isDeleteInProgress = true;
        try
        {
            var fixedRoomCourseCount = Input.Workspace.Courses.Count(course =>
                course.FixedRooms.Any(_checkedRoomIds.Contains));
            var unavailableRoomCourseCount = Input.Workspace.Courses.Count(course =>
                course.UnavailableRooms.Any(_checkedRoomIds.Contains));
            var impact = $"\n\n고정 강의실 연결 {fixedRoomCourseCount}개와 불가 강의실 연결 {unavailableRoomCourseCount}개가 함께 정리됩니다. 교과목 자체는 삭제되지 않습니다.";
            if (!await ConfirmAsync("삭제 확인", $"선택한 강의실 {items.Count}개를 삭제할까요?{impact}", "삭제"))
                return;

            foreach (var item in items)
            {
                var revision = Input.Workspace.Revision;
                Input.StatusMessage = "";
                Execute(Input.DeleteRoomItemCommand, item);
                if (Input.Workspace.Revision == revision)
                {
                    await ShowMessageAsync("삭제할 수 없음", string.IsNullOrWhiteSpace(Input.StatusMessage)
                        ? "이 강의실은 현재 교과목의 고정 또는 불가 강의실로 사용 중입니다. 교과목 설정을 먼저 변경하세요."
                        : Input.StatusMessage);
                    break;
                }
                _checkedRoomIds.Remove(item.Room.Id);
            }

            SelectedRoomItem = null;
            _context.RefreshInput();
            _context.InvalidateReadinessIssues();
            RefreshList(force: true);
        }
        catch (Exception ex)
        {
            await ShowMessageAsync("삭제 실패", $"강의실을 삭제할 수 없습니다.\n상세: {ex.Message}");
        }
        finally { _isDeleteInProgress = false; }
    }

    private async Task BeginRoomEditAsync(RoomItem item)
    {
        if (!ReferenceEquals(SelectedRoomItem, item))
            return;

        try
        {
            Execute(Input.EditRoomCommand, item);
            if (!item.IsEditing && !string.IsNullOrWhiteSpace(Input.StatusMessage))
            {
                await ShowMessageAsync("수정할 수 없음", Input.StatusMessage);
                return;
            }

            BuildDetail();
        }
        catch (Exception ex)
        {
            await ShowMessageAsync("수정 실패", $"강의실 편집을 시작할 수 없습니다.\n상세: {ex.Message}");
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

    private void RoomListView_SelectionChanged(object sender, SelectionChangedEventArgs args)
    {
        if (_isRefreshing)
            return;
        SelectedRoomItem = (RoomListView.SelectedItem as RoomListRow)?.Item;
        BuildDetail();
    }

    private async void AddRoomFloatingButton_Click(object sender, RoutedEventArgs e)
    {
        var nameTextBox = new TextBox { Header = "강의실명 (필수)", PlaceholderText = "예: 공학관 101" };
        var dialog = new ContentDialog
        {
            XamlRoot = XamlRoot,
            Title = "강의실 추가",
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

        var roomIds = Input.Workspace.Rooms
            .Select(room => room.Id)
            .ToHashSet(StringComparer.Ordinal);
        Input.SelectRoomCommand.Execute(null);
        Input.NewName = nameTextBox.Text.Trim();
        Execute(Input.AddNewCommand, null);
        var addedRoom = Input.Workspace.Rooms.FirstOrDefault(room => !roomIds.Contains(room.Id));
        _context.InvalidateReadinessIssues();
        RoomSearchBox.Text = string.Empty;
        RefreshList(addedRoom?.Id, force: true);
        if (RoomListView.SelectedItem is not null)
            RoomListView.ScrollIntoView(RoomListView.SelectedItem);
        SuccessToastService.Show("강의실이 추가되었습니다.");
    }

    private void CompleteInputButton_Click(object sender, RoutedEventArgs e) =>
        NavigationService.Instance.Navigate(TimetableScheduler.Navigation.AppRoute.ProjectReadiness);

    private sealed class RoomListRow
    {
        internal RoomItem Item { get; }
        public string Id => Item.Room.Id;
        public bool IsChecked { get; set; }
        public string HeaderId => Item.HeaderId;
        public string HeaderName => Item.HeaderName;
        public string HeaderLab => Item.HeaderLab;
        public string HeaderCapacity => Item.HeaderCapacity;

        public RoomListRow(RoomItem item, bool isChecked)
        {
            Item = item;
            IsChecked = isChecked;
        }
    }
}
