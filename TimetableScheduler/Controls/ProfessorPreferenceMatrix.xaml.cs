using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using TimetableScheduler.Data;
using TimetableScheduler.Domain;
using TimetableScheduler.ViewModel;
using TimetableScheduler.Services;

namespace TimetableScheduler.Controls;

public sealed partial class ProfessorPreferenceMatrix : UserControl
{
    private readonly Dictionary<ProfessorPreferenceCell, Button> _realizedButtons = new();
    private Dictionary<(int Day, int Period), string> _loadedStates = new();

    public ProfessorPreferenceMatrixModel Model { get; } = new();
    public event EventHandler? Changed;

    public ProfessorPreferenceMatrix()
    {
        InitializeComponent();
        ActualThemeChanged += (_, _) =>
        {
            foreach (var (cell, button) in _realizedButtons)
                ApplyStateBrush(button, cell.State);
        };
    }

    public bool HasChanges => Model.Rows.SelectMany(row => row.Cells)
        .Any(cell => _loadedStates.GetValueOrDefault((cell.Day, cell.Period), ProjectInputState.Available) != cell.State);

    public void EnableNightPeriods() => Model.EnableNightPeriods();

    public void Load(IEnumerable<ProfessorTimePreferenceRecord> records)
    {
        Model.Load(records);
        AcceptChanges();
    }

    public void LoadUnavailableSlots(IEnumerable<TimeSlot> slots)
    {
        var unavailable = slots.Select(slot => (slot.Day, slot.Period)).ToHashSet();
        foreach (var cell in Model.Rows.SelectMany(row => row.Cells))
            cell.State = unavailable.Contains((cell.Day, cell.Period))
                ? ProjectInputState.Unavailable : ProjectInputState.Available;
        AcceptChanges();
    }

    public IReadOnlyList<TimeSlot> GetUnavailableSlots() =>
        Model.Rows.SelectMany(row => row.Cells)
            .Where(cell => cell.State == ProjectInputState.Unavailable)
            .Select(cell => new TimeSlot(cell.Day, cell.Period)).ToArray();

    public void AcceptChanges() =>
        _loadedStates = Model.Rows.SelectMany(row => row.Cells)
            .ToDictionary(cell => (cell.Day, cell.Period), cell => cell.State);

    public IReadOnlyList<ProfessorTimePreferenceRecord> GetRecords(string projectId, string professorId) =>
        Model.ToRecords(projectId, professorId);

    private void PreferenceCell_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.Tag is ProfessorPreferenceCell cell)
        {
            cell.ToggleUnavailable();
            Changed?.Invoke(this, EventArgs.Empty);
        }
    }

    private void PreferenceCell_Loaded(object sender, RoutedEventArgs e)
    {
        if (sender is not Button button || button.Tag is not ProfessorPreferenceCell cell)
            return;

        _realizedButtons[cell] = button;
        cell.PropertyChanged -= PreferenceCell_PropertyChanged;
        cell.PropertyChanged += PreferenceCell_PropertyChanged;
        ApplyStateBrush(button, cell.State);
    }

    private void PreferenceCell_Unloaded(object sender, RoutedEventArgs e)
    {
        if (sender is not Button button || button.Tag is not ProfessorPreferenceCell cell)
            return;

        cell.PropertyChanged -= PreferenceCell_PropertyChanged;
        _realizedButtons.Remove(cell);
    }

    private void PreferenceCell_PropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (sender is ProfessorPreferenceCell cell
            && e.PropertyName == nameof(ProfessorPreferenceCell.State)
            && _realizedButtons.TryGetValue(cell, out var button))
        {
            ApplyStateBrush(button, cell.State);
        }
    }

    private static void ApplyStateBrush(Button button, string state)
    {
        var resourceKey = state switch
        {
            ProjectInputState.Unavailable => "ProfessorUnavailableBrush",
            _ => "ProfessorAvailableBrush",
        };
        button.Background = ThemeBrushes.Get(button, resourceKey);
        button.Foreground = state == ProjectInputState.Unavailable
            ? new SolidColorBrush(Microsoft.UI.Colors.White)
            : ThemeBrushes.Get(button, "InkBrush");
    }
}
