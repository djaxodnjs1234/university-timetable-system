using System;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using TimetableScheduler.Services;

namespace TimetableScheduler.Views.Pages;

public sealed partial class SchoolOnboardingPage : Page
{
    public SchoolOnboardingPage()
    {
        InitializeComponent();
    }

    public event EventHandler? Completed;

    private void ContinueButton_Click(object sender, RoutedEventArgs e)
    {
        var schoolName = SchoolNameTextBox.Text?.Trim() ?? "";
        if (string.IsNullOrWhiteSpace(schoolName))
        {
            ShowValidation("학교명을 입력하세요.");
            return;
        }

        if (SchoolInfoConsentCheckBox.IsChecked != true)
        {
            ShowValidation("학교 정보의 서비스 개선 활용에 동의해 주세요.");
            return;
        }

        SchoolOnboardingSettings.Complete(schoolName);
        Completed?.Invoke(this, EventArgs.Empty);
    }

    private void ShowValidation(string message)
    {
        ValidationText.Text = message;
        ValidationText.Visibility = Visibility.Visible;
    }
}
