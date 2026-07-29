using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.Extensions.DependencyInjection;
using TimetableScheduler.Data;
using TimetableScheduler.ViewModel;
using TimetableScheduler.ViewModel.Pages;
using TimetableScheduler.ViewModel.Services;

namespace TimetableScheduler.Services;

public sealed class SchedulerAppContext
{
    private static readonly TimeSpan WorkspaceReloadCooldown = TimeSpan.FromSeconds(5);
    private readonly SqliteRepository _repo;
    private DateTime _lastWorkspaceReloadAt = DateTime.MinValue;
    private IReadOnlyList<ReadinessIssueDisplayRow>? _readinessIssuesCache;

    public WorkspaceService Workspace { get; }
    public DataInputViewModel Input { get; }
    public ResultsViewModel Results { get; }
    public TimetableSelectionViewModel Selection { get; }
    public ManualEditViewModel Manual { get; }
    public SchedulerCurrentUser CurrentUser { get; private set; } = SchedulerCurrentUser.Development;
    public SavedTimetableRecord? LastGeneratedTimetable { get; private set; }

    public SchedulerAppContext(
        SqliteRepository repo,
        WorkspaceService workspace,
        DataInputViewModel input,
        ResultsViewModel results,
        TimetableSelectionViewModel selection,
        ManualEditViewModel manual)
    {
        _repo = repo;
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

    public void SignIn(string accountId, bool isDevelopmentSkip)
    {
        var normalizedAccountId = string.IsNullOrWhiteSpace(accountId)
            ? "dev@local"
            : accountId.Trim();
        var name = isDevelopmentSkip
            ? "개발 사용자"
            : DisplayNameFromAccount(normalizedAccountId);

        CurrentUser = new SchedulerCurrentUser(
            name,
            isDevelopmentSkip ? "개발 단계" : "학교 계정",
            normalizedAccountId);
    }

    public void SignOut()
    {
        CurrentUser = SchedulerCurrentUser.Development;
    }

    public IReadOnlyList<AppUserRecord> GetRegisteredUsers() => _repo.LoadUsers();

    public bool TrySignIn(string accountId, string password, out string message)
    {
        message = "";
        var normalizedAccountId = NormalizeAccountId(accountId);
        if (string.IsNullOrWhiteSpace(normalizedAccountId) || string.IsNullOrWhiteSpace(password))
        {
            message = "아이디와 비밀번호를 입력해 주세요.";
            return false;
        }

        var user = _repo.FindUserByCredentials(normalizedAccountId, password);
        if (user == null)
        {
            message = "아이디 또는 비밀번호가 일치하지 않습니다.";
            return false;
        }

        CurrentUser = new SchedulerCurrentUser(
            user.DisplayName,
            "가입 사용자",
            user.Id);
        return true;
    }

    public bool TryRegister(string accountId, string password, out string message)
    {
        message = "";
        var normalizedAccountId = NormalizeAccountId(accountId);
        if (string.IsNullOrWhiteSpace(normalizedAccountId) || string.IsNullOrWhiteSpace(password))
        {
            message = "아이디와 비밀번호를 입력해 주세요.";
            return false;
        }

        var displayName = DisplayNameFromAccount(normalizedAccountId);
        if (!_repo.TryCreateUser(normalizedAccountId, password, displayName))
        {
            message = "이미 가입된 아이디입니다.";
            return false;
        }

        CurrentUser = new SchedulerCurrentUser(displayName, "가입 사용자", normalizedAccountId);
        return true;
    }

    private static string NormalizeAccountId(string accountId) => accountId.Trim();

    private static string DisplayNameFromAccount(string accountId)
    {
        var atIndex = accountId.IndexOf('@');
        var displayName = atIndex > 0 ? accountId[..atIndex] : accountId;
        return string.IsNullOrWhiteSpace(displayName) ? "사용자" : displayName;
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

        Manual.LoadFromSnapshot(
            Results.CurrentSnapshot,
            Results.SelectedSolution,
            saveName);
        return true;
    }

    public bool StartManualEditFromSavedTimetable(SavedTimetableRecord? record)
    {
        if (record == null)
            return false;

        Selection.SelectedTimetable = record;
        Input.LoadForExistingTimetable(record);
        Manual.LoadFromSavedTimetable(record);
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
}

public sealed record SchedulerCurrentUser(string Name, string Role, string Email)
{
    public static SchedulerCurrentUser Development { get; } =
        new("개발 사용자", "개발 단계", "dev@local");
}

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
