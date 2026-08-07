using System;
using System.Collections.ObjectModel;
using System.Collections.Generic;
using System.IO;
using System.Linq;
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
        };
    }

    public void RefreshInput() => Input.OnNavigatedTo();

    public void RefreshSelection() => Selection.OnNavigatedTo();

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
        if (Manual.Grid.Cells.Count > 0)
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
