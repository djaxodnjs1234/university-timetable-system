using System.Collections.ObjectModel;
using TimetableScheduler.Data;
using TimetableScheduler.Domain;
using TimetableScheduler.Solver;
using TimetableScheduler.ViewModel.Pages;

namespace TimetableScheduler.ViewModel;

public sealed record CourseConstraintCleanup(int CrossGroupCount, int RetakeScenarioCount)
{
    public int TotalCount => CrossGroupCount + RetakeScenarioCount;
}

public sealed class WorkspaceService
{
    // Null for a session workspace: CRUD stays in memory, never touches a DB.
    private readonly SqliteRepository? _repo;

    public ObservableCollection<Course> Courses { get; } = new();
    public ObservableCollection<Professor> Professors { get; } = new();
    public ObservableCollection<Room> Rooms { get; } = new();
    public ObservableCollection<CrossGroup> CrossGroups { get; } = new();
    public ObservableCollection<RetakeScenario> RetakeScenarios { get; } = new();
    public ObservableCollection<SavedTimetableRecord> SavedTimetables { get; } = new();
    public SchedulePolicy SchedulePolicy { get; private set; } = SchedulePolicy.Default;
    private readonly HashSet<string> _importedRoomIds = new(StringComparer.Ordinal);
    public IReadOnlySet<string> ImportedRoomIds => _importedRoomIds;
    public string ActiveProjectId { get; private set; }
    public string? FinalizedTimetableId { get; private set; }

    /// <summary>True for a session workspace (snapshot-backed, no DB persistence).</summary>
    public bool IsSession => _repo == null;
    public long Revision { get; private set; }

    public event EventHandler? Changed;

    public WorkspaceService(SqliteRepository repo)
    {
        _repo = repo;
        _repo.EnsureCreated();
        var savedProjectId = _repo.LoadLastActiveProjectId();
        ActiveProjectId = !string.IsNullOrWhiteSpace(savedProjectId) && _repo.ProjectExists(savedProjectId)
            ? savedProjectId
            : _repo.LoadProjects().FirstOrDefault(project => project.Id != ProjectScope.LegacyProjectId)?.Id
                ?? ProjectScope.LegacyProjectId;
        Reload();
    }

    private WorkspaceService(AppData snapshot)
    {
        _repo = null;
        ActiveProjectId = ProjectScope.LegacyProjectId;
        LoadFrom(snapshot);
    }

    /// <summary>
    /// Create an in-memory session workspace seeded from a saved timetable's snapshot.
    /// CRUD on it never persists to any DB.
    /// </summary>
    public static WorkspaceService CreateSession(AppData snapshot) => new(snapshot);

    private void LoadFrom(AppData data)
    {
        SchedulePolicy = NormalizeSchedulePolicy(data.SchedulePolicy);
        Courses.Clear();
        foreach (var c in data.Courses) Courses.Add(CloneCourse(c));
        Professors.Clear();
        foreach (var p in data.Professors) Professors.Add(CloneProfessor(p));
        Rooms.Clear();
        foreach (var r in data.Rooms) Rooms.Add(CloneRoom(r));
        RefreshUnavailableRoomRules();
        _importedRoomIds.Clear();
        CrossGroups.Clear();
        foreach (var g in data.CrossGroups) CrossGroups.Add(CloneCrossGroup(g));
        RetakeScenarios.Clear();
        foreach (var r in data.RetakeScenarios) RetakeScenarios.Add(CloneRetakeScenario(r));
        RaiseChanged();
    }

    public void Reload()
    {
        if (_repo == null) return;
        var data = _repo.LoadAll(ActiveProjectId);
        SchedulePolicy = NormalizeSchedulePolicy(data.SchedulePolicy);
        Courses.Clear();
        foreach (var c in data.Courses) Courses.Add(c);
        Professors.Clear();
        foreach (var p in data.Professors) Professors.Add(p);
        Rooms.Clear();
        foreach (var r in data.Rooms) Rooms.Add(r);
        RefreshUnavailableRoomRules();
        _importedRoomIds.Clear();
        CrossGroups.Clear();
        foreach (var g in data.CrossGroups) CrossGroups.Add(g);
        RetakeScenarios.Clear();
        foreach (var r in data.RetakeScenarios) RetakeScenarios.Add(r);
        SavedTimetables.Clear();
        foreach (var t in _repo.LoadSavedTimetables(ActiveProjectId)) SavedTimetables.Add(t);
        FinalizedTimetableId = _repo.LoadFinalizedTimetableId(ActiveProjectId);
        RaiseChanged();
    }

    // SaveTimetable / DeleteSavedTimetable / database import are global-only:
    // a session workspace (_repo == null) is never expected to call them.
    public SavedTimetableRecord SaveTimetable(
        string name,
        IReadOnlyList<SolutionAssignment> assignments,
        IReadOnlyList<SavedManualCrossLinkRow>? manualCrossLinks = null,
        AppData? snapshot = null,
        string? id = null,
        IReadOnlyDictionary<int, int>? lunchPeriodsByDay = null)
    {
        if (TimetableNameValidator.ContainsEmoji(name))
            throw new InvalidOperationException("시간표 이름에는 이모지를 사용할 수 없습니다.");
        var validation = TimetableValidator.Validate(this, assignments, lunchPeriodsByDay, snapshot);
        if (validation.Any(issue => issue.IsError))
            throw new InvalidOperationException("시간표 검증 오류가 있어 저장할 수 없습니다.");
        var rows = assignments
            .Select(a => new TimetableAssignmentRow(a.CourseId, a.Day, a.Period, a.RoomId, a.AssignmentId))
            .ToList();
        var snapshotJson = System.Text.Json.JsonSerializer.Serialize(snapshot ?? Snapshot());
        var recordId = string.IsNullOrWhiteSpace(id) ? Guid.NewGuid().ToString() : id;
        var existingRecord = SavedTimetables.FirstOrDefault(item => item.Id == recordId);
        var record = new SavedTimetableRecord(
            recordId,
            name,
            existingRecord?.CreatedAt ?? DateTime.Now,
            rows,
            manualCrossLinks?.ToList() ?? new List<SavedManualCrossLinkRow>(),
            snapshotJson,
            lunchPeriodsByDay == null
                ? null
                : new Dictionary<int, int>(lunchPeriodsByDay));
        record = _repo!.UpsertSavedTimetable(record, ActiveProjectId);
        var existing = SavedTimetables.FirstOrDefault(t => t.Id == record.Id);
        if (existing == null)
        {
            SavedTimetables.Insert(0, record);
        }
        else
        {
            var index = SavedTimetables.IndexOf(existing);
            SavedTimetables[index] = record;
        }
        return record;
    }

    public void DeleteSavedTimetable(string id)
    {
        _repo!.DeleteSavedTimetable(id, ActiveProjectId);
        var item = SavedTimetables.FirstOrDefault(t => t.Id == id);
        if (item != null) SavedTimetables.Remove(item);
        if (string.Equals(FinalizedTimetableId, id, StringComparison.Ordinal))
            FinalizedTimetableId = null;
        RaiseChanged();
    }

    public void FinalizeSavedTimetable(string id)
    {
        if (_repo is null)
            throw new InvalidOperationException("세션 작업공간에서는 시간표를 확정할 수 없습니다.");

        var timetable = SavedTimetables.FirstOrDefault(item => item.Id == id)
            ?? throw new InvalidOperationException("확정할 저장 시간표를 찾을 수 없습니다.");
        if (string.Equals(FinalizedTimetableId, id, StringComparison.Ordinal))
            return;
        if (!string.IsNullOrWhiteSpace(FinalizedTimetableId))
            throw new InvalidOperationException("이 프로젝트에는 이미 확정된 시간표가 있습니다.");
        if (ValidateSavedTimetable(timetable).Any(issue => issue.IsError))
            throw new InvalidOperationException("시간표 검증 오류를 해결한 뒤 확정할 수 있습니다.");

        _repo.FinalizeSavedTimetable(ActiveProjectId, id);
        Reload();
    }

    public IReadOnlyList<TimetableValidationIssue> ValidateSavedTimetable(
        SavedTimetableRecord timetable, bool checkProfessorPreferences = true)
    {
        var assignments = timetable.Assignments
            .Select(row => new SolutionAssignment(row.CourseId, row.Day, row.Period, row.RoomId, row.AssignmentId ?? ""))
            .ToList();
        var snapshot = SavedTimetableSnapshotResolver.Resolve(timetable.SnapshotJson);
        return TimetableValidator.Validate(this, assignments, timetable.LunchPeriodsByDay,
            snapshot.Courses.Count == 0 ? null : snapshot, checkProfessorPreferences);
    }

    public void UnfinalizeSavedTimetable(string id)
    {
        if (_repo is null)
            throw new InvalidOperationException("세션 작업공간에서는 시간표 확정을 취소할 수 없습니다.");
        if (!string.Equals(FinalizedTimetableId, id, StringComparison.Ordinal))
            throw new InvalidOperationException("현재 프로젝트의 과거 시간표만 확정을 취소할 수 있습니다.");

        _repo.UnfinalizeSavedTimetable(ActiveProjectId, id);
        Reload();
    }

    public void DeleteProject(string projectId)
    {
        if (_repo is null)
            throw new InvalidOperationException("세션 작업공간에서는 프로젝트를 삭제할 수 없습니다.");

        _repo.DeleteProject(projectId);
        if (string.Equals(ActiveProjectId, projectId, StringComparison.Ordinal))
        {
            var replacement = _repo.LoadProjects()
                .FirstOrDefault(project => project.Id != ProjectScope.LegacyProjectId)
                ?? _repo.LoadProjects().FirstOrDefault();
            ActiveProjectId = replacement?.Id ?? string.Empty;
            if (replacement is not null)
                _repo.SaveLastActiveProjectId(replacement.Id);
        }
        Reload();
    }

    public SavedTimetableRecord CloneSavedTimetable(string id)
    {
        if (_repo is null)
            throw new InvalidOperationException("세션 작업공간에서는 시간표를 복제할 수 없습니다.");

        var source = SavedTimetables.FirstOrDefault(t => t.Id == id)
            ?? throw new InvalidOperationException("복제할 시간표를 찾을 수 없습니다.");
        var copy = new SavedTimetableRecord(
            Guid.NewGuid().ToString(),
            NextTimetableCopyName(source.Name),
            DateTime.Now,
            source.Assignments
                .Select(row => new TimetableAssignmentRow(
                    row.CourseId,
                    row.Day,
                    row.Period,
                    row.RoomId,
                    row.AssignmentId))
                .ToList(),
            source.ManualCrossLinks?
                .Select(link => new SavedManualCrossLinkRow(
                    link.SourceCourseId,
                    link.SourceGrade,
                    link.SourceSection,
                    link.SourceDay,
                    link.SourcePeriod,
                    link.SourceRoomId,
                    link.TargetCourseId,
                    link.TargetGrade,
                    link.TargetSection,
                    link.TargetDay,
                    link.TargetPeriod,
                    link.TargetRoomId,
                    link.PolicyType,
                    link.SourceAssignmentId,
                    link.TargetAssignmentId))
                .ToList() ?? new List<SavedManualCrossLinkRow>(),
            source.SnapshotJson,
            source.LunchPeriodsByDay is null
                ? null
                : source.LunchPeriodsByDay.ToDictionary(pair => pair.Key, pair => pair.Value));
        copy = _repo.UpsertSavedTimetable(copy, ActiveProjectId);
        SavedTimetables.Insert(0, copy);
        return copy;
    }

    private string NextTimetableCopyName(string sourceName)
    {
        var baseName = $"{sourceName.Trim()} 복사본";
        var name = baseName;
        var number = 2;
        var names = SavedTimetables.Select(t => t.Name.Trim()).ToHashSet(StringComparer.OrdinalIgnoreCase);
        while (names.Contains(name))
            name = $"{baseName} ({number++})";
        return name;
    }

    public string SuggestNextTimetableName()
    {
        const string prefix = "시간표 ";
        var usedNumbers = SavedTimetables
            .Select(timetable => timetable.Name.Trim())
            .Where(name => name.StartsWith(prefix, StringComparison.Ordinal))
            .Select(name => name[prefix.Length..])
            .Select(text => int.TryParse(text, out var number) ? number : 0)
            .Where(number => number > 0)
            .ToHashSet();

        var number = 1;
        while (usedNumbers.Contains(number))
            number++;

        return $"{prefix}{number}";
    }

    public IReadOnlyList<SavedTimetableActivityRecord> GetSavedTimetableActivities(string savedTimetableId) =>
        _repo!.LoadSavedTimetableActivities(savedTimetableId);

    public void AddSavedTimetableActivity(SavedTimetableActivityRecord activity) =>
        _repo!.AddSavedTimetableActivity(activity);

    public void CreateSchedulingRun(SchedulingRunRecord run) => _repo!.CreateSchedulingRun(run);
    public void AddSchedulingRunLog(SchedulingRunLogRecord log) => _repo!.AddSchedulingRunLog(log);
    public void CompleteSchedulingRun(string runId, string status,
        IEnumerable<SchedulingCandidateRecord> candidates,
        IEnumerable<SchedulingCandidateAssignmentRecord> assignments) =>
        _repo!.CompleteSchedulingRun(runId, status, candidates, assignments);
    public SchedulingRunBundle? GetLatestSchedulingRun() => _repo?.LoadLatestSchedulingRun(ActiveProjectId);
    public SchedulingRunBundle? GetSchedulingRun(string runId) => _repo?.LoadSchedulingRun(ActiveProjectId, runId);
    public IReadOnlyList<TimetableVersionRecord> GetTimetableVersions(string savedTimetableId) =>
        _repo?.LoadTimetableVersions(savedTimetableId) ?? Array.Empty<TimetableVersionRecord>();
    public SavedTimetableRecord PromoteSchedulingCandidate(string runId, string candidateId, string name)
    {
        if (TimetableNameValidator.ContainsEmoji(name))
            throw new InvalidOperationException("시간표 이름에는 이모지를 사용할 수 없습니다.");
        var run = _repo!.LoadSchedulingRun(ActiveProjectId, runId)
            ?? throw new InvalidOperationException("자동 편성 실행 기록을 찾을 수 없습니다.");
        var candidate = run.Candidates.FirstOrDefault(row => row.Id == candidateId)
            ?? throw new InvalidOperationException("선택한 후보를 찾을 수 없습니다.");
        var assignments = run.Assignments
            .Where(row => row.CandidateId == candidateId)
            .Select(row => new SolutionAssignment(row.CourseId, (int)row.Day, (int)row.Period, row.RoomId, row.AssignmentId))
            .ToList();
        var lunchPeriodsByDay = System.Text.Json.JsonSerializer.Deserialize<Dictionary<int, int>>(candidate.LunchPeriodsJson);
        if (TimetableValidator.Validate(this, assignments, lunchPeriodsByDay).Any(issue => issue.IsError))
            throw new InvalidOperationException("시간표 검증 오류가 있어 후보를 저장할 수 없습니다.");

        var record = _repo!.PromoteSchedulingCandidate(ActiveProjectId, runId, candidateId, name);
        var existing = SavedTimetables.FirstOrDefault(row => row.Id == record.Id);
        if (existing is null) SavedTimetables.Insert(0, record);
        return record;
    }

    public IReadOnlyList<ProfessorTimePreferenceRecord> GetProfessorTimePreferences(string professorId) =>
        _repo?.LoadProfessorTimePreferences(ActiveProjectId, professorId)
        ?? Array.Empty<ProfessorTimePreferenceRecord>();

    public void SaveProfessorTimePreferences(string professorId, IEnumerable<ProfessorTimePreferenceRecord> preferences)
    {
        if (_repo == null)
            throw new InvalidOperationException("세션 작업공간에서는 교수 시간 상태를 저장할 수 없습니다.");
        var rows = preferences.ToList();
        _repo.SaveProfessorTimePreferences(ActiveProjectId, professorId, rows);
        var professor = Professors.FirstOrDefault(item => item.Id == professorId);
        if (professor != null)
            professor.UnavailableSlots = rows
                .Where(row => row.State == ProjectInputState.Unavailable)
                .Select(row => new TimeSlot((int)row.Day, (int)row.Period))
                .ToList();
        RaiseChanged();
    }

    public void ExportDatabase(string destPath) => _repo!.ExportProjectTo(destPath, ActiveProjectId);

    public ProjectBackupInfo InspectProjectBackup(string sourcePath) =>
        _repo!.InspectProjectBackup(sourcePath);

    public ProjectBackupInfo RestoreProjectDatabase(string sourcePath) =>
        _repo!.RestoreProjectFrom(sourcePath);

    public IReadOnlyList<ProjectRecord> LoadProjects() =>
        _repo?.LoadProjects() ?? Array.Empty<ProjectRecord>();

    public IReadOnlyList<SavedTimetableRecord> LoadProjectTimetables(string projectId)
    {
        if (_repo == null)
            return string.Equals(projectId, ActiveProjectId, StringComparison.Ordinal)
                ? SavedTimetables.ToList()
                : Array.Empty<SavedTimetableRecord>();
        if (!_repo.ProjectExists(projectId))
            return Array.Empty<SavedTimetableRecord>();

        return _repo.LoadSavedTimetables(projectId);
    }

    public string? LoadFinalizedTimetableId(string projectId) =>
        _repo?.LoadFinalizedTimetableId(projectId);

    public AppData LoadProjectSnapshot(string projectId)
    {
        if (_repo == null)
            throw new InvalidOperationException("편집 세션에서는 다른 프로젝트 데이터를 읽을 수 없습니다.");
        if (!_repo.ProjectExists(projectId))
            throw new InvalidOperationException("선택한 프로젝트를 찾을 수 없습니다.");

        return _repo.LoadAll(projectId);
    }

    public void SelectProject(string projectId)
    {
        if (_repo == null)
            throw new InvalidOperationException("저장된 프로젝트가 없는 편집 세션에서는 프로젝트를 전환할 수 없습니다.");
        if (!_repo.ProjectExists(projectId))
            throw new InvalidOperationException("선택한 프로젝트를 찾을 수 없습니다.");

        ActiveProjectId = projectId;
        _repo.SaveLastActiveProjectId(projectId);
        Reload();
    }

    public ProjectRecord CreateEmptyProject(string name) =>
        CreateEmptyProject(name, DateTime.Now.Year, "미지정 학기");

    public ProjectRecord CreateEmptyProject(string name, int academicYear, string semesterName)
    {
        if (_repo == null)
            throw new InvalidOperationException("편집 세션에서는 프로젝트를 만들 수 없습니다.");

        var project = _repo.CreateProject(NormalizeProjectName(name), academicYear, semesterName);
        SelectProject(project.Id);
        return project;
    }

    public ProjectRecord CloneProject(string sourceProjectId, string name) =>
        CloneProject(sourceProjectId, name, null, null);

    public ProjectRecord CloneProject(
        string sourceProjectId,
        string name,
        int? academicYear,
        string? semesterName)
    {
        if (_repo == null)
            throw new InvalidOperationException("편집 세션에서는 프로젝트를 복제할 수 없습니다.");

        var project = _repo.CloneProject(sourceProjectId, NormalizeProjectName(name), academicYear, semesterName);
        SelectProject(project.Id);
        return project;
    }

    public void ImportDatabase(string sourcePath)
    {
        _repo!.ReplaceWith(sourcePath);
        ActiveProjectId = _repo.LoadLastActiveProjectId()
            ?? _repo.LoadProjects().FirstOrDefault()?.Id
            ?? ProjectScope.LegacyProjectId;
        Reload();
    }

    public ProjectRecord UpdateCurrentProject(string name, int academicYear, string semesterName)
    {
        if (_repo is null) throw new InvalidOperationException("편집 세션에서는 프로젝트 정보를 수정할 수 없습니다.");
        return _repo.UpdateProject(
            ActiveProjectId,
            NormalizeProjectName(name),
            academicYear,
            semesterName);
    }

    public string SuggestAvailableProjectName(string name, string? excludedProjectId = null)
    {
        var requested = NormalizeProjectName(name);

        var usedNames = LoadProjects()
            .Where(project => !string.Equals(project.Id, excludedProjectId, StringComparison.Ordinal))
            .Select(project => project.Name)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        if (!usedNames.Contains(requested))
            return requested;

        var root = System.Text.RegularExpressions.Regex.Replace(requested, @" \([2-9]\d*\)$", "");
        for (var suffix = 2; ; suffix++)
        {
            var candidate = $"{root} ({suffix})";
            if (!usedNames.Contains(candidate))
                return candidate;
        }
    }

    private static string NormalizeProjectName(string name)
    {
        var normalized = name?.Trim();
        if (string.IsNullOrWhiteSpace(normalized))
            throw new ArgumentException("프로젝트명을 입력하세요.", nameof(name));
        return normalized;
    }

    public ExcelImportPreview PrepareExcelImport(string path)
    {
        try
        {
            var loaded = XlsxLoader.Load(path, AcademicLevels.Normalize(SchedulePolicy.AcademicLevels));
            return new ExcelImportPreview(loaded, loaded.Courses.Count, loaded.Professors.Count, loaded.Rooms.Count,
                Array.Empty<ExcelImportIssue>());
        }
        catch (Exception ex) when (ex is InvalidDataException or IOException)
        {
            return new ExcelImportPreview(null, 0, 0, 0,
                new[] { new ExcelImportIssue(ExcelImportIssueSeverity.Error, ex.Message) });
        }
    }

    public void ApplyExcelImport(ExcelImportPreview preview)
    {
        ArgumentNullException.ThrowIfNull(preview);
        if (!preview.CanApply || preview.ParsedData is null)
            throw new InvalidOperationException("오류가 있는 Excel 미리보기는 적용할 수 없습니다.");
        if (_repo is null)
            throw new InvalidOperationException("세션 작업공간에는 Excel 가져오기를 적용할 수 없습니다.");

        var data = new AppData(preview.ParsedData.Courses, preview.ParsedData.Professors,
            preview.ParsedData.Rooms, new List<CrossGroup>(), new List<RetakeScenario>())
        {
            SchedulePolicy = SchedulePolicy,
        };
        _repo.ReplaceProjectInputFromExcel(data, ActiveProjectId);
        Reload();
    }

    public void AddCourse(Course c) { c.RefreshUnavailableRooms(Rooms); Courses.Add(c); Persist(); }
    public void DeleteCourse(Course course)
    {
        var c = Courses.FirstOrDefault(x => x.Id == course.Id && x.Section == course.Section);
        if (c == null) return;
        if (IsCourseInUse(c))
            throw new InvalidOperationException("이 교과목은 관련 조건에서 사용 중이므로 삭제할 수 없습니다.");
        Courses.Remove(c);
        Persist();
    }

    /// <summary>
    /// Calculates the dependent conditions that must be removed when course rows are
    /// deleted from an existing timetable's in-memory edit session.
    /// </summary>
    public CourseConstraintCleanup PreviewSessionCourseDeletion(IEnumerable<Course> courses)
    {
        var targets = ResolveCourses(courses);
        return CalculateCourseConstraintCleanup(targets);
    }

    /// <summary>
    /// Removes course rows and only the Cross/retake conditions made invalid by the
    /// removal. This is intentionally limited to an in-memory timetable edit session.
    /// </summary>
    public CourseConstraintCleanup DeleteCoursesForSessionEdit(IEnumerable<Course> courses)
    {
        if (!IsSession)
            throw new InvalidOperationException("저장된 시간표 편집 세션에서만 관련 조건을 함께 삭제할 수 있습니다.");

        var targets = ResolveCourses(courses);
        if (targets.Count == 0) return new CourseConstraintCleanup(0, 0);

        var cleanup = CalculateCourseConstraintCleanup(targets);
        foreach (var course in targets)
            Courses.Remove(course);

        var affectedBaseIds = targets
            .Select(course => DomainHelpers.BaseId(course.Id))
            .ToHashSet(StringComparer.Ordinal);
        foreach (var group in CrossGroups
                     .Where(group => ShouldRemoveCrossGroup(group, affectedBaseIds))
                     .ToList())
        {
            CrossGroups.Remove(group);
        }

        foreach (var scenario in RetakeScenarios
                     .Where(scenario => ShouldRemoveRetakeScenario(scenario, affectedBaseIds))
                     .ToList())
        {
            RetakeScenarios.Remove(scenario);
        }

        Persist();
        return cleanup;
    }
    public void UpdateCourse(Course c)
    {
        var idx = IndexOfCourse(c.Id, c.Section);
        if (idx < 0) return;
        var updated = CloneCourse(c);
        updated.RefreshUnavailableRooms(Rooms);
        Courses[idx] = updated;
        Persist();
    }

    public void UpdateCourses(IEnumerable<Course> courses)
    {
        var updates = courses.ToList();
        if (updates.Count == 0) return;

        foreach (var course in updates)
        {
            var idx = IndexOfCourse(course.Id, course.Section);
            if (idx >= 0)
            {
                var updated = CloneCourse(course);
                updated.RefreshUnavailableRooms(Rooms);
                Courses[idx] = updated;
            }
        }
        Persist();
    }

    public void AddProfessor(Professor p) { Professors.Add(p); Persist(); }
    public void DeleteProfessor(string id)
    {
        var p = Professors.FirstOrDefault(x => x.Id == id);
        if (p == null) return;
        foreach (var course in Courses)
        {
            if (string.Equals(course.ProfessorId, id, StringComparison.Ordinal))
                course.ProfessorId = "";
            course.CoteachProfs.RemoveAll(professorId => string.Equals(professorId, id, StringComparison.Ordinal));
        }
        Professors.Remove(p);
        Persist();
    }
    public void UpdateProfessor(Professor p)
    {
        var idx = IndexOfProf(p.Id);
        if (idx < 0) return;
        Professors[idx] = p;
        Persist();
    }

    public void SetProfessorActive(string id, bool isActive)
    {
        var professor = Professors.FirstOrDefault(item => item.Id == id);
        if (professor == null || professor.IsActive == isActive) return;
        professor.IsActive = isActive;
        if (!isActive)
        {
            foreach (var course in Courses)
            {
                if (string.Equals(course.ProfessorId, id, StringComparison.Ordinal))
                    course.ProfessorId = "";
                course.CoteachProfs.RemoveAll(professorId => string.Equals(professorId, id, StringComparison.Ordinal));
            }
        }
        Persist();
    }

    public void AddRoom(Room r) { Rooms.Add(r); RefreshUnavailableRoomRules(); Persist(); }
    public void DeleteRoom(string id)
    {
        var r = Rooms.FirstOrDefault(x => x.Id == id);
        if (r == null) return;
        foreach (var course in Courses)
        {
            course.FixedRooms.RemoveAll(roomId => string.Equals(roomId, id, StringComparison.Ordinal));
            course.UnavailableRooms.RemoveAll(roomId => string.Equals(roomId, id, StringComparison.Ordinal));
        }
        Rooms.Remove(r);
        RefreshUnavailableRoomRules();
        Persist();
    }
    public void UpdateRoom(Room r)
    {
        var idx = Rooms.IndexOf(Rooms.FirstOrDefault(x => x.Id == r.Id) ?? r);
        if (idx < 0) return;
        Rooms[idx] = r;
        RefreshUnavailableRoomRules();
        Persist();
    }

    private void RefreshUnavailableRoomRules()
    {
        foreach (var course in Courses)
            course.RefreshUnavailableRooms(Rooms);
    }

    public void AddCrossGroup(CrossGroup g) { CrossGroups.Add(g); Persist(); }
    public void DeleteCrossGroup(string id)
    {
        var g = CrossGroups.FirstOrDefault(x => x.Id == id);
        if (g == null) return;
        CrossGroups.Remove(g);
        Persist();
    }

    public void AddRetake(RetakeScenario r) { RetakeScenarios.Add(r); Persist(); }
    public void DeleteRetake(int grade, string baseId)
    {
        var r = RetakeScenarios.FirstOrDefault(x => x.CurrentGrade == grade && x.RetakeBaseId == baseId);
        if (r == null) return;
        RetakeScenarios.Remove(r);
        Persist();
    }

    public void UpdateSchedulePolicy(SchedulePolicy policy)
    {
        SchedulePolicy = NormalizeSchedulePolicy(policy);
        Persist();
    }

    public AcademicLevelDefinition AddAcademicLevel(string displayName, string colorHex)
    {
        var name = ValidateAcademicLevelName(displayName, null);
        var definitions = AcademicLevels.Normalize(SchedulePolicy.AcademicLevels).ToList();
        var grade = Math.Max(6, SchedulePolicy.NextAcademicLevelId);
        var graduateIndex = definitions.FindIndex(item => item.Kind == AcademicLevelKind.Graduate);
        var regularCount = definitions.Count(item => item.Kind == AcademicLevelKind.Undergraduate);
        var definition = new AcademicLevelDefinition(
            grade,
            name,
            AcademicLevels.NormalizeColor(colorHex),
            AcademicLevelKind.Undergraduate,
            regularCount + 1);
        definitions.Insert(graduateIndex < 0 ? definitions.Count : graduateIndex, definition);
        UpdateSchedulePolicy(SchedulePolicy with
        {
            AcademicLevels = definitions,
            NextAcademicLevelId = grade + 1,
        });
        return definition;
    }

    public void UpdateAcademicLevel(int grade, string displayName, string colorHex)
    {
        var name = ValidateAcademicLevelName(displayName, grade);
        var definitions = AcademicLevels.Normalize(SchedulePolicy.AcademicLevels).ToList();
        var index = definitions.FindIndex(item => item.Grade == grade);
        if (index < 0)
            throw new InvalidOperationException("수정할 학년을 찾을 수 없습니다.");
        definitions[index] = definitions[index] with
        {
            DisplayName = name,
            ColorHex = AcademicLevels.NormalizeColor(colorHex),
        };
        UpdateSchedulePolicy(SchedulePolicy with { AcademicLevels = definitions });
    }

    public void DeleteAcademicLevel(int grade)
    {
        var definitions = AcademicLevels.Normalize(SchedulePolicy.AcademicLevels).ToList();
        var definition = definitions.FirstOrDefault(item => item.Grade == grade)
            ?? throw new InvalidOperationException("삭제할 학년을 찾을 수 없습니다.");
        if (definition.Kind == AcademicLevelKind.Graduate)
            throw new InvalidOperationException("대학원 학년은 삭제할 수 없습니다.");

        var courseCount = Courses.Count(course => course.Grade == grade || course.SchoolFixedTargetGrade == grade);
        var retakeCount = RetakeScenarios.Count(item => item.CurrentGrade == grade);
        if (courseCount + retakeCount > 0)
            throw new InvalidOperationException($"이 학년을 사용하는 교과목 또는 재수강 설정이 {courseCount + retakeCount}개 있어 삭제할 수 없습니다.");

        definitions.Remove(definition);
        UpdateSchedulePolicy(SchedulePolicy with { AcademicLevels = definitions });
    }

    private string ValidateAcademicLevelName(string displayName, int? currentGrade)
    {
        var name = (displayName ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(name))
            throw new InvalidOperationException("학년 이름을 입력해 주세요.");
        if (AcademicLevels.Normalize(SchedulePolicy.AcademicLevels).Any(item =>
                item.Grade != currentGrade
                && string.Equals(item.DisplayName, name, StringComparison.CurrentCultureIgnoreCase)))
            throw new InvalidOperationException("같은 이름의 학년이 이미 있습니다.");
        return name;
    }

    private static SchedulePolicy NormalizeSchedulePolicy(SchedulePolicy? policy)
    {
        policy ??= SchedulePolicy.Default;
        var levels = AcademicLevels.Normalize(policy.AcademicLevels).ToList();
        return policy with
        {
            AcademicLevels = levels,
            NextAcademicLevelId = Math.Max(policy.NextAcademicLevelId, levels.Max(item => item.Grade) + 1),
        };
    }

    public IReadOnlyList<Course> ExpandedCourses => Courses.ToList();

    public AppData Snapshot() => new(
        Courses.Select(CloneCourse).ToList(),
        Professors.Select(CloneProfessor).ToList(),
        Rooms.Select(CloneRoom).ToList(),
        CrossGroups.Select(CloneCrossGroup).ToList(),
        RetakeScenarios.Select(CloneRetakeScenario).ToList())
    {
        SchedulePolicy = SchedulePolicy,
    };

    public AppData SchedulingSnapshot() => new(
        NormalizeCourseGroupsForScheduling(Courses),
        Professors.Where(professor => professor.IsActive).Select(CloneProfessor).ToList(),
        Rooms.Select(CloneRoom).ToList(),
        CrossGroups.Select(CloneCrossGroup).ToList(),
        RetakeScenarios.Select(CloneRetakeScenario).ToList())
    {
        SchedulePolicy = SchedulePolicy,
    };

    private static List<Course> NormalizeCourseGroupsForScheduling(IEnumerable<Course> courses)
    {
        var normalized = courses.Select(CloneCourse).ToList();
        foreach (var group in normalized
            .GroupBy(course => DomainHelpers.BaseId(course.Id))
            .Where(group => group.Count() > 1))
        {
            var sections = group.OrderBy(course => course.Section).ToList();
            var rep = sections[0];
            foreach (var section in sections.Skip(1))
            {
                section.Name = rep.Name;
                section.Grade = rep.Grade;
                section.HoursPerWeek = rep.HoursPerWeek;
                section.CourseType = rep.CourseType;
                section.Department = rep.Department;
                section.IsFixed = rep.IsFixed;
                section.IsSchoolFixed = rep.IsSchoolFixed;
                section.SchoolFixedTargetGrade = rep.SchoolFixedTargetGrade;
                if (!section.IsFixed)
                    section.FixedSlots.Clear();
                section.FixedRooms = new List<string>(rep.FixedRooms);
                section.UnavailableRooms = new List<string>(rep.UnavailableRooms);
                section.UnavailableRoomRule = rep.UnavailableRoomRule;
                section.BlockStructure = new List<int>(rep.BlockStructure);
                section.CoteachProfs = new List<string>(rep.CoteachProfs);
            }
        }

        return normalized;
    }

    private static Course CloneCourse(Course src) => new()
    {
        Id = src.Id,
        Name = src.Name,
        Grade = src.Grade,
        HoursPerWeek = src.HoursPerWeek,
        CourseType = src.CourseType,
        ProfessorId = src.ProfessorId,
        ExpectedEnrollment = src.ExpectedEnrollment,
        Section = src.Section,
        Department = src.Department,
        FixedRooms = new List<string>(src.FixedRooms),
        UnavailableRooms = new List<string>(src.UnavailableRooms),
        UnavailableRoomRule = src.UnavailableRoomRule,
        BlockStructure = new List<int>(src.BlockStructure),
        IsFixed = src.IsFixed,
        FixedSlots = new List<TimeSlot>(src.FixedSlots),
        IsSchoolFixed = src.IsSchoolFixed,
        SchoolFixedTargetGrade = src.SchoolFixedTargetGrade,
        CoteachProfs = new List<string>(src.CoteachProfs),
    };

    private static Professor CloneProfessor(Professor src) => new()
    {
        Id = src.Id,
        Name = src.Name,
        IsActive = src.IsActive,
        UnavailableSlots = new List<TimeSlot>(src.UnavailableSlots),
        UnavailableRooms = new List<string>(),
    };

    private static Room CloneRoom(Room src) => new()
    {
        Id = src.Id,
        Name = src.Name,
        IsLab = src.IsLab,
        Capacity = src.Capacity,
        IsImportedFromExcel = src.IsImportedFromExcel,
        UnavailableSlots = new List<TimeSlot>(src.UnavailableSlots),
    };

    private static CrossGroup CloneCrossGroup(CrossGroup src) => new()
    {
        Id = src.Id,
        BaseIds = new List<string>(src.BaseIds),
    };

    private static RetakeScenario CloneRetakeScenario(RetakeScenario src) => new()
    {
        CurrentGrade = src.CurrentGrade,
        RetakeBaseId = src.RetakeBaseId,
    };

    private bool IsCourseInUse(Course course)
    {
        var baseId = DomainHelpers.BaseId(course.Id);
        return CrossGroups.Any(g => g.BaseIds.Contains(baseId, StringComparer.Ordinal))
            || RetakeScenarios.Any(r => string.Equals(r.RetakeBaseId, baseId, StringComparison.Ordinal));
    }

    private List<Course> ResolveCourses(IEnumerable<Course> courses)
    {
        var keys = courses
            .Select(course => (course.Id, course.Section))
            .ToHashSet();
        return Courses
            .Where(course => keys.Contains((course.Id, course.Section)))
            .ToList();
    }

    private CourseConstraintCleanup CalculateCourseConstraintCleanup(IReadOnlyList<Course> targets)
    {
        if (targets.Count == 0) return new CourseConstraintCleanup(0, 0);

        var targetKeys = targets
            .Select(course => (course.Id, course.Section))
            .ToHashSet();
        var affectedBaseIds = targets
            .Select(course => DomainHelpers.BaseId(course.Id))
            .ToHashSet(StringComparer.Ordinal);
        var remainingByBaseId = Courses
            .Where(course => !targetKeys.Contains((course.Id, course.Section)))
            .GroupBy(course => DomainHelpers.BaseId(course.Id), StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => group.Count(), StringComparer.Ordinal);

        var crossGroupCount = CrossGroups.Count(group =>
            group.BaseIds.Any(baseId => affectedBaseIds.Contains(baseId)
                && (!remainingByBaseId.TryGetValue(baseId, out var count) || count < 2)));
        var retakeScenarioCount = RetakeScenarios.Count(scenario =>
            affectedBaseIds.Contains(scenario.RetakeBaseId)
            && !remainingByBaseId.ContainsKey(scenario.RetakeBaseId));
        return new CourseConstraintCleanup(crossGroupCount, retakeScenarioCount);
    }

    private bool ShouldRemoveCrossGroup(CrossGroup group, IReadOnlySet<string> affectedBaseIds) =>
        group.BaseIds.Any(baseId => affectedBaseIds.Contains(baseId)
            && Courses.Count(course => DomainHelpers.BaseId(course.Id) == baseId) < 2);

    private bool ShouldRemoveRetakeScenario(RetakeScenario scenario, IReadOnlySet<string> affectedBaseIds) =>
        affectedBaseIds.Contains(scenario.RetakeBaseId)
        && !Courses.Any(course => DomainHelpers.BaseId(course.Id) == scenario.RetakeBaseId);

    private int IndexOfCourse(string id, int section)
    {
        for (int i = 0; i < Courses.Count; i++)
            if (Courses[i].Id == id && Courses[i].Section == section) return i;
        return -1;
    }

    private int IndexOfProf(string id)
    {
        for (int i = 0; i < Professors.Count; i++)
            if (Professors[i].Id == id) return i;
        return -1;
    }

    private void Persist()
    {
        _repo?.SaveAll(Snapshot(), ActiveProjectId);
        RaiseChanged();
    }

    private void RaiseChanged()
    {
        Revision++;
        Changed?.Invoke(this, EventArgs.Empty);
    }
}
