using System.Collections.ObjectModel;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using TimetableScheduler.Services;

namespace TimetableScheduler.Views.Pages;

public sealed partial class RoomManagementPage : Page
{
    private readonly SchedulerAppContext _context = App.GetRequiredService<SchedulerAppContext>();
    private bool _isInitialized;
    private bool _isApplyingFilters;
    private bool _isRestoringSelection;

    public ObservableCollection<RoomDisplayRow> FilteredRooms { get; } = new();
    public RoomDisplayRow? SelectedRoom { get; private set; }

    public RoomManagementPage()
    {
        InitializeComponent();
        InitializeFilterOptions();
        _isInitialized = true;
        ApplyFilters();
    }

    protected override void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        _context.RefreshWorkspace();
        InitializeFilterOptions();
        ApplyFilters();
    }

    private void InitializeFilterOptions()
    {
        var workspace = _context.Workspace;
        SetOptions(RoomBuildingFilterComboBox, workspace.Rooms.Select(room => new RoomDisplayRow(room).Building).Distinct().OrderBy(text => text));
        SetOptions(RoomTypeFilterComboBox, workspace.Rooms.Select(room => new RoomDisplayRow(room).RoomType).Distinct().OrderBy(text => text));
    }

    private static void SetOptions(ComboBox comboBox, IEnumerable<string> values)
    {
        var selected = (comboBox.SelectedItem as ComboBoxItem)?.Content?.ToString();
        comboBox.Items.Clear();
        comboBox.Items.Add(new ComboBoxItem { Content = "전체" });
        foreach (var value in values.Where(value => !string.IsNullOrWhiteSpace(value)))
            comboBox.Items.Add(new ComboBoxItem { Content = value });
        comboBox.SelectedIndex = 0;

        if (string.IsNullOrWhiteSpace(selected))
            return;

        foreach (var item in comboBox.Items.OfType<ComboBoxItem>())
        {
            if (string.Equals(item.Content?.ToString(), selected, StringComparison.Ordinal))
            {
                comboBox.SelectedItem = item;
                return;
            }
        }
    }

    private string V(ComboBox comboBox) =>
        (comboBox.SelectedItem as ComboBoxItem)?.Content?.ToString() ?? "전체";

    private void ApplyFilters()
    {
        if (!_isInitialized || _isApplyingFilters)
            return;

        try
        {
            _isApplyingFilters = true;
            var previous = SelectedRoom?.Id;
            var rows = _context.Workspace.Rooms.Select(room => new RoomDisplayRow(room)).ToList();
            RoomTotalMetric.Value = rows.Count.ToString();
            RoomEnabledMetric.Value = rows.Count(row => row.IsEnabled).ToString();
            RoomLaboratoryMetric.Value = rows.Count(row => row.IsLaboratory).ToString();
            RoomCapacityMetric.Value = rows.Sum(row => row.Capacity).ToString();
            var minimumCapacity = double.IsNaN(RoomMinimumCapacityNumberBox.Value)
                ? 0
                : (int)Math.Max(0, RoomMinimumCapacityNumberBox.Value);

            var query = rows.Where(row =>
                Contains(row.SearchText, RoomSearchBox.Text)
                && (IsAll(V(RoomBuildingFilterComboBox)) || row.Building == V(RoomBuildingFilterComboBox))
                && (IsAll(V(RoomTypeFilterComboBox)) || row.RoomType == V(RoomTypeFilterComboBox))
                && MatchesBoolean(row.IsEnabled, V(RoomStatusFilterComboBox))
                && MatchesBoolean(row.IsLaboratory, V(RoomLaboratoryFilterComboBox))
                && row.Capacity >= minimumCapacity);

            FilteredRooms.Clear();
            foreach (var row in query.OrderBy(row => row.DisplayName))
                FilteredRooms.Add(row);

            RoomResultCountText.Text = $"전체 {rows.Count}개 중 {FilteredRooms.Count}개 표시";
            var selected = FilteredRooms.FirstOrDefault(row => row.Id == previous)
                ?? FilteredRooms.FirstOrDefault();
            _isRestoringSelection = true;
            SelectedRoom = selected;
            RoomListView.SelectedItem = selected;
            _isRestoringSelection = false;

            RoomListView.Visibility = FilteredRooms.Count == 0
                ? Microsoft.UI.Xaml.Visibility.Collapsed
                : Microsoft.UI.Xaml.Visibility.Visible;
            RoomEmptyState.Visibility = FilteredRooms.Count == 0
                ? Microsoft.UI.Xaml.Visibility.Visible
                : Microsoft.UI.Xaml.Visibility.Collapsed;
            UpdateDetailPanel();
        }
        finally
        {
            _isApplyingFilters = false;
        }
    }

    private void UpdateDetailPanel()
    {
        var row = SelectedRoom;
        RoomDetailSelectionEmptyState.Visibility = row is null
            ? Microsoft.UI.Xaml.Visibility.Visible
            : Microsoft.UI.Xaml.Visibility.Collapsed;
        RoomDetailContentPanel.Visibility = row is null
            ? Microsoft.UI.Xaml.Visibility.Collapsed
            : Microsoft.UI.Xaml.Visibility.Visible;

        if (row is null)
            return;

        RoomDetailName.Text = row.DisplayName;
        RoomDetailInfo.Text =
            $"ID: {row.Id}\n" +
            $"건물: {row.Building}\n" +
            $"유형: {row.RoomType}\n" +
            $"정원: {row.Capacity}명\n" +
            $"실습실: {(row.IsLaboratory ? "예" : "아니오")}\n" +
            $"상태: {row.EnabledStatus}";
    }

    private void ResetFilters()
    {
        RoomSearchBox.Text = "";
        RoomBuildingFilterComboBox.SelectedIndex = 0;
        RoomTypeFilterComboBox.SelectedIndex = 0;
        RoomStatusFilterComboBox.SelectedIndex = 0;
        RoomLaboratoryFilterComboBox.SelectedIndex = 0;
        RoomMinimumCapacityNumberBox.Value = 0;
        ApplyFilters();
    }

    private static bool Contains(string? source, string? query) =>
        string.IsNullOrWhiteSpace(query)
        || source?.Contains(query.Trim(), StringComparison.CurrentCultureIgnoreCase) == true;

    private static bool IsAll(string? value) =>
        string.IsNullOrWhiteSpace(value)
        || value.Contains("전체", StringComparison.CurrentCultureIgnoreCase)
        || value.Contains("모든", StringComparison.CurrentCultureIgnoreCase)
        || value.Equals("all", StringComparison.CurrentCultureIgnoreCase);

    private static bool MatchesBoolean(bool actual, string? option)
    {
        if (IsAll(option))
            return true;

        return option switch
        {
            not null when option.Contains("예", StringComparison.CurrentCultureIgnoreCase)
                || option.Contains("있음", StringComparison.CurrentCultureIgnoreCase)
                || option.Contains("활성", StringComparison.CurrentCultureIgnoreCase) => actual,
            not null when option.Contains("아니오", StringComparison.CurrentCultureIgnoreCase)
                || option.Contains("없음", StringComparison.CurrentCultureIgnoreCase)
                || option.Contains("비활성", StringComparison.CurrentCultureIgnoreCase) => !actual,
            _ => true,
        };
    }

    private void RoomSearchBox_TextChanged(AutoSuggestBox sender, AutoSuggestBoxTextChangedEventArgs args) =>
        ApplyFilters();

    private void Filter_SelectionChanged(object sender, SelectionChangedEventArgs args) =>
        ApplyFilters();

    private void RoomMinimumCapacityNumberBox_ValueChanged(NumberBox sender, NumberBoxValueChangedEventArgs args) =>
        ApplyFilters();

    private void ResetRoomFiltersButton_Click(object sender, Microsoft.UI.Xaml.RoutedEventArgs args) =>
        ResetFilters();

    private void RoomListView_SelectionChanged(object sender, SelectionChangedEventArgs args)
    {
        if (_isApplyingFilters || _isRestoringSelection)
            return;

        SelectedRoom = RoomListView.SelectedItem as RoomDisplayRow;
        UpdateDetailPanel();
    }
}
