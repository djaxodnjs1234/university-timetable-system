using System.Collections.ObjectModel;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using TimetableScheduler.Controls;
using TimetableScheduler.Services;
using TimetableScheduler.Solver;
using TimetableScheduler.ViewModel.Editors;
using TimetableScheduler.ViewModel.Pages;

namespace TimetableScheduler.Views.Pages;

public sealed partial class ProfessorManagementPage : Page
{
    private static readonly IReadOnlyList<int> ProfessorUnavailablePeriods =
        Constants.Periods.Where(period => period < Constants.FirstNightPeriod).ToList();

    private readonly SchedulerAppContext _context = App.GetRequiredService<SchedulerAppContext>();
    private readonly ObservableCollection<ProfessorListRow> _professorsView = new();
    private bool _isRefreshing;
    private bool _hasRenderedList;
    private long _lastListRevision = -1;
    private string _lastListQuery = "";
    private string? _lastPreferredProfessorId;

    private ProfessorItem? SelectedProfessorItem { get; set; }
    private DataInputViewModel Input => _context.Input;

    public ProfessorManagementPage()
    {
        InitializeComponent();
        ProfessorListView.ItemsSource = _professorsView;
        Input.SelectProfessorCommand.Execute(null);
        RefreshList();
    }

    protected override void OnNavigatedTo(Microsoft.UI.Xaml.Navigation.NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        _context.RefreshInput();
        Input.SelectProfessorCommand.Execute(null);
        RefreshList((e.Parameter as InputEntityNavigationIntent)?.EntityId);
    }

    private void RefreshList(string? preferredProfessorId = null)
    {
        if (_isRefreshing)
            return;

        _isRefreshing = true;
        try
        {
            preferredProfessorId ??= SelectedProfessorItem?.Professor.Id;
            var query = ProfessorSearchBox.Text?.Trim() ?? "";
            var revision = Input.Workspace.Revision;
            if (_hasRenderedList
                && _lastListRevision == revision
                && string.Equals(_lastListQuery, query, StringComparison.Ordinal)
                && string.Equals(_lastPreferredProfessorId, preferredProfessorId, StringComparison.Ordinal))
            {
                return;
            }

            var rows = Input.ProfessorItems
                .Where(item => string.IsNullOrWhiteSpace(query) || ProfessorSearchText(item).Contains(query, StringComparison.CurrentCultureIgnoreCase))
                .OrderBy(item => SortNumericFirst(item.Professor.Id))
                .ToList();

            _professorsView.Clear();
            foreach (var row in rows)
                _professorsView.Add(new ProfessorListRow(row));

            ProfessorTotalMetric.Value = Input.Workspace.Professors.Count.ToString();
            ProfessorUnavailableMetric.Value = Input.Workspace.Professors.Count(professor => professor.UnavailableSlots.Count > 0).ToString();
            ProfessorAssignedMetric.Value = Input.Workspace.Professors.Count(professor =>
                Input.Workspace.Courses.Any(course => string.Equals(course.ProfessorId, professor.Id, StringComparison.Ordinal))).ToString();
            ProfessorCoteachMetric.Value = Input.Workspace.Professors.Count(professor =>
                Input.Workspace.Courses.Any(course => course.CoteachProfs.Contains(professor.Id, StringComparer.Ordinal))).ToString();

            ProfessorEmptyState.Visibility = _professorsView.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
            ProfessorListView.Visibility = _professorsView.Count == 0 ? Visibility.Collapsed : Visibility.Visible;

            var selectedRow = _professorsView.FirstOrDefault(row => string.Equals(row.Id, preferredProfessorId, StringComparison.Ordinal))
                ?? _professorsView.FirstOrDefault();
            SelectedProfessorItem = selectedRow?.Item;
            ProfessorListView.SelectedItem = selectedRow;
            BuildDetail();
            _hasRenderedList = true;
            _lastListRevision = revision;
            _lastListQuery = query;
            _lastPreferredProfessorId = preferredProfessorId;
        }
        finally
        {
            _isRefreshing = false;
        }
    }

    private string ProfessorSearchText(ProfessorItem item)
    {
        var assigned = Input.Workspace.Courses
            .Where(course => string.Equals(course.ProfessorId, item.Professor.Id, StringComparison.Ordinal)
                || course.CoteachProfs.Contains(item.Professor.Id, StringComparer.Ordinal))
            .Select(course => course.Name);
        return string.Join(" ", item.Professor.Id, item.Professor.Name, item.HeaderUnavailableSlots, string.Join(" ", assigned));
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
            ReloadProfessorPreferencesButton.IsEnabled = false;
            DeleteProfessorButton.IsEnabled = false;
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
        SaveProfessorPreferencesButton.IsEnabled = true;
        ReloadProfessorPreferencesButton.IsEnabled = true;
        DeleteProfessorButton.IsEnabled = true;
        LoadProfessorPreferenceMatrix(item.Professor.Id);
    }

    private void LoadProfessorPreferenceMatrix(string professorId)
    {
        ProfessorPreferenceMatrixControl.Load(Input.Workspace.GetProfessorTimePreferences(professorId));
        ProfessorMatrixStatusText.Text = "저장된 시간 상태를 불러왔습니다.";
    }

    private void SaveProfessorPreferencesButton_Click(object sender, RoutedEventArgs e)
    {
        var item = SelectedProfessorItem;
        if (item == null)
            return;
        var records = ProfessorPreferenceMatrixControl.GetRecords(Input.Workspace.ActiveProjectId, item.Professor.Id);
        Input.Workspace.SaveProfessorTimePreferences(item.Professor.Id, records);
        item.Professor.UnavailableSlots = records
            .Where(record => record.State == TimetableScheduler.Data.ProjectInputState.Unavailable)
            .Select(record => new TimetableScheduler.Domain.TimeSlot((int)record.Day, (int)record.Period))
            .ToList();
        Input.Workspace.UpdateProfessor(item.Professor);
        _context.InvalidateReadinessIssues();
        ProfessorMatrixStatusText.Text = "교수 시간 상태를 선택된 프로젝트에 저장했습니다.";
        RefreshList(item.Professor.Id);
    }

    private void ReloadProfessorPreferencesButton_Click(object sender, RoutedEventArgs e)
    {
        if (SelectedProfessorItem is not null)
            LoadProfessorPreferenceMatrix(SelectedProfessorItem.Professor.Id);
    }

    private async void DeleteProfessorButton_Click(object sender, RoutedEventArgs e)
    {
        var item = SelectedProfessorItem;
        if (item == null || !await ConfirmAsync("삭제 확인", $"교수 '{Fallback(item.Professor.Name, item.Professor.Id)}'를 삭제할까요?", "삭제"))
            return;
        Execute(Input.DeleteProfessorItemCommand, item);
        _context.InvalidateReadinessIssues();
        RefreshList();
    }

    private UIElement BuildActionPanel(ProfessorItem item)
    {
        var panel = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        if (!item.IsEditing)
        {
            var edit = new Button { Content = "수정", Style = (Style)Application.Current.Resources["OutlineButtonStyle"] };
            edit.Click += (_, _) =>
            {
                Execute(Input.EditProfessorCommand, item);
                BuildDetail();
            };
            panel.Children.Add(edit);
        }
        else
        {
            var save = new Button { Content = "완료", Style = (Style)Application.Current.Resources["AccentButtonStyle"] };
            save.Click += (_, _) =>
            {
                Execute(Input.SaveProfessorCommand, item);
                _context.InvalidateReadinessIssues();
                RefreshList(item.Professor.Id);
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

        var delete = new Button { Content = "삭제", Style = (Style)Application.Current.Resources["DangerButtonStyle"] };
        delete.Click += async (_, _) =>
        {
            if (!await ConfirmAsync("삭제 확인", $"교수 '{Fallback(item.Professor.Name, item.Professor.Id)}'를 삭제할까요?", "삭제"))
                return;
            Execute(Input.DeleteProfessorItemCommand, item);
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

    private void ProfessorSearchBox_TextChanged(AutoSuggestBox sender, AutoSuggestBoxTextChangedEventArgs args) =>
        RefreshList();

    private void ProfessorListView_SelectionChanged(object sender, SelectionChangedEventArgs args)
    {
        if (_isRefreshing)
            return;
        SelectedProfessorItem = (ProfessorListView.SelectedItem as ProfessorListRow)?.Item;
        BuildDetail();
    }

    private void AddProfessorButton_Click(object sender, RoutedEventArgs e)
    {
        var professorIds = Input.Workspace.Professors
            .Select(professor => professor.Id)
            .ToHashSet(StringComparer.Ordinal);
        Input.SelectProfessorCommand.Execute(null);
        Input.NewName = NewProfessorNameTextBox.Text;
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
        NewProfessorNameTextBox.Text = "";
        _context.InvalidateReadinessIssues();
        RefreshList();
    }

    private sealed class ProfessorListRow
    {
        internal ProfessorItem Item { get; }
        public string Id => Item.Professor.Id;
        public string HeaderId => Item.HeaderId;
        public string HeaderName => Item.HeaderName;
        public string HeaderUnavailableSlots => Item.HeaderUnavailableSlots;

        public ProfessorListRow(ProfessorItem item)
        {
            Item = item;
        }
    }
}
