using System;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace TimetableScheduler.Views.Pages;

public sealed partial class LoginPage : Page
{
    public LoginPage()
    {
        InitializeComponent();
        NavigationIntent.Attach(this);
    }

    public event EventHandler<LoginEntryRequestedEventArgs>? EntryRequested;

    private void LoginButton_Click(object sender, RoutedEventArgs e)
    {
        if (!HasCredentials())
        {
            ShowError("아이디와 비밀번호를 입력해 주세요.");
            return;
        }

        LoginErrorText.Visibility = Visibility.Collapsed;
        EntryRequested?.Invoke(
            this,
            new LoginEntryRequestedEventArgs(
                AccountTextBox.Text.Trim(),
                PasswordInput.Password,
                LoginEntryMode.SignIn));
    }

    private void RegisterButton_Click(object sender, RoutedEventArgs e)
    {
        if (!HasCredentials())
        {
            ShowError("아이디와 비밀번호를 입력해 주세요.");
            return;
        }

        LoginErrorText.Visibility = Visibility.Collapsed;
        EntryRequested?.Invoke(
            this,
            new LoginEntryRequestedEventArgs(
                AccountTextBox.Text.Trim(),
                PasswordInput.Password,
                LoginEntryMode.Register));
    }

    private void SkipLoginButton_Click(object sender, RoutedEventArgs e)
    {
        LoginErrorText.Visibility = Visibility.Collapsed;
        EntryRequested?.Invoke(
            this,
            new LoginEntryRequestedEventArgs("dev@local", "", LoginEntryMode.DevelopmentSkip));
    }

    public void ShowError(string message)
    {
        LoginErrorText.Text = message;
        LoginErrorText.Visibility = Visibility.Visible;
    }

    private bool HasCredentials()
    {
        return !string.IsNullOrWhiteSpace(AccountTextBox.Text)
            && !string.IsNullOrWhiteSpace(PasswordInput.Password);
    }
}

public sealed class LoginEntryRequestedEventArgs : EventArgs
{
    public LoginEntryRequestedEventArgs(string accountId, string password, LoginEntryMode mode)
    {
        AccountId = accountId;
        Password = password;
        Mode = mode;
    }

    public string AccountId { get; }
    public string Password { get; }
    public LoginEntryMode Mode { get; }
}

public enum LoginEntryMode
{
    SignIn,
    Register,
    DevelopmentSkip,
}
