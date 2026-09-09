using System.IO;
using System.Runtime.CompilerServices;

namespace TimetableScheduler.Wpf.Tests;

public class WinUiNavigationAndLayoutContractTests
{
    [Fact]
    public void ValidationReport_OnlyLoadsCurrentTimetableRows()
    {
        var source = ReadWinUiFile("Views", "Pages", "ValidationReportPage.xaml.cs");

        Assert.Contains("var currentTimetableId = _context.CurrentTimetableId;", source);
        Assert.Contains("Where(timetable => string.Equals(timetable.Id, currentTimetableId, StringComparison.Ordinal))", source);
    }

    [Fact]
    public void Sidebar_UsesSeparatedGroupsAndFlatFullWidthButtons()
    {
        var sidebar = ReadWinUiFile("Controls", "AppSidebar.xaml");
        var navigation = ReadWinUiFile("Styles", "Navigation.xaml");

        Assert.Contains("<StackPanel Spacing=\"{StaticResource Space16}\">", sidebar);
        Assert.Contains("x:Name=\"TimetableNavigationSection\"", sidebar);
        Assert.Contains("x:Name=\"DataNavigationSection\"", sidebar);
        Assert.Contains("<StackPanel Spacing=\"0\">", sidebar);
        Assert.Contains("<Setter Property=\"HorizontalAlignment\" Value=\"Stretch\" />", navigation);
        Assert.Contains("<Setter Property=\"CornerRadius\" Value=\"0\" />", navigation);
        Assert.Contains("<Setter Property=\"Shadow\" Value=\"{x:Null}\" />", navigation);

        var codeBehind = ReadWinUiFile("Controls", "AppSidebar.xaml.cs");
        Assert.Contains("TimetableNavigationSection.Visibility = isVisible ? Visibility.Visible : Visibility.Collapsed;", codeBehind);
        Assert.Contains("DataNavigationSection.Visibility = isVisible ? Visibility.Visible : Visibility.Collapsed;", codeBehind);
    }

    [Fact]
    public void AutoScheduleSettings_LeavesBottomSpaceAfterActions()
    {
        var xaml = ReadWinUiFile("Views", "Pages", "AutoScheduleSettingsPage.xaml");

        Assert.Contains("HorizontalAlignment=\"Right\" Spacing=\"{StaticResource Space12}\" Margin=\"0,0,0,12\"", xaml);
    }

    [Fact]
    public void FirstEntry_RoutesThroughOnboardingOrShellProjectList()
    {
        var mainWindow = ReadWinUiFile("MainWindow.xaml.cs");
        var shell = ReadWinUiFile("Views", "ShellPage.xaml.cs");

        Assert.Contains("SchoolOnboardingSettings.IsCompleted", mainWindow);
        Assert.Contains("? typeof(ShellPage)", mainWindow);
        Assert.Contains(": typeof(SchoolOnboardingPage)", mainWindow);
        Assert.Contains("NavigationService.Instance.Navigate(AppRoute.ProjectList);", shell);
    }

    [Fact]
    public void TimetableCreationWorkflow_ExitsThroughBackSidebarAndExplicitCancel()
    {
        var navigationService = ReadWinUiFile("Services", "NavigationService.cs");
        var shell = ReadWinUiFile("Views", "ShellPage.xaml.cs");
        var navigationIntent = ReadWinUiFile("Views", "Pages", "NavigationIntent.cs");

        Assert.Contains("NavigateExitingTimetableCreationWorkflow", navigationService);
        Assert.Contains("GoBackExitingTimetableCreationWorkflow", navigationService);
        Assert.Contains("context.EndTimetableCreationWorkflow();", navigationService);
        Assert.Contains("if (!navigated && wasActive)", navigationService);
        Assert.Contains("context.BeginTimetableCreationWorkflow();", navigationService);
        Assert.Contains("NavigationService.Instance.NavigateExitingTimetableCreationWorkflow(routeKey);", shell);
        Assert.Contains("NavigationService.Instance.GoBackExitingTimetableCreationWorkflow();", shell);
        Assert.Contains("name == \"CancelAutoScheduleSettingsButton\"", navigationIntent);
        Assert.Contains("NavigationService.Instance.GoBackExitingTimetableCreationWorkflow()", navigationIntent);
    }

    private static string ReadWinUiFile(params string[] relativeParts)
    {
        foreach (var start in new[]
                 {
                     AppContext.BaseDirectory,
                     Directory.GetCurrentDirectory(),
                     Path.GetDirectoryName(GetSourceFilePath()) ?? ""
                 })
        {
            var directory = new DirectoryInfo(start);
            while (directory is not null)
            {
                var parts = new[] { directory.FullName, "TimetableScheduler" }.Concat(relativeParts).ToArray();
                var candidate = Path.Combine(parts);
                if (File.Exists(candidate))
                    return File.ReadAllText(candidate);

                directory = directory.Parent;
            }
        }

        throw new FileNotFoundException($"Could not find WinUI file: {Path.Combine(relativeParts)}");
    }

    private static string GetSourceFilePath([CallerFilePath] string sourceFile = "") => sourceFile;
}
