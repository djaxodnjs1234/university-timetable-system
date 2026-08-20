using System;
using System.Collections.ObjectModel;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using TimetableScheduler.Scoring;
using TimetableScheduler.Solver;
using Microsoft.Extensions.DependencyInjection;
using TimetableScheduler.Data;
using TimetableScheduler.Navigation;
using TimetableScheduler.ViewModel;
using TimetableScheduler.ViewModel.Pages;
using TimetableScheduler.ViewModel.Services;

namespace TimetableScheduler.Services;

public sealed class SchedulerAppContext
{
    private static readonly TimeSpan WorkspaceReloadCooldown = TimeSpan.FromSeconds(5);
    private DateTime _lastWorkspaceReloadAt = DateTime.MinValue;
    private IReadOnlyList<ReadinessIssueDisplayRow>? _readinessIssuesCache;

    public WorkspaceService Workspace { get; }
    public DataInputViewModel Input { get; }
    public ResultsViewModel Results { get; }
    public TimetableSelectionViewModel Selection { get; }
    public ManualEditViewModel Manual { get; }
    public ObservableCollection<SchedulerActivityRecord> ActivityRecords { get; } = new();
    public SavedTimetableRecord? LastGeneratedTimetable { get; private set; }
    public SchedulingRunBundle? CurrentSchedulingRun { get; private set; }
    private int _runLogSequence;
    private readonly Dictionary<string, TimetableApprovalState> _approvalStates = new(StringComparer.Ordinal);

    public SchedulerAppContext(
        WorkspaceService workspace,
        DataInputViewModel input,
        ResultsViewModel results,
        TimetableSelectionViewModel selection,
        ManualEditViewModel manual)
    {
        Workspace = workspace;
        Input = input;
        Results = results;
        Selection = selection;
        Manual = manual;

        Input.SolveCompleted += (_, ranked) =>
        {
            Results.SetSolutions(ranked, Input.CurrentSnapshot());
            PersistCompletedSchedulingRun(ranked);
        };
        RestoreLatestSchedulingRun();
    }

    public void RefreshInput() => Input.OnNavigatedTo();

    public void RefreshSelection() => Selection.OnNavigatedTo();

    public ProjectRecord StartBlankProject(string name) =>
        StartBlankProject(name, DateTime.Now.Year, "미지정 학기");

    public ProjectRecord StartBlankProject(string name, int academicYear, string semesterName)
    {
        var project = Workspace.CreateEmptyProject(name, academicYear, semesterName);
        ResetForProjectChange();
        return project;
    }

    public ProjectRecord StartProjectFromExcel(string name) => StartBlankProject(name);

    public ProjectRecord StartProjectFromExcel(string name, int academicYear, string semesterName) =>
        StartBlankProject(name, academicYear, semesterName);

    public ProjectRecord CloneProject(string sourceProjectId, string name)
    {
        var project = Workspace.CloneProject(sourceProjectId, name);
        ResetForProjectChange();
        return project;
    }

    public ProjectRecord CloneProject(
        string sourceProjectId,
        string name,
        int academicYear,
        string semesterName)
    {
        var project = Workspace.CloneProject(sourceProjectId, name, academicYear, semesterName);
        ResetForProjectChange();
        return project;
    }

    public void SelectProject(string projectId)
    {
        Workspace.SelectProject(projectId);
        ResetForProjectChange();
    }

    private void ResetForProjectChange()
    {
        _lastWorkspaceReloadAt = DateTime.UtcNow;
        LastGeneratedTimetable = null;
        CurrentSchedulingRun = null;
        _runLogSequence = 0;
        Results.SetSolutions(Array.Empty<RankedSolution>(), Workspace.SchedulingSnapshot());
        RefreshInput();
        RefreshSelection();
        InvalidateReadinessIssues();
    }

    public void RefreshWorkspace(bool force = false)
    {
        var now = DateTime.UtcNow;
        if (!force && now - _lastWorkspaceReloadAt < WorkspaceReloadCooldown)
            return;

        Workspace.Reload();
        _lastWorkspaceReloadAt = now;
        InvalidateReadinessIssues();
    }

    public IReadOnlyList<ReadinessIssueDisplayRow> GetReadinessIssues(bool force = false)
    {
        if (force)
            InvalidateReadinessIssues();

        return _readinessIssuesCache ??= SchedulerDisplayText.BuildReadinessIssues(this);
    }

    public void InvalidateReadinessIssues() => _readinessIssuesCache = null;

    public SchedulingRunRecord BeginSchedulingRun()
    {
        var run = new SchedulingRunRecord(
            Guid.NewGuid().ToString(), Workspace.ActiveProjectId, DateTime.UtcNow, null, "RUNNING",
            Math.Max(1, Input.TotalSolutions), Math.Max(1, Input.TimeLimitSec),
            Math.Clamp(Input.DiversityLevel, 1, 3), Input.RandomSeed,
            Math.Clamp(Input.ExistingTimetableRetentionRate, 0, 100),
            Math.Max(0, Input.PreferenceWeight),
            JsonSerializer.Serialize(Input.CurrentSnapshot()));
        Workspace.CreateSchedulingRun(run);
        CurrentSchedulingRun = new SchedulingRunBundle(run, Array.Empty<SchedulingRunLogRecord>(),
            Array.Empty<SchedulingCandidateRecord>(), Array.Empty<SchedulingCandidateAssignmentRecord>());
        _runLogSequence = 0;
        AddSchedulingRunLog("INFO", "자동 편성 실행을 시작했습니다.");
        return run;
    }

    public void AddSchedulingRunLog(string level, string message)
    {
        if (CurrentSchedulingRun is null || string.IsNullOrWhiteSpace(message)) return;
        var log = new SchedulingRunLogRecord(Guid.NewGuid().ToString(), CurrentSchedulingRun.Run.Id,
            DateTime.UtcNow, level, message.Trim(), ++_runLogSequence);
        Workspace.AddSchedulingRunLog(log);
        CurrentSchedulingRun = CurrentSchedulingRun with { Logs = CurrentSchedulingRun.Logs.Append(log).ToList() };
    }

    public void FinishSchedulingRun(string status, string message)
    {
        if (CurrentSchedulingRun is null) return;
        AddSchedulingRunLog(status == "FAILED" ? "ERROR" : "INFO", message);
        Workspace.CompleteSchedulingRun(CurrentSchedulingRun.Run.Id, status,
            Array.Empty<SchedulingCandidateRecord>(), Array.Empty<SchedulingCandidateAssignmentRecord>());
        CurrentSchedulingRun = Workspace.GetLatestSchedulingRun();
    }

    private void PersistCompletedSchedulingRun(IReadOnlyList<RankedSolution> ranked)
    {
        if (CurrentSchedulingRun is null) return;
        var candidates = new List<SchedulingCandidateRecord>();
        var assignments = new List<SchedulingCandidateAssignmentRecord>();
        for (var rank = 0; rank < ranked.Count; rank++)
        {
            var solution = ranked[rank];
            var candidateId = $"{CurrentSchedulingRun.Run.Id}:candidate:{rank + 1}";
            candidates.Add(new SchedulingCandidateRecord(candidateId, CurrentSchedulingRun.Run.Id, rank + 1,
                solution.Score.Total, solution.Score.Sc01, solution.Score.Sc02, solution.Score.Sc03, solution.Score.Sc04,
                JsonSerializer.Serialize(solution.LunchPeriodsByDay ?? new Dictionary<int, int>())));
            for (var index = 0; index < solution.Assignment.Count; index++)
            {
                var row = solution.Assignment[index];
                assignments.Add(new SchedulingCandidateAssignmentRecord(candidateId, index, row.CourseId,
                    row.Day, row.Period, row.RoomId, row.AssignmentId));
            }
        }
        Workspace.CompleteSchedulingRun(CurrentSchedulingRun.Run.Id, "COMPLETED", candidates, assignments);
        CurrentSchedulingRun = Workspace.GetLatestSchedulingRun();
        _runLogSequence = CurrentSchedulingRun?.Logs.Count ?? 0;
        AddSchedulingRunLog("INFO", $"후보 {ranked.Count}개 생성을 완료했습니다.");
    }

    public bool RestoreLatestSchedulingRun()
    {
        var bundle = Workspace.GetLatestSchedulingRun();
        CurrentSchedulingRun = bundle;
        _runLogSequence = bundle?.Logs.Count ?? 0;
        if (bundle is null || bundle.Candidates.Count == 0) return false;
        var snapshot = JsonSerializer.Deserialize<AppData>(bundle.Run.SnapshotJson) ?? Workspace.SchedulingSnapshot();
        var ranked = bundle.Candidates.OrderBy(row => row.Rank).Select(candidate =>
        {
            var assignment = bundle.Assignments.Where(row => row.CandidateId == candidate.Id)
                .OrderBy(row => row.Sequence)
                .Select(row => new SolutionAssignment(row.CourseId, row.Day, row.Period, row.RoomId, row.AssignmentId)).ToList();
            var lunch = JsonSerializer.Deserialize<Dictionary<int, int>>(candidate.LunchPeriodsJson);
            return new RankedSolution(assignment,
                new SolutionScore(candidate.Sc01, candidate.Sc02, candidate.Sc03, candidate.Sc04, candidate.TotalScore), lunch);
        }).ToList();
        Results.SetSolutions(ranked, snapshot);
        return true;
    }

    public SavedTimetableRecord? PromoteSelectedCandidate(string? name = null)
    {
        var bundle = CurrentSchedulingRun;
        var selected = Results.SelectedSolution;
        if (bundle is null || selected is null) return null;
        var index = Results.Solutions.IndexOf(selected);
        if (index < 0 || index >= bundle.Candidates.Count) return null;
        var candidate = bundle.Candidates.OrderBy(row => row.Rank).ElementAt(index);
        var record = Workspace.PromoteSchedulingCandidate(bundle.Run.Id, candidate.Id,
            string.IsNullOrWhiteSpace(name) ? $"선택 후보 시간표 {DateTime.Now:yyyy-MM-dd HH:mm}" : name.Trim());
        CurrentSchedulingRun = Workspace.GetLatestSchedulingRun();
        Selection.SelectedTimetable = record;
        LastGeneratedTimetable = record;
        return record;
    }

    public bool StartManualEditFromSelectedSolution(string saveName = "")
    {
        if (Results.SelectedSolution == null)
            return false;

        var resolvedSaveName = string.IsNullOrWhiteSpace(saveName)
            ? $"수동 편집 시간표 {DateTime.Now:yyyy-MM-dd HH:mm}"
            : saveName;
        Manual.LoadFromSnapshot(
            Results.CurrentSnapshot,
            Results.SelectedSolution,
            resolvedSaveName);
        return true;
    }

    public void StartNewManualTimetable()
    {
        Selection.SelectedTimetable = null;
        Manual.LoadFromSnapshot(
            Workspace.SchedulingSnapshot(),
            new RankedSolution(
                Array.Empty<SolutionAssignment>(),
                new SolutionScore(0, 0, 0, 0, 0)),
            $"새 시간표 {DateTime.Now:yyyy-MM-dd HH:mm}");
    }

    public bool StartManualEditFromSavedTimetable(SavedTimetableRecord? record)
    {
        if (record == null)
            return false;

        Selection.SelectedTimetable = record;
        Input.LoadForExistingTimetable(record);
        Manual.LoadFromSavedTimetable(record);
        RecordActivity(
            "시간표 불러오기",
            record.Name,
            "수동 편집에서 저장된 시간표를 불러왔습니다.",
            AppRoute.ManualEdit,
            record.Id);
        return true;
    }

    public SavedTimetableRecord? SaveSelectedGeneratedTimetable(string? name = null)
    {
        if (Results.SelectedSolution is null)
            return null;

        var record = Workspace.SaveTimetable(
            string.IsNullOrWhiteSpace(name)
                ? $"자동 생성 시간표 {DateTime.Now:yyyy-MM-dd HH:mm}"
                : name.Trim(),
            Results.SelectedSolution.Assignment,
            snapshot: Results.CurrentSnapshot,
            lunchPeriodsByDay: Results.SelectedSolution.LunchPeriodsByDay);

        LastGeneratedTimetable = record;
        Selection.SelectedTimetable = record;
        RecordActivity(
            "시간표 저장",
            record.Name,
            $"자동 생성 결과를 저장했습니다. 수업 {record.Assignments.Count}개.",
            AppRoute.TimetableViewer,
            record.Id);
        _lastWorkspaceReloadAt = DateTime.UtcNow;
        InvalidateReadinessIssues();
        return record;
    }

    public SavedTimetableRecord? SelectSavedTimetable(string? id)
    {
        RefreshSelection();

        var record = string.IsNullOrWhiteSpace(id)
            ? Selection.SelectedTimetable ?? Workspace.SavedTimetables.FirstOrDefault()
            : Workspace.SavedTimetables.FirstOrDefault(item => item.Id == id)
                ?? Workspace.SavedTimetables.FirstOrDefault();

        Selection.SelectedTimetable = record;
        return record;
    }

    public bool EnsureManualEditLoaded()
    {
        if (Manual.BaseSolution != null)
            return true;

        if (StartManualEditFromSelectedSolution())
            return true;

        RefreshSelection();
        var record = Selection.SelectedTimetable
            ?? Workspace.SavedTimetables.FirstOrDefault();
        return StartManualEditFromSavedTimetable(record);
    }

    public SchedulerActivityRecord RecordActivity(
        string category,
        string title,
        string description,
        string? routeKey = null,
        string? timetableId = null)
    {
        var record = new SchedulerActivityRecord(
            DateTime.Now,
            category,
            title,
            description,
            routeKey,
            timetableId);
        ActivityRecords.Insert(0, record);
        if (!string.IsNullOrWhiteSpace(timetableId)
            && Workspace.SavedTimetables.Any(item => string.Equals(item.Id, timetableId, StringComparison.Ordinal)))
        {
            Workspace.AddSavedTimetableActivity(new SavedTimetableActivityRecord(
                Guid.NewGuid().ToString(),
                timetableId,
                record.CreatedAt,
                category,
                description,
                routeKey));
        }
        return record;
    }

    public void RecordActivityForSelectedTimetable(
        string category,
        string description,
        string? routeKey = null)
    {
        var timetable = Selection.SelectedTimetable;
        if (timetable is null)
            return;

        RecordActivity(category, timetable.Name, description, routeKey, timetable.Id);
    }

    public IReadOnlyList<SchedulerActivityRecord> BuildTimetableActivityHistory(string timetableId)
    {
        var timetable = Workspace.SavedTimetables
            .FirstOrDefault(item => string.Equals(item.Id, timetableId, StringComparison.Ordinal));
        if (timetable is null)
            return Array.Empty<SchedulerActivityRecord>();

        var history = Workspace.GetSavedTimetableActivities(timetableId)
            .Select(activity => new SchedulerActivityRecord(
                activity.CreatedAt,
                activity.Category,
                timetable.Name,
                activity.Description,
                activity.RouteKey,
                timetableId))
            .ToList();
        if (history.Count > 0)
            return history;

        return new[]
        {
            new SchedulerActivityRecord(
                timetable.CreatedAt,
                "시간표 저장",
                timetable.Name,
                "저장된 시간표입니다.",
                AppRoute.TimetableViewer,
                timetable.Id),
        };
    }

    public IReadOnlyList<SchedulerActivityRecord> BuildActivityHistory()
    {
        var savedActivityIds = ActivityRecords
            .Where(record => string.Equals(record.Category, "시간표 저장", StringComparison.Ordinal)
                && !string.IsNullOrWhiteSpace(record.TimetableId))
            .Select(record => record.TimetableId!)
            .ToHashSet(StringComparer.Ordinal);
        var savedRows = Workspace.SavedTimetables
            .Where(record => !savedActivityIds.Contains(record.Id))
            .Select(record =>
            new SchedulerActivityRecord(
                record.CreatedAt,
                "시간표 저장",
                record.Name,
                $"저장 시간표를 만들었습니다. 수업 {record.Assignments.Count}개 · Cross {record.ManualCrossLinks?.Count ?? 0}개.",
                AppRoute.TimetableViewer,
                record.Id));

        return ActivityRecords
            .Concat(savedRows)
            .OrderByDescending(record => record.CreatedAt)
            .ToList();
    }

    public TimetableApprovalState? GetApprovalState(string? timetableId) =>
        string.IsNullOrWhiteSpace(timetableId)
            ? null
            : _approvalStates.GetValueOrDefault(timetableId);

    public TimetableApprovalState ApproveTimetable(
        SavedTimetableRecord record,
        string reviewer,
        string comment)
    {
        var state = new TimetableApprovalState(
            record.Id,
            record.Name,
            "승인됨",
            reviewer,
            comment,
            DateTime.Now,
            IsConfirmed: false);
        _approvalStates[record.Id] = state;
        RecordActivity(
            "승인",
            record.Name,
            string.IsNullOrWhiteSpace(comment)
                ? $"{reviewer} 사용자가 시간표를 승인했습니다."
                : $"{reviewer} 사용자가 시간표를 승인했습니다. 의견: {comment}",
            AppRoute.Approval,
            record.Id);
        return state;
    }

    public TimetableApprovalState RejectTimetable(
        SavedTimetableRecord record,
        string reviewer,
        string comment)
    {
        var state = new TimetableApprovalState(
            record.Id,
            record.Name,
            "반려",
            reviewer,
            comment,
            DateTime.Now,
            IsConfirmed: false);
        _approvalStates[record.Id] = state;
        RecordActivity(
            "반려",
            record.Name,
            string.IsNullOrWhiteSpace(comment)
                ? $"{reviewer} 사용자가 시간표를 반려했습니다."
                : $"{reviewer} 사용자가 시간표를 반려했습니다. 의견: {comment}",
            AppRoute.Approval,
            record.Id);
        return state;
    }

    public TimetableApprovalState ConfirmTimetable(
        SavedTimetableRecord record,
        string reviewer,
        string comment)
    {
        var state = new TimetableApprovalState(
            record.Id,
            record.Name,
            "최종 확정",
            reviewer,
            comment,
            DateTime.Now,
            IsConfirmed: true);
        _approvalStates[record.Id] = state;
        Selection.SelectedTimetable = record;
        RecordActivity(
            "확정",
            record.Name,
            string.IsNullOrWhiteSpace(comment)
                ? $"{reviewer} 사용자가 시간표를 최종 확정했습니다."
                : $"{reviewer} 사용자가 시간표를 최종 확정했습니다. 의견: {comment}",
            AppRoute.Export,
            record.Id);
        return state;
    }
}

public sealed record SchedulerActivityRecord(
    DateTime CreatedAt,
    string Category,
    string Title,
    string Description,
    string? RouteKey = null,
    string? TimetableId = null);

public sealed record TimetableApprovalState(
    string TimetableId,
    string TimetableName,
    string Status,
    string Reviewer,
    string Comment,
    DateTime UpdatedAt,
    bool IsConfirmed);

public static class SchedulerAppServices
{
    private const string DbFileName = "timetable.db";

    public static IServiceProvider Configure()
    {
        var dataDir = FindDataDir();
        var dbPath = Path.Combine(dataDir, DbFileName);

        var services = new ServiceCollection();
        services.AddTimetableScheduler(dbPath);
        services.AddSingleton<IConflictDialogService, WinUiConflictDialogService>();
        services.AddSingleton<SchedulerAppContext>();

        var provider = services.BuildServiceProvider();
        AutoImportIfEmpty(provider, dataDir);
        provider.GetRequiredService<SchedulerAppContext>().RefreshInput();
        return provider;
    }

    private static void AutoImportIfEmpty(IServiceProvider provider, string dataDir)
    {
        var workspace = provider.GetRequiredService<WorkspaceService>();
        if (workspace.Courses.Count > 0)
            return;

        var xlsxPath = Directory
            .EnumerateFiles(dataDir, "*.xlsx")
            .OrderBy(path => path, StringComparer.OrdinalIgnoreCase)
            .FirstOrDefault();
        if (xlsxPath == null)
            return;

        workspace.ImportFromXlsx(xlsxPath);
    }

    private static string FindDataDir()
    {
        var dir = AppContext.BaseDirectory;
        for (var i = 0; i < 10 && !string.IsNullOrWhiteSpace(dir); i++)
        {
            var direct = Path.Combine(dir, "data");
            if (Directory.Exists(direct))
                return direct;

            var wpfData = Path.Combine(dir, "wpf", "data");
            if (Directory.Exists(wpfData))
                return wpfData;

            dir = Path.GetDirectoryName(dir);
        }

        var fallback = Path.Combine(AppContext.BaseDirectory, "data");
        Directory.CreateDirectory(fallback);
        return fallback;
    }
}
