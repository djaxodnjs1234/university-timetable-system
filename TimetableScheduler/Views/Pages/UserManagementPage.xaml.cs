using System;
using System.Linq;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using TimetableScheduler.Services;

namespace TimetableScheduler.Views.Pages;

public sealed partial class UserManagementPage : Page
{
    private readonly SchedulerAppContext _context = App.GetRequiredService<SchedulerAppContext>();

    public UserManagementPage()
    {
        InitializeComponent();
        NavigationIntent.Attach(this);
    }

    protected override void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        Render();
    }

    private void Render()
    {
        var currentUser = _context.CurrentUser;
        var users = _context.GetRegisteredUsers()
            .Select(user => new UserRow(
                user.Id,
                user.DisplayName,
                user.CreatedAt == DateTime.MinValue
                    ? "-"
                    : user.CreatedAt.ToString("yyyy-MM-dd HH:mm")))
            .ToList();

        CurrentUserMetric.Value = currentUser.Name;
        CurrentRoleMetric.Value = currentUser.Role;
        RegisteredUserMetric.Value = users.Count.ToString();
        AuthModeMetric.Value = string.Equals(currentUser.Email, "dev@local", StringComparison.OrdinalIgnoreCase)
            ? "넘어가기"
            : "ID/PW";

        CurrentUserNameText.Text = currentUser.Name;
        CurrentUserEmailText.Text = $"ID: {currentUser.Email}";
        CurrentUserRoleText.Text = $"역할: {currentUser.Role}";

        RegisteredUsersListView.ItemsSource = users;
        RegisteredUsersEmptyText.Text = users.Count == 0
            ? "아직 회원가입으로 저장된 계정이 없습니다."
            : "";
        RegisteredUsersEmptyText.Visibility = users.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private sealed record UserRow(string Id, string DisplayName, string CreatedAtText);
}
