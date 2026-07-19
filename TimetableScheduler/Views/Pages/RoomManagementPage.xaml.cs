using System.Collections.ObjectModel;
using System.Linq;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using TimetableScheduler.Services;
using TimetableScheduler.Utilities;

namespace TimetableScheduler.Views.Pages;

public sealed partial class RoomManagementPage : Page
{
    private readonly SchedulerAppContext _context;
    private bool _isInitialized;
    private bool _isApplyingFilters;
    private bool _isRestoringSelection;

    public ObservableCollection<RoomDisplayRow> FilteredRooms { get; } = new();
    public RoomDisplayRow? SelectedRoom { get; private set; }

    public RoomManagementPage()
    {
        InitializeComponent();
        _context = App.GetRequiredService<SchedulerAppContext>();
        InitializeFilterOptions();
        _isInitialized = true;
        ApplyFilters();
    }

    private void InitializeFilterOptions()
    {
        FillCombo(RoomBuildingFilterComboBox, new[] { "-" });
        FillCombo(RoomTypeFilterComboBox, _context.Workspace.Rooms
            .Select(room => room.IsLab ? "실습실" : "일반")
            .Distinct()
            .OrderBy(value => value));
    }

    private static void FillCombo(ComboBox comboBox, IEnumerable<string> values)
    {
        comboBox.Items.Clear();
        comboBox.Items.Add(new ComboBoxItem { Content = "전체" });
        foreach (var value in values)
            comboBox.Items.Add(new ComboBoxItem { Content = value });
        comboBox.SelectedIndex = 0;
    }

    private static string ValueOf(ComboBox comboBox) =>
        (comboBox.SelectedItem as ComboBoxItem)?.Content?.ToString() ?? "전체";

    private void ApplyFilters()
    {
        if (!_isInitialized || _isApplyingFilters)
            return;

        try
        {
            _isApplyingFilters = true;
            _context.RefreshInput();

            var previousId = SelectedRoom?.Id;
            var minimumCapacity = double.IsNaN(RoomMinimumCapacityNumberBox.Value) || RoomMinimumCapacityNumberBox.Value <= 0
                ? 0
                : RoomMinimumCapacityNumberBox.Value;

            var rows = _context.Workspace.Rooms
                .Select(room => new RoomDisplayRow(room))
                .Where(row => MatchesFilters(row, minimumCapacity))
                .OrderBy(row => row.DisplayName)
                .ToList();

            FilteredRooms.Clear();
            foreach (var row in rows)
                FilteredRooms.Add(row);

            RoomResultCountText.Text = $"전체 {_context.Workspace.Rooms.Count}개 중 {FilteredRooms.Count}개 표시";

            var selected = FilteredRooms.FirstOrDefault(row => row.Id == previousId) ?? FilteredRooms.FirstOrDefault();
            _isRestoringSelection = true;
            SelectedRoom = selected;
            RoomListView.SelectedItem = selected;
            _isRestoringSelection = false;

            RoomListView.Visibility = FilteredRooms.Count == 0 ? Visibility.Collapsed : Visibility.Visible;
            RoomEmptyState.Visibility = FilteredRooms.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
            UpdateDetailPanel();
        }
        finally
        {
            _isApplyingFilters = false;
        }
    }

    private bool MatchesFilters(RoomDisplayRow row, double minimumCapacity)
    {
        return MockFilterHelper.ContainsIgnoreCase(row.SearchText, RoomSearchBox.Text)
            && (MockFilterHelper.IsAllOption(ValueOf(RoomBuildingFilterComboBox)) || row.Building == ValueOf(RoomBuildingFilterComboBox))
            && (MockFilterHelper.IsAllOption(ValueOf(RoomTypeFilterComboBox)) || row.RoomType == ValueOf(RoomTypeFilterComboBox))
            && MockFilterHelper.MatchesBooleanOption(row.IsEnabled, ValueOf(RoomStatusFilterComboBox))
            && MockFilterHelper.MatchesBooleanOption(row.IsLaboratory, ValueOf(RoomLaboratoryFilterComboBox))
            && row.Capacity >= minimumCapacity;
    }

    private void UpdateDetailPanel()
    {
        var row = SelectedRoom;
        RoomDetailSelectionEmptyState.Visibility = row is null ? Visibility.Visible : Visibility.Collapsed;
        RoomDetailContentPanel.Visibility = row is null ? Visibility.Collapsed : Visibility.Visible;

        if (row is null)
            return;

        RoomDetailName.Text = row.DisplayName;
        RoomDetailInfo.Text =
            $"ID: {row.Id}\n" +
            $"{row.RoomType} · 정원 {row.Capacity}명\n" +
            $"사용: 가능 · 실습실: {(row.IsLaboratory ? "예" : "아니오")}\n" +
            $"Excel 가져오기: {(row.Source.IsImportedFromExcel ? "예" : "아니오")}";
    }

    private void ResetFilters()
    {
        RoomSearchBox.Text = "";
        foreach (var comboBox in new[]
        {
            RoomBuildingFilterComboBox,
            RoomTypeFilterComboBox,
            RoomStatusFilterComboBox,
            RoomLaboratoryFilterComboBox
        })
        {
            comboBox.SelectedIndex = 0;
        }

        RoomMinimumCapacityNumberBox.Value = double.NaN;
        ApplyFilters();
    }

    private void RoomSearchBox_TextChanged(AutoSuggestBox sender, AutoSuggestBoxTextChangedEventArgs args) => ApplyFilters();
    private void Filter_SelectionChanged(object sender, SelectionChangedEventArgs args) => ApplyFilters();
    private void RoomMinimumCapacityNumberBox_ValueChanged(NumberBox sender, NumberBoxValueChangedEventArgs args) => ApplyFilters();
    private void ResetRoomFiltersButton_Click(object sender, RoutedEventArgs args) => ResetFilters();

    private void RoomListView_SelectionChanged(object sender, SelectionChangedEventArgs args)
    {
        if (_isApplyingFilters || _isRestoringSelection)
            return;

        SelectedRoom = RoomListView.SelectedItem as RoomDisplayRow;
        UpdateDetailPanel();
    }

    protected override void OnNavigatedTo(NavigationEventArgs args)
    {
        base.OnNavigatedTo(args);
        InitializeFilterOptions();
        ApplyFilters();
    }
}
