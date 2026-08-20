using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using TimetableScheduler.Data;
using TimetableScheduler.ViewModel;

namespace TimetableScheduler.Controls;

public sealed partial class ProfessorPreferenceMatrix : UserControl
{
    public ProfessorPreferenceMatrixModel Model { get; } = new();

    public ProfessorPreferenceMatrix() => InitializeComponent();

    public void Load(IEnumerable<ProfessorTimePreferenceRecord> records) => Model.Load(records);

    public IReadOnlyList<ProfessorTimePreferenceRecord> GetRecords(string projectId, string professorId) =>
        Model.ToRecords(projectId, professorId);

    private void PreferenceCell_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.Tag is ProfessorPreferenceCell cell)
            cell.ToggleUnavailable();
    }
}
