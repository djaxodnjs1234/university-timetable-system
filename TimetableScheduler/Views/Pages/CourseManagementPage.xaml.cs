using System;
using System.Collections.ObjectModel;
using System.Linq;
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
    private readonly List<Button> _unavailableRoomPresetButtons = new();
    private TextBlock? _unavailableRoomRuleText;
    private bool _isApplyingUnavailableRoomRule;
    private readonly HashSet<string> _checkedCourseKeys = new(StringComparer.Ordinal);
    private bool _isRefreshing;
    private bool _isBuildingDetail;
    private bool _hasRenderedList;
    private bool _isDeleteInProgress;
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
        ActualThemeChanged += (_, _) => BuildDetail();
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
        var entityId = (e.Parameter as InputManagementRequest)?.EntityId
            ?? (e.Parameter as InputEntityNavigationIntent)?.EntityId;
        if (!string.IsNullOrWhiteSpace(entityId))
            CourseSearchBox.Text = string.Empty;
        RefreshList(string.IsNullOrWhiteSpace(entityId) ? null : DomainHelpers.BaseId(entityId), force: !string.IsNullOrWhiteSpace(entityId));
        if (!string.IsNullOrWhiteSpace(entityId) && CourseListView.SelectedItem != null)
            ListViewNavigationScroll.ScrollSelectedIntoViewAfterLoad(CourseListView);
    }

    private void CourseSearchBox_TextChanged(AutoSuggestBox sender, AutoSuggestBoxTextChangedEventArgs args)
    {
        if (args.Reason != AutoSuggestionBoxTextChangeReason.UserInput)
            return;

        RefreshList(force: true);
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

            var search = CourseSearchBox?.Text?.Trim() ?? string.Empty;
            var all = Input.CourseGroups
                .OrderBy(item => SortNumericFirst(item.BaseId))
                .ToList();
            var rows = string.IsNullOrEmpty(search)
                ? all
                : all.Where(item =>
                    item.HeaderName.Contains(search, StringComparison.CurrentCultureIgnoreCase)
                    || item.HeaderCode.Contains(search, StringComparison.CurrentCultureIgnoreCase))
                    .ToList();

            _checkedCourseKeys.IntersectWith(all.Select(CourseDeletionKey));

            CourseGroupsView.Clear();
            foreach (var row in rows)
                CourseGroupsView.Add(new CourseGroupListRow(row, _checkedCourseKeys.Contains(CourseDeletionKey(row))));
            UpdateCourseDeleteButton();

            CourseResultCountText.Text = rows.Count == all.Count
                ? $"{all.Count}개"
                : $"{all.Count}개 중 {rows.Count}개";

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
        _unavailableRoomPresetButtons.Clear();
        _unavailableRoomRuleText = null;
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
            CourseDetailEditorPanel.Children.Add(new TextBlock
            {
                Text = "교과목 상세 정보",
                Style = (Style)Application.Current.Resources["CardTitleTextStyle"],
            });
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
            FontSize = UiScale.Font(12),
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

        // Reference form: two columns, wide fields spanning both.
        var fields = new Grid { ColumnSpacing = 12, RowSpacing = 14 };
        fields.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        fields.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        for (var i = 0; i < 5; i++)
            fields.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        AddField(fields, "교과목명", ReadOnlyValue(rep.Name), 0, 0, columnSpan: 2);
        AddField(fields, "교과목 코드", ReadOnlyValue(item.HeaderCode), 1, 0);
        AddField(fields, "이수구분", item.IsEditing ? CourseTypeCombo(rep) : ReadOnlyValue(rep.CourseType), 1, 1);
        AddField(fields, "대상 학년", item.IsEditing ? GradeCombo(rep) : ReadOnlyValue(AcademicLevels.DisplayName(rep.Grade, Input.Workspace.SchedulePolicy.AcademicLevels)), 2, 0);
        AddField(fields, "주당 시수", item.IsEditing ? HoursCombo(item, rep) : ReadOnlyValue(rep.HoursPerWeek.ToString()), 2, 1);
        AddField(fields, "블럭구조", item.IsEditing ? BlockStructureCombo(item, rep) : ReadOnlyValue(item.ReadOnlyBlockStructure), 3, 0);
        AddField(fields, "상태", ReadOnlyValue(item.IsImportedFromExcel ? "Excel 가져옴" : "수동 입력"), 3, 1);
        AddField(fields, "학교 고정", item.IsEditing ? SchoolFixedCheck(item, rep) : ReadOnlyValue(rep.IsSchoolFixed ? "예" : "아니오"), 4, 0);
        var schoolFixedScope = rep.SchoolFixedTargetGrade == SchoolFixedTimePolicy.AllGrades
            ? "전체"
            : AcademicLevels.DisplayName(rep.SchoolFixedTargetGrade, Input.Workspace.SchedulePolicy.AcademicLevels);
        AddField(fields, "적용 범위", item.IsEditing ? SchoolFixedTargetCombo(rep) : ReadOnlyValue(schoolFixedScope), 4, 1);

        panel.Children.Add(fields);
        return Surface(panel);
    }

    private UIElement BuildOperationPanel(CourseGroupItem item)
    {
        var panel = new StackPanel { Spacing = 10 };
        panel.Children.Add(SectionTitle("운영 정보"));

        if (!item.IsEditing)
        {
            var representative = item.Sections[0];
            var representativeName = Input.Workspace.Professors
                .FirstOrDefault(professor => professor.Id == representative.ProfessorId)?.Name ?? "-";
            // Was one multi-line blob; the reference shows these as labelled fields.
            var summary = new Grid { ColumnSpacing = 12, RowSpacing = 14 };
            summary.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            summary.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            for (var i = 0; i < 3; i++)
                summary.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            AddField(summary, "담당 교수", ReadOnlyValue(representativeName), 0, 0);
            AddField(summary, "공동강의 교수", ReadOnlyValue(item.ReadOnlyCoteachProfessors), 0, 1);
            AddField(summary, "불가 강의실", ReadOnlyValue(item.ReadOnlyUnavailableRooms), 1, 0);
            AddField(summary, "고정 강의실", ReadOnlyValue(item.ReadOnlyFixedRooms), 1, 1);
            AddField(summary, "시간 고정", ReadOnlyValue(item.ReadOnlyFixedTimes), 2, 0, columnSpan: 2);
            panel.Children.Add(summary);
            return Surface(panel);
        }

        item.SetRepresentativeProfessor(item.Sections[0].ProfessorId);
        var sectionProfessorCombos = new List<(Course Section, ComboBox Combo)>();
        panel.Children.Add(SectionTitle("담당 교수"));
        panel.Children.Add(BuildRepresentativeProfessorEditor(item, sectionProfessorCombos));

        panel.Children.Add(SectionTitle("공동강의 교수"));
        var coteachPicker = new CheckListPickerControl();
        coteachPicker.SetItems(CheckListBinder.Bind(
            Input.Workspace.Professors.Where(professor => professor.IsActive).ToList(),
            professor => professor.Id,
            professor => professor.Name,
            item.Sections[0].CoteachProfs));
        coteachPicker.IsEnabled = !item.Sections[0].IsSchoolFixed;
        panel.Children.Add(coteachPicker);

        var unavailablePicker = new CheckListPickerControl();
        _unavailableRoomItems.AddRange(CheckListBinder.Bind(
            Input.Workspace.Rooms.ToList(),
            room => room.Id,
            RoomDisplayLabel,
            item.Sections[0].UnavailableRooms,
            (_, _) =>
            {
                if (_isApplyingUnavailableRoomRule)
                    return;
                item.Sections[0].UnavailableRoomRule = CourseUnavailableRoomRule.Manual;
                UpdateUnavailableRoomRuleText(item);
            }));
        unavailablePicker.SetItems(_unavailableRoomItems);

        panel.Children.Add(SectionTitle("강의실 (다중 선택 가능)"));
        var fixedPicker = new CheckListPickerControl();
        _fixedRoomItems.AddRange(CheckListBinder.Bind(
            Input.Workspace.Rooms.ToList(),
            room => room.Id,
            RoomDisplayLabel,
            item.Sections[0].FixedRooms,
            (_, _) => UpdateUnavailableRoomSelectionState(item)));
        SetItemsEnabled(_fixedRoomItems, !item.Sections[0].IsSchoolFixed);
        fixedPicker.SetItems(_fixedRoomItems);
        panel.Children.Add(fixedPicker);

        var unavailableRoomContent = new StackPanel { Spacing = 8 };
        unavailableRoomContent.Children.Add(BuildUnavailableRoomHeader(item));
        _unavailableRoomRuleText = new TextBlock
        {
            Style = (Style)Application.Current.Resources["CaptionTextStyle"],
            TextWrapping = TextWrapping.Wrap,
        };
        unavailableRoomContent.Children.Add(_unavailableRoomRuleText);
        unavailableRoomContent.Children.Add(unavailablePicker);
        UpdateUnavailableRoomSelectionState(item);
        panel.Children.Add(new Expander
        {
            Header = "불가 강의실",
            Content = unavailableRoomContent,
            IsExpanded = false,
        });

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

        var sections = new StackPanel { Spacing = 6 };
        foreach (var section in item.Sections.OrderBy(section => section.Section))
            sections.Children.Add(BuildSectionProfessorRow(
                section,
                item.Sections[0].IsSchoolFixed,
                ReferenceEquals(section, item.Sections[0]),
                sectionProfessorCombos));
        panel.Children.Add(new Expander
        {
            Header = "고급 기능 · 분반별 교수 지정",
            Content = sections,
        });
        return Surface(panel);
    }

    private UIElement BuildRepresentativeProfessorEditor(
        CourseGroupItem item,
        IReadOnlyList<(Course Section, ComboBox Combo)> sectionProfessorCombos)
    {
        var representative = item.Sections[0];
        var professorCombo = new ComboBox
        {
            ItemsSource = Input.Workspace.Professors.Where(professor => professor.IsActive).ToList(),
            DisplayMemberPath = nameof(Professor.Name),
            SelectedValuePath = nameof(Professor.Id),
            SelectedValue = representative.ProfessorId,
            IsEnabled = !representative.IsSchoolFixed,
            MinWidth = 240,
        };
        professorCombo.SelectionChanged += (_, _) =>
        {
            if (!_isBuildingDetail && professorCombo.SelectedValue is string professorId)
            {
                item.SetRepresentativeProfessor(professorId);
                foreach (var (section, combo) in sectionProfessorCombos)
                {
                    if (!Equals(combo.SelectedValue, section.ProfessorId))
                        combo.SelectedValue = section.ProfessorId;
                }
            }
        };
        return professorCombo;
    }

    private UIElement BuildUnavailableRoomHeader(CourseGroupItem item)
    {
        var panel = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6 };
        var enabled = !item.Sections[0].IsSchoolFixed;
        panel.Children.Add(QuickRoomButton("실습실", enabled, item, CourseUnavailableRoomRule.Lab));
        panel.Children.Add(QuickRoomButton("비실습실", enabled, item, CourseUnavailableRoomRule.NonLab));
        panel.Children.Add(QuickRoomButton("전체 해제", enabled, item, CourseUnavailableRoomRule.Manual));
        return panel;
    }

    private Button QuickRoomButton(string label, bool enabled, CourseGroupItem item, CourseUnavailableRoomRule rule)
    {
        var button = new Button
        {
            Content = label,
            IsEnabled = enabled,
            Style = (Style)Application.Current.Resources["OutlineButtonStyle"],
        };
        button.Click += (_, _) =>
        {
            var section = item.Sections[0];
            section.UnavailableRoomRule = rule;
            if (rule == CourseUnavailableRoomRule.Manual)
                section.UnavailableRooms.Clear();
            else
                section.RefreshUnavailableRooms(Input.Workspace.Rooms);
            var unavailableIds = section.UnavailableRooms.ToHashSet(StringComparer.Ordinal);
            _isApplyingUnavailableRoomRule = true;
            foreach (var entry in _unavailableRoomItems)
                entry.IsChecked = unavailableIds.Contains(entry.Id);
            _isApplyingUnavailableRoomRule = false;
            UpdateUnavailableRoomRuleText(item);
        };
        _unavailableRoomPresetButtons.Add(button);
        return button;
    }

    private void UpdateUnavailableRoomSelectionState(CourseGroupItem item)
    {
        var hasFixedRoom = _fixedRoomItems.Any(entry => entry.IsChecked);
        if (hasFixedRoom)
        {
            _isApplyingUnavailableRoomRule = true;
            foreach (var entry in _unavailableRoomItems)
                entry.IsChecked = false;
            _isApplyingUnavailableRoomRule = false;
            item.Sections[0].UnavailableRoomRule = CourseUnavailableRoomRule.Manual;
        }

        var isEnabled = !item.Sections[0].IsSchoolFixed && !hasFixedRoom;
        SetItemsEnabled(_unavailableRoomItems, isEnabled);
        foreach (var button in _unavailableRoomPresetButtons)
            button.IsEnabled = isEnabled;
        UpdateUnavailableRoomRuleText(item);
    }

    private void UpdateUnavailableRoomRuleText(CourseGroupItem item)
    {
        if (_unavailableRoomRuleText == null)
            return;
        _unavailableRoomRuleText.Text = _fixedRoomItems.Any(entry => entry.IsChecked)
            ? "강의실 선택 중에는 불가 강의실을 설정할 수 없습니다."
            : item.Sections[0].UnavailableRoomRule switch
            {
                CourseUnavailableRoomRule.Lab => "실습실 유형 변경 시 자동으로 반영됩니다.",
                CourseUnavailableRoomRule.NonLab => "비실습실 유형 변경 시 자동으로 반영됩니다.",
                _ => "개별 강의실을 직접 선택할 수 있습니다.",
            };
    }

    private UIElement BuildActionPanel(CourseGroupItem item)
    {
        // Reference footer: a wide primary action with a narrow secondary beside it.
        var panel = new Grid { ColumnSpacing = 8, Margin = new Thickness(0, 4, 0, 0) };
        panel.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        panel.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        Button primary;
        Button? secondary = null;
        if (!item.IsEditing)
        {
            primary = new Button
            {
                Content = "수정",
                Style = (Style)Application.Current.Resources["PrimaryButtonStyle"],
                HorizontalAlignment = HorizontalAlignment.Stretch,
            };
            primary.Click += async (_, _) => await BeginCourseEditAsync(item);
        }
        else
        {
            primary = new Button
            {
                Content = "변경사항 저장",
                Style = (Style)Application.Current.Resources["PrimaryButtonStyle"],
                HorizontalAlignment = HorizontalAlignment.Stretch,
            };
            primary.Click += async (_, _) => await SaveCourseAsync(item);
            secondary = new Button { Content = "취소", Style = (Style)Application.Current.Resources["OutlineButtonStyle"] };
            secondary.Click += (_, _) =>
            {
                Execute(Input.CancelGroupCommand, item);
                RefreshList(item.BaseId, force: true);
            };
        }

        panel.Children.Add(primary);
        if (secondary != null)
        {
            Grid.SetColumn(secondary, 1);
            panel.Children.Add(secondary);
        }
        return panel;
    }

    private async Task SaveCourseAsync(CourseGroupItem item)
    {
        try
        {
            var rep = item.Sections[0];
            _fixedSlotEditor?.Editor?.ApplyTo(item.Sections);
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
            else
                SuccessToastService.Show("교과목 정보가 수정되었습니다.");
            RefreshList(item.BaseId);
        }
        catch (Exception ex)
        {
            await ShowMessageAsync("저장 실패", $"알 수 없는 이유로 교과목을 저장할 수 없습니다.\n상세: {ex.Message}");
        }
    }

    private async Task BeginCourseEditAsync(CourseGroupItem item)
    {
        if (!ReferenceEquals(SelectedCourseGroup, item))
            return;

        try
        {
            Execute(Input.EditCourseCommand, item);
            if (!item.IsEditing && !string.IsNullOrWhiteSpace(Input.StatusMessage))
            {
                await ShowMessageAsync("수정할 수 없음", Input.StatusMessage);
                return;
            }

            BuildDetail();
        }
        catch (Exception ex)
        {
            await ShowMessageAsync("수정 실패", $"교과목 편집을 시작할 수 없습니다.\n상세: {ex.Message}");
        }
    }

    private static string CourseDeletionKey(CourseGroupItem item) =>
        item.IsFixedIndividual ? $"section:{item.BaseId}:{item.Sections[0].Section}" : $"group:{item.BaseId}";

    private void CourseDeleteCheckBox_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not CheckBox { DataContext: CourseGroupListRow row } checkBox)
            return;
        var key = CourseDeletionKey(row.Item);
        if (checkBox.IsChecked == true)
            _checkedCourseKeys.Add(key);
        else
            _checkedCourseKeys.Remove(key);
        UpdateCourseDeleteButton();
    }

    private void UpdateCourseDeleteButton()
    {
        DeleteCheckedCoursesButton.IsEnabled = _checkedCourseKeys.Count > 0;
    }

    private async void DeleteCheckedCoursesButton_Click(object sender, RoutedEventArgs e)
    {
        if (_isDeleteInProgress)
            return;

        var items = Input.CourseGroups.Where(item => _checkedCourseKeys.Contains(CourseDeletionKey(item))).ToList();
        if (items.Count == 0)
            return;

        _isDeleteInProgress = true;
        try
        {
            var impactText = items.Count == 1 && Input.PreviewCourseDeletion(items[0]) is { } impact
                ? $"\n\n시간표 배정 {impact.TimetableAssignmentCount}개, 수동 교차 과목 연결 {impact.ManualCrossLinkCount}개, 관련 조건 {impact.RelatedConstraintCount}개도 함께 정리됩니다."
                : "\n\n연결된 시간표 배정과 관련 조건도 함께 정리될 수 있습니다.";
            if (!await ConfirmAsync("삭제 확인", $"선택한 교과목 {items.Count}개를 삭제할까요?{impactText}", "삭제"))
                return;

            foreach (var item in items)
            {
                Input.StatusMessage = "";
                Execute(item.IsFixedIndividual ? Input.DeleteSectionCommand : Input.DeleteGroupCommand, item);
                if (!string.IsNullOrWhiteSpace(Input.StatusMessage))
                {
                    await ShowMessageAsync("삭제할 수 없음", Input.StatusMessage);
                    break;
                }
                _checkedCourseKeys.Remove(CourseDeletionKey(item));
            }

            _context.InvalidateReadinessIssues();
            _context.RefreshInput();
            RefreshList(force: true);
        }
        catch (Exception ex)
        {
            await ShowMessageAsync("삭제 실패", $"교과목을 삭제할 수 없습니다.\n상세: {ex.Message}");
        }
        finally
        {
            _isDeleteInProgress = false;
        }
    }

    private UIElement BuildSectionProfessorRow(
        Course section,
        bool isSchoolFixed,
        bool isRepresentativeSection,
        List<(Course Section, ComboBox Combo)> sectionProfessorCombos)
    {
        var grid = new Grid { ColumnSpacing = 8 };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(64) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(200) });

        grid.Children.Add(new TextBlock
        {
            Text = $"{section.SectionLabel}분반",
            VerticalAlignment = VerticalAlignment.Center,
        });

        var professorCombo = new ComboBox
        {
            ItemsSource = Input.Workspace.Professors.Where(professor => professor.IsActive).ToList(),
            DisplayMemberPath = nameof(Professor.Name),
            SelectedValuePath = nameof(Professor.Id),
            SelectedValue = section.ProfessorId,
            IsEnabled = !isSchoolFixed && !isRepresentativeSection,
            MinWidth = 180,
        };
        professorCombo.SelectionChanged += (_, _) =>
        {
            if (!_isBuildingDetail && professorCombo.SelectedValue is string professorId)
                section.ProfessorId = professorId;
        };
        sectionProfessorCombos.Add((section, professorCombo));
        Grid.SetColumn(professorCombo, 1);
        grid.Children.Add(professorCombo);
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
        item.FixedSlotEditor = FixedSlotEditorViewModel.Build(item.Sections, item.Sections[0].IsFixed, Input.Workspace.SchedulePolicy);
        BuildDetail();
    }

    private void AddField(Grid grid, string label, UIElement editor, int row, int column, int columnSpan = 1)
    {
        var panel = new StackPanel { Spacing = 4 };
        panel.Children.Add(new TextBlock
        {
            Text = label,
            FontSize = UiScale.Font(13),
            Foreground = ThemeBrushes.Get(this, "InkSecondaryBrush"),
        });
        panel.Children.Add(editor);
        Grid.SetRow(panel, row);
        Grid.SetColumn(panel, column);
        Grid.SetColumnSpan(panel, columnSpan);
        grid.Children.Add(panel);
    }

    private UIElement ReadOnlyValue(string? value) =>
        new Border
        {
            Background = ThemeBrushes.Get(this, "SurfaceSubtleBrush"),
            BorderThickness = new Thickness(0),
            CornerRadius = AppRadii.Input,
            Padding = new Thickness(8, 6, 8, 6),
            Child = new TextBlock
            {
                Text = string.IsNullOrWhiteSpace(value) ? "-" : value,
                TextWrapping = TextWrapping.WrapWholeWords,
            },
        };

    private UIElement ReadOnlyBlock(string text) =>
        new Border
        {
            Background = ThemeBrushes.Get(this, "SurfaceSubtleBrush"),
            BorderThickness = new Thickness(0),
            CornerRadius = AppRadii.Input,
            Padding = new Thickness(10),
            Child = new TextBlock
            {
                Text = text,
                TextWrapping = TextWrapping.WrapWholeWords,
            },
        };

    private TextBlock SectionTitle(string text) =>
        new()
        {
            Text = text,
            FontSize = UiScale.Font(13),
            FontWeight = FontWeights.SemiBold,
            Foreground = ThemeBrushes.Get(this, "InkSecondaryBrush"),
        };

    private TextBlock StatusText(string text) =>
        new()
        {
            Text = text,
            TextWrapping = TextWrapping.WrapWholeWords,
            Foreground = ThemeBrushes.Get(this, "ErrorBrush"),
            FontSize = UiScale.Font(12),
        };

    // The inspector card around this panel is already the white surface, so sections are
    // plain groupings — a nested card would be white on white and the filled fields would
    // lose their contrast.
    private Border Surface(UIElement child) =>
        new()
        {
            Background = null,
            BorderThickness = new Thickness(0),
            Padding = new Thickness(0),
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
        var originalBorderBrush = nameTextBox.BorderBrush;
        var originalBorderThickness = nameTextBox.BorderThickness;
        void UpdateDuplicateNameBorder()
        {
            var name = nameTextBox.Text.Trim();
            var isDuplicate = name.Length > 0 && Input.Workspace.Courses.Any(course =>
                string.Equals(course.Name?.Trim(), name, StringComparison.OrdinalIgnoreCase));
            nameTextBox.BorderBrush = isDuplicate ? ThemeBrushes.Get(this, "ErrorBrush") : originalBorderBrush;
            nameTextBox.BorderThickness = isDuplicate ? new Thickness(2) : originalBorderThickness;
        }

        nameTextBox.TextChanged += (_, _) => UpdateDuplicateNameBorder();
        var dialog = new ContentDialog
        {
            XamlRoot = XamlRoot,
            Title = "교과목 추가",
            Content = nameTextBox,
            PrimaryButtonText = "추가",
            CloseButtonText = "취소",
        };
        var submittedByEnter = false;
        nameTextBox.KeyDown += (_, args) =>
        {
            if (args.Key != Windows.System.VirtualKey.Enter)
                return;

            args.Handled = true;
            UpdateDuplicateNameBorder();
            var name = nameTextBox.Text.Trim();
            if (name.Length == 0 || Input.Workspace.Courses.Any(course =>
                    string.Equals(course.Name?.Trim(), name, StringComparison.OrdinalIgnoreCase)))
                return;

            submittedByEnter = true;
            dialog.Hide();
        };
        dialog.PrimaryButtonClick += (_, args) =>
        {
            UpdateDuplicateNameBorder();
            args.Cancel = string.IsNullOrWhiteSpace(nameTextBox.Text)
                || Input.Workspace.Courses.Any(course => string.Equals(
                    course.Name?.Trim(),
                    nameTextBox.Text.Trim(),
                    StringComparison.OrdinalIgnoreCase));
        };
        if (await dialog.ShowAsync() != ContentDialogResult.Primary && !submittedByEnter)
            return;

        var courseIds = Input.Workspace.Courses
            .Select(course => course.Id)
            .ToHashSet(StringComparer.Ordinal);
        Input.SelectCourseCommand.Execute(null);
        Input.NewName = nameTextBox.Text.Trim();
        Execute(Input.AddNewCommand, null);
        var addedCourse = Input.Workspace.Courses.FirstOrDefault(course => !courseIds.Contains(course.Id));
        _context.InvalidateReadinessIssues();
        CourseSearchBox.Text = string.Empty;
        RefreshList(addedCourse is null ? null : DomainHelpers.BaseId(addedCourse.Id), force: true);
        if (CourseListView.SelectedItem is not null)
            CourseListView.ScrollIntoView(CourseListView.SelectedItem);
        SuccessToastService.Show("교과목이 추가되었습니다.");
    }

    private void CompleteInputButton_Click(object sender, RoutedEventArgs e) =>
        NavigationService.Instance.Navigate(_returnToReadiness || _context.IsTimetableCreationWorkflowActive
            ? TimetableScheduler.Navigation.AppRoute.ProjectReadiness
            : TimetableScheduler.Navigation.AppRoute.ProfessorManagement);

    private sealed class CourseGroupListRow
    {
        internal CourseGroupItem Item { get; }
        public string BaseId => Item.BaseId;
        public bool IsChecked { get; set; }
        public string HeaderFixedMarker => Item.HeaderFixedMarker;
        public string HeaderCode => Item.HeaderCode;
        public string HeaderName => Item.HeaderName;
        public string HeaderProfessor => Item.HeaderProfessor;
        public string HeaderSectionInfo => Item.HeaderSectionInfo;
        public string HeaderGrade => Item.HeaderGrade;
        public string HeaderBlockStructure => Item.HeaderBlockStructure;
        public string HeaderHours => Item.HeaderHours;
        public string HeaderCourseType => Item.HeaderCourseType;
        public string HeaderCourseTypeVariant => HeaderCourseType switch
        {
            "전필" => "Info",
            "전선" => "Success",
            "교양" => "Warning",
            _ => "Neutral",
        };

        public CourseGroupListRow(CourseGroupItem item, bool isChecked)
        {
            Item = item;
            IsChecked = isChecked;
        }
    }
}
