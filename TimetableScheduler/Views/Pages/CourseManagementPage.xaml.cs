using System.Collections.ObjectModel;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using TimetableScheduler.Controls;
using TimetableScheduler.Domain;
using TimetableScheduler.Services;
using TimetableScheduler.ViewModel;
using TimetableScheduler.ViewModel.Editors;
using TimetableScheduler.ViewModel.Pages;

namespace TimetableScheduler.Views.Pages;

public sealed partial class CourseManagementPage : Page
{
    private readonly SchedulerAppContext _context = App.GetRequiredService<SchedulerAppContext>();
    private readonly List<CheckListItem> _unavailableRoomItems = new();
    private readonly List<CheckListItem> _fixedRoomItems = new();
    private bool _isRefreshing;
    private bool _isBuildingDetail;
    private bool _hasRenderedList;
    private bool _returnToReadiness;
    private long _lastListRevision = -1;
    private string? _lastPreferredBaseId;
    private FixedSlotEditorControl? _fixedSlotEditor;

    private ObservableCollection<CourseGroupListRow> CourseGroupsView { get; } = new();
    private CourseGroupItem? SelectedCourseGroup { get; set; }

    private DataInputViewModel Input => _context.Input;

    public CourseManagementPage()
    {
        InitializeComponent();
        CourseListView.ItemsSource = CourseGroupsView;
        Input.SelectCourseCommand.Execute(null);
        RefreshList();
    }

    protected override void OnNavigatedTo(Microsoft.UI.Xaml.Navigation.NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        _returnToReadiness = e.Parameter is InputManagementRequest { ReturnToReadiness: true };
        CompleteInputButton.Visibility = _context.IsTimetableCreationWorkflowActive ? Visibility.Visible : Visibility.Collapsed;
        _context.RefreshInput();
        Input.SelectCourseCommand.Execute(null);
        RefreshList();
    }

    private void RefreshList(string? preferredBaseId = null, bool force = false)
    {
        if (_isRefreshing)
            return;

        _isRefreshing = true;
        try
        {
            preferredBaseId ??= SelectedCourseGroup?.BaseId;
            var revision = Input.Workspace.Revision;
            if (!force
                && _hasRenderedList
                && _lastListRevision == revision
                && string.Equals(_lastPreferredBaseId, preferredBaseId, StringComparison.Ordinal))
            {
                return;
            }

            var rows = Input.CourseGroups
                .OrderBy(item => SortNumericFirst(item.BaseId))
                .ToList();

            CourseGroupsView.Clear();
            foreach (var row in rows)
                CourseGroupsView.Add(new CourseGroupListRow(row));

            CourseEmptyState.Visibility = CourseGroupsView.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
            CourseListView.Visibility = CourseGroupsView.Count == 0 ? Visibility.Collapsed : Visibility.Visible;

            var selectedRow = CourseGroupsView.FirstOrDefault(row => string.Equals(row.BaseId, preferredBaseId, StringComparison.Ordinal))
                ?? CourseGroupsView.FirstOrDefault();
            SelectedCourseGroup = selectedRow?.Item;
            CourseListView.SelectedItem = selectedRow;
            BuildDetail();
            _hasRenderedList = true;
            _lastListRevision = revision;
            _lastPreferredBaseId = preferredBaseId;
        }
        finally
        {
            _isRefreshing = false;
        }
    }

    private void BuildDetail()
    {
        _isBuildingDetail = true;
        _fixedSlotEditor = null;
        _unavailableRoomItems.Clear();
        _fixedRoomItems.Clear();
        CourseDetailEditorPanel.Children.Clear();

        try
        {
            var item = SelectedCourseGroup;
            if (item == null || item.Sections.Count == 0)
            {
                CourseDetailEditorPanel.Children.Add(new TextBlock
                {
                    Text = "목록에서 교과목을 선택하세요.",
                    Style = (Style)Application.Current.Resources["BodyTextStyle"],
                });
                return;
            }

            var rep = item.Sections[0];
            CourseDetailEditorPanel.Children.Add(SectionTitle("교과목 상세"));
            CourseDetailEditorPanel.Children.Add(new TextBlock
            {
                Text = $"{item.HeaderCode}  {item.HeaderName}",
                Style = (Style)Application.Current.Resources["BodyStrongTextStyle"],
                TextWrapping = TextWrapping.WrapWholeWords,
            });
            CourseDetailEditorPanel.Children.Add(ReadOnlyBlock(
                $"분반: {item.HeaderSectionInfo} / 교수: {Fallback(item.HeaderProfessor)} / 블럭: {Fallback(item.HeaderBlockStructure)}\n" +
                $"공동강의: {Fallback(item.HeaderCoteachProfessors)}\n" +
                $"불가 강의실: {Fallback(item.HeaderUnavailableRooms)}\n" +
                $"고정 강의실: {Fallback(item.HeaderFixedRooms)}\n" +
                $"고정 시간: {Fallback(item.HeaderFixedTimes)}"));

            CourseDetailEditorPanel.Children.Add(BuildSectionCountPanel(item));
            CourseDetailEditorPanel.Children.Add(BuildBasicPanel(item, rep));
            CourseDetailEditorPanel.Children.Add(BuildOperationPanel(item));
            CourseDetailEditorPanel.Children.Add(BuildActionPanel(item));

            if (!string.IsNullOrWhiteSpace(Input.StatusMessage))
                CourseDetailEditorPanel.Children.Add(StatusText(Input.StatusMessage));
        }
        finally
        {
            _isBuildingDetail = false;
        }
    }

    private UIElement BuildSectionCountPanel(CourseGroupItem item)
    {
        var panel = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        panel.Children.Add(new TextBlock
        {
            Text = "분반 수",
            FontSize = 12,
            FontWeight = FontWeights.SemiBold,
            VerticalAlignment = VerticalAlignment.Center,
        });
        panel.Children.Add(new TextBlock
        {
            Text = item.Sections.Count.ToString(),
            VerticalAlignment = VerticalAlignment.Center,
        });
        var add = new Button { Content = "+", Style = (Style)Application.Current.Resources["OutlineButtonStyle"] };
        add.Click += (_, _) =>
        {
            Execute(Input.AddSectionCommand, item);
            _context.InvalidateReadinessIssues();
            RefreshList(item.BaseId);
        };
        var remove = new Button { Content = "-", Style = (Style)Application.Current.Resources["OutlineButtonStyle"] };
        remove.Click += async (_, _) =>
        {
            if (item.Sections.Count <= 1)
                return;
            if (!await ConfirmAsync("분반 삭제", "마지막 분반을 삭제할까요?", "삭제"))
                return;
            Execute(Input.RemoveSectionCommand, item);
            _context.InvalidateReadinessIssues();
            RefreshList(item.BaseId);
        };
        panel.Children.Add(add);
        panel.Children.Add(remove);
        return Surface(panel);
    }

    private UIElement BuildBasicPanel(CourseGroupItem item, Course rep)
    {
        var panel = new StackPanel { Spacing = 10 };
        panel.Children.Add(SectionTitle("기본 정보"));

        var fields = new Grid { ColumnSpacing = 10, RowSpacing = 8 };
        for (var i = 0; i < 4; i++)
            fields.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        fields.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        fields.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        AddField(fields, "이름", ReadOnlyValue(rep.Name), 0, 0);
        AddField(fields, "학년", item.IsEditing ? GradeCombo(rep) : ReadOnlyValue(AcademicLevels.DisplayName(rep.Grade)), 0, 1);
        AddField(fields, "주당 시수", item.IsEditing ? HoursCombo(item, rep) : ReadOnlyValue(rep.HoursPerWeek.ToString()), 0, 2);
        AddField(fields, "유형", item.IsEditing ? CourseTypeCombo(rep) : ReadOnlyValue(rep.CourseType), 0, 3);
        AddField(fields, "학교 고정", item.IsEditing ? SchoolFixedCheck(item, rep) : ReadOnlyValue(rep.IsSchoolFixed ? "예" : "아니오"), 1, 0);
        AddField(fields, "적용 범위", item.IsEditing ? SchoolFixedTargetCombo(rep) : ReadOnlyValue(SchoolFixedTimePolicy.ScopeDisplayName(rep.SchoolFixedTargetGrade)), 1, 1);
        AddField(fields, "블럭구조", item.IsEditing ? BlockStructureCombo(item, rep) : ReadOnlyValue(item.ReadOnlyBlockStructure), 1, 2);
        AddField(fields, "상태", ReadOnlyValue(item.IsImportedFromExcel ? "Excel 가져옴" : "수동 입력"), 1, 3);

        panel.Children.Add(fields);
        return Surface(panel);
    }

    private UIElement BuildOperationPanel(CourseGroupItem item)
    {
        var panel = new StackPanel { Spacing = 10 };
        panel.Children.Add(SectionTitle("운영 정보"));

        if (!item.IsEditing)
        {
            panel.Children.Add(ReadOnlyBlock(
                $"분반별 교수: {item.ReadOnlyProfessor}\n" +
                $"공동강의 교수: {item.ReadOnlyCoteachProfessors}\n" +
                $"불가 강의실: {item.ReadOnlyUnavailableRooms}\n" +
                $"고정 강의실: {item.ReadOnlyFixedRooms}\n" +
                $"시간 고정: {item.ReadOnlyFixedTimes}"));
            return Surface(panel);
        }

        panel.Children.Add(SectionTitle("분반별 교수"));
        var sections = new StackPanel { Spacing = 6 };
        foreach (var section in item.Sections.OrderBy(section => section.Section))
            sections.Children.Add(BuildSectionProfessorRow(section, item.Sections[0].IsSchoolFixed));
        panel.Children.Add(sections);

        panel.Children.Add(SectionTitle("공동강의 교수"));
        var coteachPicker = new CheckListPickerControl();
        coteachPicker.SetItems(CheckListBinder.Bind(
            Input.Workspace.Professors.ToList(),
            professor => professor.Id,
            professor => professor.Name,
            item.Sections[0].CoteachProfs));
        coteachPicker.IsEnabled = !item.Sections[0].IsSchoolFixed;
        panel.Children.Add(coteachPicker);

        panel.Children.Add(BuildUnavailableRoomHeader(item));
        var unavailablePicker = new CheckListPickerControl();
        var fixedItems = _fixedRoomItems;
        _unavailableRoomItems.AddRange(CheckListBinder.Bind(
            Input.Workspace.Rooms.ToList(),
            room => room.Id,
            RoomDisplayLabel,
            item.Sections[0].UnavailableRooms,
            (id, isChecked) =>
            {
                if (!isChecked)
                    return;
                var fixedItem = fixedItems.FirstOrDefault(entry => entry.Id == id);
                if (fixedItem != null)
                    fixedItem.IsChecked = false;
            }));
        SetItemsEnabled(_unavailableRoomItems, !item.Sections[0].IsSchoolFixed);
        unavailablePicker.SetItems(_unavailableRoomItems);
        panel.Children.Add(unavailablePicker);

        panel.Children.Add(SectionTitle("강의실 (다중 선택 가능)"));
        var fixedPicker = new CheckListPickerControl();
        _fixedRoomItems.AddRange(CheckListBinder.Bind(
            Input.Workspace.Rooms.ToList(),
            room => room.Id,
            RoomDisplayLabel,
            item.Sections[0].FixedRooms,
            (id, isChecked) =>
            {
                if (!isChecked)
                    return;
                var unavailableItem = _unavailableRoomItems.FirstOrDefault(entry => entry.Id == id);
                if (unavailableItem != null)
                    unavailableItem.IsChecked = false;
            }));
        SetItemsEnabled(_fixedRoomItems, !item.Sections[0].IsSchoolFixed);
        fixedPicker.SetItems(_fixedRoomItems);
        panel.Children.Add(fixedPicker);

        var fixedCheck = new CheckBox
        {
            Content = "시간 고정",
            IsChecked = item.Sections[0].IsFixed,
            FontWeight = FontWeights.SemiBold,
            Margin = new Thickness(0, 6, 0, 0),
        };
        fixedCheck.Checked += (_, _) => ToggleFixedTime(item, true);
        fixedCheck.Unchecked += (_, _) => ToggleFixedTime(item, false);
        panel.Children.Add(fixedCheck);

        _fixedSlotEditor = new FixedSlotEditorControl();
        _fixedSlotEditor.SetEditor(item.FixedSlotEditor);
        panel.Children.Add(_fixedSlotEditor);
        return Surface(panel);
    }

    private UIElement BuildUnavailableRoomHeader(CourseGroupItem item)
    {
        var panel = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6 };
        panel.Children.Add(SectionTitle("불가 강의실"));
        var enabled = !item.Sections[0].IsSchoolFixed;
        panel.Children.Add(QuickRoomButton("실습실", enabled, room => room.IsLab));
        panel.Children.Add(QuickRoomButton("비실습실", enabled, room => !room.IsLab));
        panel.Children.Add(QuickRoomButton("전체 해제", enabled, null));
        return panel;
    }

    private Button QuickRoomButton(string label, bool enabled, Func<Room, bool>? includeRoom)
    {
        var button = new Button
        {
            Content = label,
            IsEnabled = enabled,
            Style = (Style)Application.Current.Resources["OutlineButtonStyle"],
        };
        button.Click += (_, _) =>
        {
            foreach (var entry in _unavailableRoomItems)
            {
                if (includeRoom == null)
                {
                    entry.IsChecked = false;
                    continue;
                }

                var room = Input.Workspace.Rooms.FirstOrDefault(room => room.Id == entry.Id);
                if (room != null && includeRoom(room))
                    entry.IsChecked = true;
            }
        };
        return button;
    }

    private UIElement BuildActionPanel(CourseGroupItem item)
    {
        var panel = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        if (!item.IsEditing)
        {
            var edit = new Button { Content = "수정", Style = (Style)Application.Current.Resources["OutlineButtonStyle"] };
            edit.Click += (_, _) =>
            {
                Execute(Input.EditCourseCommand, item);
                BuildDetail();
            };
            panel.Children.Add(edit);
        }
        else
        {
            var save = new Button { Content = "완료", Style = (Style)Application.Current.Resources["OutlineButtonStyle"] };
            save.Click += async (_, _) => await SaveCourseAsync(item);
            var cancel = new Button { Content = "취소", Style = (Style)Application.Current.Resources["DangerButtonStyle"] };
            cancel.Click += (_, _) =>
            {
                Execute(Input.CancelGroupCommand, item);
                RefreshList(item.BaseId, force: true);
            };
            panel.Children.Add(save);
            panel.Children.Add(cancel);
        }

        if (!item.IsEditing)
        {
            var delete = new Button { Content = "삭제", Style = (Style)Application.Current.Resources["DangerButtonStyle"] };
            delete.Click += async (_, _) => await DeleteCourseAsync(item);
            panel.Children.Add(delete);
        }
        return panel;
    }

    private async Task SaveCourseAsync(CourseGroupItem item)
    {
        try
        {
            var rep = item.Sections[0];
            _fixedSlotEditor?.Editor?.ApplyTo(item);
            if (rep.BlockStructure.Count > 0 && rep.BlockStructure.Sum() != rep.HoursPerWeek)
            {
                await ShowMessageAsync("저장 불가", $"블럭구조 합계({rep.BlockStructure.Sum()})가 주당 수업시간({rep.HoursPerWeek})과 일치하지 않습니다.");
                return;
            }

            var professorConflict = InputConflictValidator.FindProfessorUnavailableConflict(
                item.Sections,
                Input.Workspace.Professors);
            if (professorConflict is not null)
            {
                await ShowMessageAsync("저장 불가", professorConflict);
                return;
            }

            foreach (var roomId in item.Sections
                         .SelectMany(section => section.FixedRooms)
                         .Distinct(StringComparer.Ordinal))
            {
                var room = Input.Workspace.Rooms.FirstOrDefault(candidate =>
                    string.Equals(candidate.Id, roomId, StringComparison.Ordinal));
                if (room is null)
                    continue;

            }

            var schoolFixedOverlap = Input.FindSchoolFixedTimeOverlapWarning(item);
            if (schoolFixedOverlap != null)
            {
                var sectionText = schoolFixedOverlap.ExistingSection > 0 ? $" ({SectionLetter(schoolFixedOverlap.ExistingSection)}분반)" : "";
                var message =
                    $"선택한 고정 시간이 학교 고정 시간과 겹칩니다.\n" +
                    $"겹치는 시간: {DayName(schoolFixedOverlap.Day)} {schoolFixedOverlap.Period}교시\n" +
                    $"겹치는 과목: {schoolFixedOverlap.ExistingCourseName}{sectionText}\n\n그래도 저장할까요?";
                if (!await ConfirmAsync("저장 확인", message, "저장"))
                    return;
            }

            Execute(item.IsFixedIndividual ? Input.SaveSectionCommand : Input.SaveGroupCommand, item);
            _context.InvalidateReadinessIssues();
            if (item.IsEditing && !string.IsNullOrWhiteSpace(Input.StatusMessage))
                await ShowMessageAsync("저장 불가", Input.StatusMessage);
            RefreshList(item.BaseId);
        }
        catch (Exception ex)
        {
            await ShowMessageAsync("저장 실패", $"알 수 없는 이유로 교과목을 저장할 수 없습니다.\n상세: {ex.Message}");
        }
    }

    private async Task DeleteCourseAsync(CourseGroupItem item)
    {
        var impact = Input.PreviewCourseDeletion(item);
        var impactText = impact == null
            ? ""
            : $"\n\n시간표 배정 {impact.TimetableAssignmentCount}개, 수동 Cross {impact.ManualCrossLinkCount}개, 관련 조건 {impact.RelatedConstraintCount}개도 함께 정리됩니다.";
        if (!await ConfirmAsync("삭제 확인", $"교과목 '{Fallback(item.HeaderName, item.BaseId)}'을 삭제할까요?{impactText}", "삭제"))
            return;

        Execute(item.IsFixedIndividual ? Input.DeleteSectionCommand : Input.DeleteGroupCommand, item);
        _context.InvalidateReadinessIssues();
        RefreshList();
    }

    private UIElement BuildSectionProfessorRow(Course section, bool isSchoolFixed)
    {
        var grid = new Grid { ColumnSpacing = 8 };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(64) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(200) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(90) });

        grid.Children.Add(new TextBlock
        {
            Text = $"{section.SectionLabel}분반",
            VerticalAlignment = VerticalAlignment.Center,
        });

        var professorCombo = new ComboBox
        {
            ItemsSource = Input.Workspace.Professors,
            DisplayMemberPath = nameof(Professor.Name),
            SelectedValuePath = nameof(Professor.Id),
            SelectedValue = section.ProfessorId,
            IsEnabled = !isSchoolFixed,
            MinWidth = 180,
        };
        professorCombo.SelectionChanged += (_, _) =>
        {
            if (!_isBuildingDetail && professorCombo.SelectedValue is string professorId)
                section.ProfessorId = professorId;
        };
        Grid.SetColumn(professorCombo, 1);
        grid.Children.Add(professorCombo);

        var enrollmentLabel = new TextBlock
        {
            Text = "수강 인원",
            VerticalAlignment = VerticalAlignment.Center,
        };
        Grid.SetColumn(enrollmentLabel, 2);
        grid.Children.Add(enrollmentLabel);

        var enrollmentBox = new TextBox
        {
            Text = section.ExpectedEnrollment?.ToString() ?? "",
            IsEnabled = !isSchoolFixed,
        };
        enrollmentBox.TextChanged += (_, _) =>
        {
            if (_isBuildingDetail)
                return;
            section.ExpectedEnrollment = int.TryParse(enrollmentBox.Text, out var value) ? value : null;
        };
        Grid.SetColumn(enrollmentBox, 3);
        grid.Children.Add(enrollmentBox);
        return grid;
    }

    private ComboBox GradeCombo(Course rep)
    {
        var combo = new ComboBox
        {
            ItemsSource = Input.GradeOptions,
            DisplayMemberPath = nameof(AcademicLevel.DisplayName),
            SelectedValuePath = nameof(AcademicLevel.Grade),
            SelectedValue = rep.Grade,
            IsEnabled = !rep.IsSchoolFixed,
        };
        combo.SelectionChanged += (_, _) =>
        {
            if (!_isBuildingDetail && combo.SelectedValue is int grade)
                rep.Grade = grade;
        };
        return combo;
    }

    private ComboBox HoursCombo(CourseGroupItem item, Course rep)
    {
        var combo = new ComboBox
        {
            ItemsSource = Input.HourOptions,
            SelectedItem = rep.HoursPerWeek,
        };
        combo.SelectionChanged += (_, _) =>
        {
            if (_isBuildingDetail || combo.SelectedItem is not int hours)
                return;
            Input.HandleCourseHoursChanged(item, hours);
            BuildDetail();
        };
        return combo;
    }

    private ComboBox CourseTypeCombo(Course rep)
    {
        var combo = new ComboBox
        {
            ItemsSource = Input.CourseTypeOptions,
            SelectedItem = rep.CourseType,
        };
        combo.SelectionChanged += (_, _) =>
        {
            if (!_isBuildingDetail && combo.SelectedItem is string value)
                rep.CourseType = value;
        };
        return combo;
    }

    private CheckBox SchoolFixedCheck(CourseGroupItem item, Course rep)
    {
        var check = new CheckBox { IsChecked = rep.IsSchoolFixed };
        check.Checked += (_, _) => ToggleSchoolFixed(item, true);
        check.Unchecked += (_, _) => ToggleSchoolFixed(item, false);
        return check;
    }

    private ComboBox SchoolFixedTargetCombo(Course rep)
    {
        var combo = new ComboBox
        {
            ItemsSource = Input.SchoolFixedTargetOptions,
            DisplayMemberPath = nameof(AcademicLevel.DisplayName),
            SelectedValuePath = nameof(AcademicLevel.Grade),
            SelectedValue = rep.SchoolFixedTargetGrade,
        };
        combo.SelectionChanged += (_, _) =>
        {
            if (!_isBuildingDetail && combo.SelectedValue is int grade)
                rep.SchoolFixedTargetGrade = grade;
        };
        return combo;
    }

    private ComboBox BlockStructureCombo(CourseGroupItem item, Course rep)
    {
        var options = DataInputViewModel.GenerateBlockStructureOptions(rep.HoursPerWeek).ToList();
        var combo = new ComboBox
        {
            ItemsSource = options,
            SelectedItem = DataInputViewModel.FormatBlockStructure(rep.BlockStructure.Count == 0
                ? DataInputViewModel.DefaultBlockStructureForHours(rep.HoursPerWeek)
                : rep.BlockStructure),
        };
        combo.SelectionChanged += (_, _) =>
        {
            if (_isBuildingDetail || combo.SelectedItem is not string value)
                return;
            rep.BlockStructure = ParseBlockStructure(value);
            Input.HandleCourseBlockStructureChanged(item);
            BuildDetail();
        };
        return combo;
    }

    private void ToggleSchoolFixed(CourseGroupItem item, bool value)
    {
        if (_isBuildingDetail)
            return;
        item.Sections[0].IsSchoolFixed = value;
        Input.HandleCourseSchoolFixedChanged(item);
        BuildDetail();
    }

    private void ToggleFixedTime(CourseGroupItem item, bool value)
    {
        if (_isBuildingDetail)
            return;
        item.Sections[0].IsFixed = value;
        if (!value)
        {
            foreach (var section in item.Sections)
                section.FixedSlots.Clear();
        }
        item.FixedSlotEditor = FixedSlotEditorViewModel.Build(item, item.Sections[0].IsFixed, Input.Workspace.SchedulePolicy);
        BuildDetail();
    }

    private static void AddField(Grid grid, string label, UIElement editor, int row, int column)
    {
        var panel = new StackPanel { Spacing = 4 };
        panel.Children.Add(new TextBlock
        {
            Text = label,
            FontSize = 11,
            Foreground = (Brush)Application.Current.Resources["InkSecondaryBrush"],
        });
        panel.Children.Add(editor);
        Grid.SetRow(panel, row);
        Grid.SetColumn(panel, column);
        grid.Children.Add(panel);
    }

    private static UIElement ReadOnlyValue(string? value) =>
        new Border
        {
            Background = (Brush)Application.Current.Resources["SurfaceSubtleBrush"],
            BorderBrush = (Brush)Application.Current.Resources["BorderSubtleBrush"],
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(4),
            Padding = new Thickness(8, 6, 8, 6),
            Child = new TextBlock
            {
                Text = string.IsNullOrWhiteSpace(value) ? "-" : value,
                TextWrapping = TextWrapping.WrapWholeWords,
            },
        };

    private static UIElement ReadOnlyBlock(string text) =>
        new Border
        {
            Background = (Brush)Application.Current.Resources["SurfaceSubtleBrush"],
            BorderBrush = (Brush)Application.Current.Resources["BorderSubtleBrush"],
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(4),
            Padding = new Thickness(10),
            Child = new TextBlock
            {
                Text = text,
                TextWrapping = TextWrapping.WrapWholeWords,
            },
        };

    private static TextBlock SectionTitle(string text) =>
        new()
        {
            Text = text,
            FontSize = 12,
            FontWeight = FontWeights.SemiBold,
            Foreground = (Brush)Application.Current.Resources["InkSecondaryBrush"],
        };

    private static TextBlock StatusText(string text) =>
        new()
        {
            Text = text,
            TextWrapping = TextWrapping.WrapWholeWords,
            Foreground = (Brush)Application.Current.Resources["ErrorBrush"],
            FontSize = 12,
        };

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
            Title = title,
            Content = new TextBlock { Text = message, TextWrapping = TextWrapping.WrapWholeWords },
            CloseButtonText = "확인",
            DefaultButton = ContentDialogButton.Close,
            XamlRoot = XamlRoot,
        };
        await dialog.ShowAsync();
    }

    private static void Execute(System.Windows.Input.ICommand command, object? parameter)
    {
        if (command.CanExecute(parameter))
            command.Execute(parameter);
    }

    private static void SetItemsEnabled(IEnumerable<CheckListItem> items, bool isEnabled)
    {
        foreach (var item in items)
            item.IsEnabled = isEnabled;
    }

    private static string RoomDisplayLabel(Room room)
    {
        var parts = new List<string>();
        if (room.IsLab)
            parts.Add("실습실");
        if (room.Capacity > 0)
            parts.Add($"{room.Capacity}명");
        return parts.Count == 0 ? room.Name : $"{room.Name} ({string.Join(", ", parts)})";
    }

    private static List<int> ParseBlockStructure(string text) =>
        text.Split('+', StringSplitOptions.RemoveEmptyEntries)
            .Select(part => int.Parse(part.Trim()))
            .ToList();

    private static string DayName(int day) => day switch
    {
        0 => "월",
        1 => "화",
        2 => "수",
        3 => "목",
        4 => "금",
        _ => "?",
    };

    private static string SectionLetter(int section) =>
        section > 0 && section <= 26 ? ((char)('A' + section - 1)).ToString() : section.ToString();

    private static string Fallback(string? value, string fallback = "없음") =>
        string.IsNullOrWhiteSpace(value) || value == "-" ? fallback : value;

    private static (int Kind, int Number, string Text) SortNumericFirst(string id) =>
        int.TryParse(id, out var number) ? (0, number, id) : (1, 0, id);

    private void CourseListView_SelectionChanged(object sender, SelectionChangedEventArgs args)
    {
        if (_isRefreshing)
            return;
        SelectedCourseGroup = (CourseListView.SelectedItem as CourseGroupListRow)?.Item;
        BuildDetail();
    }

    private async void AddCourseFloatingButton_Click(object sender, RoutedEventArgs e)
    {
        var nameTextBox = new TextBox { Header = "교과목명 (필수)", PlaceholderText = "예: 자료구조" };
        var dialog = new ContentDialog
        {
            XamlRoot = XamlRoot,
            Title = "교과목 추가",
            Content = nameTextBox,
            PrimaryButtonText = "추가",
            CloseButtonText = "취소",
        };
        dialog.PrimaryButtonClick += (_, args) => args.Cancel = string.IsNullOrWhiteSpace(nameTextBox.Text);
        if (await dialog.ShowAsync() != ContentDialogResult.Primary)
            return;

        Input.SelectCourseCommand.Execute(null);
        Input.NewName = nameTextBox.Text.Trim();
        Execute(Input.AddNewCommand, null);
        _context.InvalidateReadinessIssues();
        RefreshList();
    }

    private void CompleteInputButton_Click(object sender, RoutedEventArgs e) =>
        NavigationService.Instance.Navigate(_returnToReadiness && !_context.IsTimetableCreationWorkflowActive
            ? TimetableScheduler.Navigation.AppRoute.ProjectReadiness
            : TimetableScheduler.Navigation.AppRoute.ProfessorManagement);

    private sealed class CourseGroupListRow
    {
        internal CourseGroupItem Item { get; }
        public string BaseId => Item.BaseId;
        public string HeaderFixedMarker => Item.HeaderFixedMarker;
        public string HeaderCode => Item.HeaderCode;
        public string HeaderName => Item.HeaderName;
        public string HeaderProfessor => Item.HeaderProfessor;
        public string HeaderSectionInfo => Item.HeaderSectionInfo;
        public string HeaderGrade => Item.HeaderGrade;
        public string HeaderBlockStructure => Item.HeaderBlockStructure;
        public string HeaderHours => Item.HeaderHours;

        public CourseGroupListRow(CourseGroupItem item)
        {
            Item = item;
        }
    }
}
