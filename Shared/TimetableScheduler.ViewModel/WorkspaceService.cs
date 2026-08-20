using System.Collections.ObjectModel;
using TimetableScheduler.Data;
using TimetableScheduler.Domain;
using TimetableScheduler.Solver;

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

    /// <summary>True for a session workspace (snapshot-backed, no DB persistence).</summary>
    public bool IsSession => _repo == null;
    public long Revision { get; private set; }

    public event EventHandler? Changed;

    public WorkspaceService(SqliteRepository repo)
    {
        _repo = repo;
        ActiveProjectId = ProjectScope.LegacyProjectId;
        _repo.EnsureCreated();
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
        SchedulePolicy = data.SchedulePolicy;
        Courses.Clear();
        foreach (var c in data.Courses) Courses.Add(CloneCourse(c));
        Professors.Clear();
        foreach (var p in data.Professors) Professors.Add(CloneProfessor(p));
        Rooms.Clear();
        foreach (var r in data.Rooms) Rooms.Add(CloneRoom(r));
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
        SchedulePolicy = data.SchedulePolicy;
        Courses.Clear();
        foreach (var c in data.Courses) Courses.Add(c);
        Professors.Clear();
        foreach (var p in data.Professors) Professors.Add(p);
        Rooms.Clear();
        foreach (var r in data.Rooms) Rooms.Add(r);
        _importedRoomIds.Clear();
        CrossGroups.Clear();
        foreach (var g in data.CrossGroups) CrossGroups.Add(g);
        RetakeScenarios.Clear();
        foreach (var r in data.RetakeScenarios) RetakeScenarios.Add(r);
        SavedTimetables.Clear();
        foreach (var t in _repo.LoadSavedTimetables(ActiveProjectId)) SavedTimetables.Add(t);
        RaiseChanged();
    }

    // SaveTimetable / DeleteSavedTimetable / Export/ImportDatabase are global-only:
    // a session workspace (_repo == null) is never expected to call them.
    public SavedTimetableRecord SaveTimetable(
        string name,
        IReadOnlyList<SolutionAssignment> assignments,
        IReadOnlyList<SavedManualCrossLinkRow>? manualCrossLinks = null,
        AppData? snapshot = null,
        string? id = null,
        IReadOnlyDictionary<int, int>? lunchPeriodsByDay = null)
    {
        var rows = assignments
            .Select(a => new TimetableAssignmentRow(a.CourseId, a.Day, a.Period, a.RoomId, a.AssignmentId))
            .ToList();
        var snapshotJson = System.Text.Json.JsonSerializer.Serialize(snapshot ?? Snapshot());
        var recordId = string.IsNullOrWhiteSpace(id) ? Guid.NewGuid().ToString() : id;
        var record = new SavedTimetableRecord(
            recordId,
            name,
            DateTime.Now,
            rows,
            manualCrossLinks?.ToList() ?? new List<SavedManualCrossLinkRow>(),
            snapshotJson,
            lunchPeriodsByDay == null
                ? null
                : new Dictionary<int, int>(lunchPeriodsByDay));
        _repo!.UpsertSavedTimetable(record, ActiveProjectId);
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
    public IReadOnlyList<TimetableVersionRecord> GetTimetableVersions(string savedTimetableId) =>
        _repo?.LoadTimetableVersions(savedTimetableId) ?? Array.Empty<TimetableVersionRecord>();
    public SavedTimetableRecord PromoteSchedulingCandidate(string runId, string candidateId, string name)
    {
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
        _repo.SaveProfessorTimePreferences(ActiveProjectId, professorId, preferences);
        RaiseChanged();
    }

    public IReadOnlyList<RoomAvailabilityRecord> GetRoomAvailability(string roomId) =>
        _repo?.LoadRoomAvailability(ActiveProjectId, roomId)
        ?? Array.Empty<RoomAvailabilityRecord>();

    public void SaveRoomAvailability(string roomId, IEnumerable<RoomAvailabilityRecord> availability)
    {
        if (_repo == null)
            throw new InvalidOperationException("세션 작업공간에서는 강의실 가용시간을 저장할 수 없습니다.");
        _repo.SaveRoomAvailability(ActiveProjectId, roomId, availability);
        RaiseChanged();
    }

    public void ExportDatabase(string destPath) => _repo!.ExportTo(destPath);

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
        Reload();
    }

    public ProjectRecord CreateEmptyProject(string name) =>
        CreateEmptyProject(name, DateTime.Now.Year, "미지정 학기");

    public ProjectRecord CreateEmptyProject(string name, int academicYear, string semesterName)
    {
        if (_repo == null)
            throw new InvalidOperationException("편집 세션에서는 프로젝트를 만들 수 없습니다.");

        var project = _repo.CreateProject(name, academicYear, semesterName);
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

        var project = _repo.CloneProject(sourceProjectId, name, academicYear, semesterName);
        SelectProject(project.Id);
        return project;
    }

    public void ImportDatabase(string sourcePath)
    {
        _repo!.ReplaceWith(sourcePath);
        Reload();
    }

    public void ImportFromXlsx(string path)
    {
        var loaded = XlsxLoader.Load(path);
        Courses.Clear();
        foreach (var c in loaded.Courses) Courses.Add(c);
        Professors.Clear();
        foreach (var p in loaded.Professors) Professors.Add(p);
        Rooms.Clear();
        foreach (var r in loaded.Rooms) Rooms.Add(r);
        _importedRoomIds.Clear();
        foreach (var room in loaded.Rooms)
            room.IsImportedFromExcel = true;
        foreach (var roomId in loaded.Rooms.Select(r => r.Id).Where(id => !string.IsNullOrWhiteSpace(id)))
            _importedRoomIds.Add(roomId);
        CrossGroups.Clear();
        RetakeScenarios.Clear();
        Persist();
    }

    public void AddCourse(Course c) { Courses.Add(c); Persist(); }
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
        Courses[idx] = CloneCourse(c);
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
                Courses[idx] = CloneCourse(course);
        }
        Persist();
    }

    public void AddProfessor(Professor p) { Professors.Add(p); Persist(); }
    public void DeleteProfessor(string id)
    {
        var p = Professors.FirstOrDefault(x => x.Id == id);
        if (p == null) return;
        if (IsProfessorInUse(id))
            throw new InvalidOperationException("이 교수는 교과목 또는 설정에서 사용 중이므로 삭제할 수 없습니다.");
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

    public void AddRoom(Room r) { Rooms.Add(r); Persist(); }
    public void DeleteRoom(string id)
    {
        var r = Rooms.FirstOrDefault(x => x.Id == id);
        if (r == null) return;
        if (IsRoomInUse(id))
            throw new InvalidOperationException("이 강의실은 교과목 또는 교수 설정에서 사용 중이므로 삭제할 수 없습니다.");
        Rooms.Remove(r);
        Persist();
    }
    public void UpdateRoom(Room r)
    {
        var idx = Rooms.IndexOf(Rooms.FirstOrDefault(x => x.Id == r.Id) ?? r);
        if (idx < 0) return;
        Rooms[idx] = r;
        Persist();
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
        SchedulePolicy = policy;
        Persist();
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
        Professors.Select(CloneProfessor).ToList(),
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

    private bool IsProfessorInUse(string id)
    {
        if (Courses.Any(c =>
            string.Equals(c.ProfessorId, id, StringComparison.Ordinal)
            || c.CoteachProfs.Contains(id, StringComparer.Ordinal)))
            return true;

        var professor = Professors.FirstOrDefault(p => string.Equals(p.Id, id, StringComparison.Ordinal));
        return professor != null
            && professor.UnavailableSlots.Count > 0;
    }

    private bool IsRoomInUse(string id) =>
        Courses.Any(c =>
            c.FixedRooms.Contains(id, StringComparer.Ordinal)
            || c.UnavailableRooms.Contains(id, StringComparer.Ordinal));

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
