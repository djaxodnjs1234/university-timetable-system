using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using TimetableScheduler.Navigation;
using TimetableScheduler.Services;
using Windows.Storage.Pickers;
using WinRT.Interop;

namespace TimetableScheduler.Views.Pages;

public enum NewProjectStartMethod
{
    Blank,
    Duplicate,
    Excel,
}

public sealed record NewProjectSetupRequest(
    NewProjectStartMethod Method,
    string? SourceProjectId = null,
    string? ExcelFilePath = null);
public sealed record ProjectListRequest(bool SelectDuplicateSource = false);
public sealed record FinalizedTimetableCollectionRequest;

public sealed partial class NewProjectMethodPage : Page
{
    public NewProjectMethodPage()
    {
        InitializeComponent();
        NavigationIntent.Attach(this);
    }

    private void SelectBlankProjectMethodButton_Click(object sender, RoutedEventArgs e) =>
        OpenSetup(NewProjectStartMethod.Blank);

    private void SelectDuplicateProjectMethodButton_Click(object sender, RoutedEventArgs e) =>
        NavigationService.Instance.Navigate(AppRoute.ProjectList, new ProjectListRequest(SelectDuplicateSource: true));

    private async void SelectExcelImportMethodButton_Click(object sender, RoutedEventArgs e)
    {
        var picker = new FileOpenPicker();
        picker.FileTypeFilter.Add(".xlsx");
        if (App.MainWindow is not null)
            InitializeWithWindow.Initialize(picker, WindowNative.GetWindowHandle(App.MainWindow));

        var file = await picker.PickSingleFileAsync();
        if (file is null)
            return;

        NavigationService.Instance.Navigate(
            AppRoute.NewProjectSetup,
            new NewProjectSetupRequest(NewProjectStartMethod.Excel, ExcelFilePath: file.Path));
    }

    private static void OpenSetup(NewProjectStartMethod method) =>
        NavigationService.Instance.Navigate(
            AppRoute.NewProjectSetup,
            new NewProjectSetupRequest(method));
}
