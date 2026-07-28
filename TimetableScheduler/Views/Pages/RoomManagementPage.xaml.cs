using System.Collections.ObjectModel;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using TimetableScheduler.Services;
using TimetableScheduler.ViewModel.Pages;

namespace TimetableScheduler.Views.Pages;

public sealed partial class RoomManagementPage : Page
{
    private readonly SchedulerAppContext _context = App.GetRequiredService<SchedulerAppContext>();
    private readonly ObservableCollection<RoomListRow> _roomsView = new();
    private bool _isRefreshing;
    private bool _hasRenderedList;
    private long _lastListRevision = -1;
    private string _lastListQuery = "";
    private string? _lastPreferredRoomId;

    private RoomItem? SelectedRoomItem { get; set; }
    private DataInputViewModel Input => _context.Input;

    public RoomManagementPage()
    {
        InitializeComponent();
        RoomListView.ItemsSource = _roomsView;
        Input.SelectRoomCommand.Execute(null);
        RefreshList();
    }

    protected override void OnNavigatedTo(Microsoft.UI.Xaml.Navigation.NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        _context.RefreshInput();
        Input.SelectRoomCommand.Execute(null);
        RefreshList();
    }

    private void RefreshList(string? preferredRoomId = null)
    {
        if (_isRefreshing)
            return;

        _isRefreshing = true;
        try
        {
            preferredRoomId ??= SelectedRoomItem?.Room.Id;
            var query = RoomSearchBox.Text?.Trim() ?? "";
            var revision = Input.Workspace.Revision;
            if (_hasRenderedList
                && _lastListRevision == revision
                && string.Equals(_lastListQuery, query, StringComparison.Ordinal)
                && string.Equals(_lastPreferredRoomId, preferredRoomId, StringComparison.Ordinal))
            {
                return;
            }

            var rows = Input.RoomItems
                .Where(item => string.IsNullOrWhiteSpace(query) || RoomSearchText(item).Contains(query, StringComparison.CurrentCultureIgnoreCase))
                .OrderBy(item => SortNumericFirst(item.Room.Id))
                .ToList();

            _roomsView.Clear();
            foreach (var row in rows)
                _roomsView.Add(new RoomListRow(row));

            RoomTotalMetric.Value = Input.Workspace.Rooms.Count.ToString();
            RoomLabMetric.Value = Input.Workspace.Rooms.Count(room => room.IsLab).ToString();
            RoomNormalMetric.Value = Input.Workspace.Rooms.Count(room => !room.IsLab).ToString();
            RoomCapacityMetric.Value = Input.Workspace.Rooms.Sum(room => room.Capacity).ToString();

            RoomEmptyState.Visibility = _roomsView.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
            RoomListView.Visibility = _roomsView.Count == 0 ? Visibility.Collapsed : Visibility.Visible;

            var selectedRow = _roomsView.FirstOrDefault(row => string.Equals(row.Id, preferredRoomId, StringComparison.Ordinal))
                ?? _roomsView.FirstOrDefault();
            SelectedRoomItem = selectedRow?.Item;
            RoomListView.SelectedItem = selectedRow;
            BuildDetail();
            _hasRenderedList = true;
            _lastListRevision = revision;
            _lastListQuery = query;
            _lastPreferredRoomId = preferredRoomId;
        }
        finally
        {
            _isRefreshing = false;
        }
    }

    private static string RoomSearchText(RoomItem item) =>
        string.Join(" ", item.Room.Id, item.Room.Name, item.HeaderLab, item.HeaderCapacity);

    private void BuildDetail()
    {
        RoomDetailEditorPanel.Children.Clear();
        var item = SelectedRoomItem;
        if (item == null)
        {
            RoomDetailEditorPanel.Children.Add(new TextBlock
            {
                Text = "목록에서 강의실을 선택하세요.",
                Style = (Style)Application.Current.Resources["BodyTextStyle"],
            });
            return;
        }

        RoomDetailEditorPanel.Children.Add(SectionTitle("강의실 상세"));
        RoomDetailEditorPanel.Children.Add(new TextBlock
        {
            Text = $"{item.Room.Id}  {item.Room.Name}",
            Style = (Style)Application.Current.Resources["BodyStrongTextStyle"],
        });
        RoomDetailEditorPanel.Children.Add(ReadOnlyBlock(
            $"구분: {item.HeaderLab}\n" +
            $"수용 인원: {item.HeaderCapacity}\n" +
            $"Excel 가져오기: {(item.IsImportedFromExcel ? "예" : "아니오")}"));

        var basic = new StackPanel { Spacing = 8 };
        basic.Children.Add(SectionTitle("기본 정보"));
        basic.Children.Add(ReadOnlyValue($"이름: {item.Room.Name}"));
        basic.Children.Add(BuildEditableFields(item));
        RoomDetailEditorPanel.Children.Add(Surface(basic));

        RoomDetailEditorPanel.Children.Add(BuildActionPanel(item));
        if (!string.IsNullOrWhiteSpace(Input.StatusMessage))
            RoomDetailEditorPanel.Children.Add(StatusText(Input.StatusMessage));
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
            edit.Click += (_, _) =>
            {
                Execute(Input.EditRoomCommand, item);
                BuildDetail();
            };
            panel.Children.Add(edit);
        }
        else
        {
            var save = new Button { Content = "완료", Style = (Style)Application.Current.Resources["AccentButtonStyle"] };
            save.Click += (_, _) =>
            {
                Execute(Input.SaveRoomCommand, item);
                _context.InvalidateReadinessIssues();
                RefreshList(item.Room.Id);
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

        var delete = new Button { Content = "삭제", Style = (Style)Application.Current.Resources["DangerButtonStyle"] };
        delete.Click += async (_, _) =>
        {
            if (!await ConfirmAsync("삭제 확인", $"강의실 '{Fallback(item.Room.Name, item.Room.Id)}'을 삭제할까요?", "삭제"))
                return;
            Execute(Input.DeleteRoomItemCommand, item);
            _context.InvalidateReadinessIssues();
            RefreshList();
        };
        panel.Children.Add(delete);
        return panel;
    }

    private static Border Surface(UIElement child) =>
        new()
        {
            Background = (Brush)Application.Current.Resources["SurfaceSubtleBrush"],
            BorderBrush = (Brush)Application.Current.Resources["BorderSubtleBrush"],
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(4),
            Padding = new Thickness(12),
            Child = child,
        };

    private static TextBlock SectionTitle(string text) =>
        new()
        {
            Text = text,
            FontSize = 12,
            FontWeight = FontWeights.SemiBold,
            Foreground = (Brush)Application.Current.Resources["InkSecondaryBrush"],
        };

    private static UIElement ReadOnlyValue(string text) =>
        new Border
        {
            Background = (Brush)Application.Current.Resources["SurfaceSubtleBrush"],
            BorderBrush = (Brush)Application.Current.Resources["BorderSubtleBrush"],
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(4),
            Padding = new Thickness(8, 6, 8, 6),
            Child = new TextBlock { Text = text, TextWrapping = TextWrapping.WrapWholeWords },
        };

    private static UIElement ReadOnlyBlock(string text) =>
        new Border
        {
            Background = (Brush)Application.Current.Resources["SurfaceSubtleBrush"],
            BorderBrush = (Brush)Application.Current.Resources["BorderSubtleBrush"],
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(4),
            Padding = new Thickness(10),
            Child = new TextBlock { Text = text, TextWrapping = TextWrapping.WrapWholeWords },
        };

    private static TextBlock StatusText(string text) =>
        new()
        {
            Text = text,
            TextWrapping = TextWrapping.WrapWholeWords,
            Foreground = (Brush)Application.Current.Resources["ErrorBrush"],
            FontSize = 12,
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

    private static void Execute(System.Windows.Input.ICommand command, object? parameter)
    {
        if (command.CanExecute(parameter))
            command.Execute(parameter);
    }

    private static string Fallback(string? value, string fallback) =>
        string.IsNullOrWhiteSpace(value) ? fallback : value;

    private static (int Kind, int Number, string Text) SortNumericFirst(string id) =>
        int.TryParse(id, out var number) ? (0, number, id) : (1, 0, id);

    private void RoomSearchBox_TextChanged(AutoSuggestBox sender, AutoSuggestBoxTextChangedEventArgs args) =>
        RefreshList();

    private void RoomListView_SelectionChanged(object sender, SelectionChangedEventArgs args)
    {
        if (_isRefreshing)
            return;
        SelectedRoomItem = (RoomListView.SelectedItem as RoomListRow)?.Item;
        BuildDetail();
    }

    private void AddRoomButton_Click(object sender, RoutedEventArgs e)
    {
        Input.SelectRoomCommand.Execute(null);
        Input.NewName = NewRoomNameTextBox.Text;
        Execute(Input.AddNewCommand, null);
        NewRoomNameTextBox.Text = "";
        _context.InvalidateReadinessIssues();
        RefreshList();
    }

    private sealed class RoomListRow
    {
        internal RoomItem Item { get; }
        public string Id => Item.Room.Id;
        public string HeaderId => Item.HeaderId;
        public string HeaderName => Item.HeaderName;
        public string HeaderLab => Item.HeaderLab;
        public string HeaderCapacity => Item.HeaderCapacity;

        public RoomListRow(RoomItem item)
        {
            Item = item;
        }
    }
}
