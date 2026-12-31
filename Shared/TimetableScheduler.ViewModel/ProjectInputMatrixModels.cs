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

    public string StateLabel => State == ProjectInputState.Unavailable ? "불가" : "가능";

    public string Tooltip => $"{ProjectInputMatrix.DayNames[Day]}요일 {Period}교시: {StateLabel}. 선택하면 가능과 불가가 전환됩니다.";

    public ProfessorPreferenceCell(int day, int period) => (Day, Period) = (day, period);

    public void ToggleUnavailable() =>
        State = State == ProjectInputState.Unavailable
            ? ProjectInputState.Available
            : ProjectInputState.Unavailable;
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
    public System.Collections.ObjectModel.ObservableCollection<ProfessorPreferenceRow> Rows { get; } =
        new(ProjectInputMatrix.Periods.Select(period => new ProfessorPreferenceRow(period)));

    public void EnableNightPeriods()
    {
        foreach (var period in Enumerable.Range(10, 4))
            if (!Rows.Any(row => row.Period == period))
                Rows.Add(new ProfessorPreferenceRow(period));
    }

    public void Load(IEnumerable<ProfessorTimePreferenceRecord> records)
    {
        var values = records.ToDictionary(row => ((int)row.Day, (int)row.Period), row => row.State);
        foreach (var cell in Rows.SelectMany(row => row.Cells))
            cell.State = values.GetValueOrDefault((cell.Day, cell.Period), ProjectInputState.Available)
                == ProjectInputState.Unavailable
                    ? ProjectInputState.Unavailable
                    : ProjectInputState.Available;
    }

    public IReadOnlyList<ProfessorTimePreferenceRecord> ToRecords(string projectId, string professorId) =>
        Rows.SelectMany(row => row.Cells)
            .Select(cell => new ProfessorTimePreferenceRecord(projectId, professorId, cell.Day, cell.Period, cell.State))
            .ToArray();
}
