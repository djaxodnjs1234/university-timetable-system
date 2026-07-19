using System;
using System.IO;
using System.Linq;
using Microsoft.Extensions.DependencyInjection;
using TimetableScheduler.Data;
using TimetableScheduler.ViewModel;
using TimetableScheduler.ViewModel.Pages;

namespace TimetableScheduler.Services;

public sealed class SchedulerAppContext
{
    public WorkspaceService Workspace { get; }
    public DataInputViewModel Input { get; }
    public ResultsViewModel Results { get; }
    public TimetableSelectionViewModel Selection { get; }
    public ManualEditViewModel Manual { get; }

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

public static class SchedulerAppServices
{
    private const string DbFileName = "timetable.db";

    public static IServiceProvider Configure()
    {
        var dataDir = FindDataDir();
        var dbPath = Path.Combine(dataDir, DbFileName);

        var services = new ServiceCollection();
        services.AddTimetableScheduler(dbPath);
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
