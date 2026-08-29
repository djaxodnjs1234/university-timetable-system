using CommunityToolkit.Mvvm.ComponentModel;
using TimetableScheduler.Data;

namespace TimetableScheduler.ViewModel;

public static class ProjectInputMatrix
{
    public static readonly string[] DayNames = { "월", "화", "수", "목", "금" };
    public static readonly IReadOnlyList<int> Periods = Enumerable.Range(1, 9).ToArray();
}

public sealed partial class ProfessorPreferenceCell : ObservableObject
{
    public int Day { get; }
    public int Period { get; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(StateLabel))]
    [NotifyPropertyChangedFor(nameof(Tooltip))]
    private string state = ProjectInputState.Available;

    public string StateLabel => State switch
    {
        ProjectInputState.Preferred => "선호",
        ProjectInputState.Discouraged => "회피",
        ProjectInputState.Unavailable => "불가",
        _ => "가능",
    };

    public string Tooltip => $"{ProjectInputMatrix.DayNames[Day]}요일 {Period}교시: {StateLabel}. 선택하면 가능 → 선호 → 회피 → 불가 순서로 변경합니다.";

    public ProfessorPreferenceCell(int day, int period) => (Day, Period) = (day, period);

    public void ToggleUnavailable() =>
        State = State switch
        {
            ProjectInputState.Available => ProjectInputState.Preferred,
            ProjectInputState.Preferred => ProjectInputState.Discouraged,
            ProjectInputState.Discouraged => ProjectInputState.Unavailable,
            _ => ProjectInputState.Available,
        };
}

public sealed class ProfessorPreferenceRow
{
    public int Period { get; }
    public string PeriodLabel => $"{Period}교시";
    public IReadOnlyList<ProfessorPreferenceCell> Cells { get; }

    public ProfessorPreferenceRow(int period) =>
        (Period, Cells) = (period, Enumerable.Range(0, ProjectInputMatrix.DayNames.Length)
            .Select(day => new ProfessorPreferenceCell(day, period)).ToArray());
}

public sealed class ProfessorPreferenceMatrixModel
{
    public IReadOnlyList<ProfessorPreferenceRow> Rows { get; } =
        ProjectInputMatrix.Periods.Select(period => new ProfessorPreferenceRow(period)).ToArray();

    public void Load(IEnumerable<ProfessorTimePreferenceRecord> records)
    {
        var values = records.ToDictionary(row => ((int)row.Day, (int)row.Period), row => row.State);
        foreach (var cell in Rows.SelectMany(row => row.Cells))
            cell.State = values.GetValueOrDefault((cell.Day, cell.Period), ProjectInputState.Available);
    }

    public IReadOnlyList<ProfessorTimePreferenceRecord> ToRecords(string projectId, string professorId) =>
        Rows.SelectMany(row => row.Cells)
            .Select(cell => new ProfessorTimePreferenceRecord(projectId, professorId, cell.Day, cell.Period, cell.State))
            .ToArray();
}

public sealed partial class RoomAvailabilityCell : ObservableObject
{
    public int Day { get; }
    public int Period { get; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(StateLabel))]
    [NotifyPropertyChangedFor(nameof(Tooltip))]
    private bool isAvailable = true;

    [ObservableProperty]
    private string unavailableReason = "";

    public string StateLabel => IsAvailable ? "✓ 가능" : "× 불가";
    public string Tooltip => $"{ProjectInputMatrix.DayNames[Day]}요일 {Period}교시: {StateLabel}. 선택하면 사용 가능 여부를 변경합니다.";

    public RoomAvailabilityCell(int day, int period) => (Day, Period) = (day, period);

    public void Toggle()
    {
        IsAvailable = !IsAvailable;
        if (IsAvailable)
            UnavailableReason = "";
    }
}

public sealed class RoomAvailabilityRow
{
    public int Period { get; }
    public string PeriodLabel => $"{Period}교시";
    public IReadOnlyList<RoomAvailabilityCell> Cells { get; }

    public RoomAvailabilityRow(int period) =>
        (Period, Cells) = (period, Enumerable.Range(0, ProjectInputMatrix.DayNames.Length)
            .Select(day => new RoomAvailabilityCell(day, period)).ToArray());
}

public sealed class RoomAvailabilityMatrixModel
{
    public IReadOnlyList<RoomAvailabilityRow> Rows { get; } =
        ProjectInputMatrix.Periods.Select(period => new RoomAvailabilityRow(period)).ToArray();

    public void Load(IEnumerable<RoomAvailabilityRecord> records)
    {
        var values = records.ToDictionary(row => ((int)row.Day, (int)row.Period));
        foreach (var cell in Rows.SelectMany(row => row.Cells))
        {
            var value = values.GetValueOrDefault((cell.Day, cell.Period));
            cell.IsAvailable = value?.IsAvailable ?? true;
            cell.UnavailableReason = value?.UnavailableReason ?? "";
        }
    }

    public IReadOnlyList<RoomAvailabilityRecord> ToRecords(string projectId, string roomId) =>
        Rows.SelectMany(row => row.Cells)
            .Select(cell => new RoomAvailabilityRecord(
                projectId,
                roomId,
                cell.Day,
                cell.Period,
                cell.IsAvailable,
                cell.IsAvailable ? null : string.IsNullOrWhiteSpace(cell.UnavailableReason) ? null : cell.UnavailableReason.Trim()))
            .ToArray();
}
