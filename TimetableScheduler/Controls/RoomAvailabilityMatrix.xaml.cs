using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using TimetableScheduler.Data;
using TimetableScheduler.ViewModel;

namespace TimetableScheduler.Controls;

public sealed partial class RoomAvailabilityMatrix : UserControl
{
    private bool _isLoadingReason;
    private RoomAvailabilityCell? _selectedCell;
    public RoomAvailabilityMatrixModel Model { get; } = new();

    public RoomAvailabilityMatrix() => InitializeComponent();

    public void Load(IEnumerable<RoomAvailabilityRecord> records)
    {
        Model.Load(records);
        SelectCell(null);
    }

    public IReadOnlyList<RoomAvailabilityRecord> GetRecords(string projectId, string roomId) =>
        Model.ToRecords(projectId, roomId);

    private void AvailabilityCell_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.Tag is not RoomAvailabilityCell cell)
            return;
        cell.Toggle();
        SelectCell(cell.IsAvailable ? null : cell);
    }

    private void SelectCell(RoomAvailabilityCell? cell)
    {
        _selectedCell = cell;
        _isLoadingReason = true;
        UnavailableReasonTextBox.IsEnabled = cell is not null;
        UnavailableReasonTextBox.Text = cell?.UnavailableReason ?? "";
        ReasonSelectionText.Text = cell is null
            ? "불가 셀을 선택하면 사유를 입력할 수 있습니다."
            : $"{ProjectInputMatrix.DayNames[cell.Day]}요일 {cell.Period}교시 사용 불가 사유";
        _isLoadingReason = false;
    }

    private void UnavailableReasonTextBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (!_isLoadingReason && _selectedCell is not null)
            _selectedCell.UnavailableReason = UnavailableReasonTextBox.Text;
    }
}
