using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using TimetableScheduler.Navigation;
using TimetableScheduler.Services;

namespace TimetableScheduler.Views.Pages;

public sealed partial class ProjectReadinessPage : Page
{
    public ProjectReadinessPage()
    {
        InitializeComponent();
        NavigationIntent.Attach(this);
        EditCoursesButton.Click += (_, _) => OpenInputManagement(AppRoute.CourseManagement);
        EditProfessorsButton.Click += (_, _) => OpenInputManagement(AppRoute.ProfessorManagement);
        EditRoomsButton.Click += (_, _) => OpenInputManagement(AppRoute.RoomManagement);
    }

    private static void OpenInputManagement(string routeKey) =>
        NavigationService.Instance.Navigate(routeKey, new InputManagementRequest(ReturnToReadiness: true));
}
