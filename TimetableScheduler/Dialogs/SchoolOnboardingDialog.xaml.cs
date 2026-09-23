using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using TimetableScheduler.Services;

namespace TimetableScheduler.Dialogs;

public sealed partial class SchoolOnboardingDialog : ContentDialog
{
    private static readonly IReadOnlyList<string> KoreanSchoolNames = File
        .ReadAllLines(Path.Combine(AppContext.BaseDirectory, "Assets", "korean-higher-education-schools.txt"))
        .Where(line => !string.IsNullOrWhiteSpace(line) && !line.StartsWith('#'))
        .ToArray();
    private string? _selectedSchoolName;

    public SchoolOnboardingDialog()
    {
        InitializeComponent();

        var saved = SchoolOnboardingSettings.Current;
        SchoolNameInput.Text = saved.SchoolName;
        SchoolNameInput.IsEnabled = string.IsNullOrWhiteSpace(saved.SchoolName);
        _selectedSchoolName = saved.SchoolName;
        ContactPersonNameInput.Text = saved.ContactPersonName;
    }

    private void OnSchoolNameGotFocus(object sender, RoutedEventArgs args)
    {
        if (!SchoolNameInput.IsEnabled)
            return;

        UpdateSchoolSuggestions(SchoolNameInput.Text);
        SchoolNameInput.IsSuggestionListOpen = true;
    }

    private void OnSchoolNameTextChanged(AutoSuggestBox sender, AutoSuggestBoxTextChangedEventArgs args)
    {
        if (args.Reason != AutoSuggestionBoxTextChangeReason.UserInput)
            return;

        _selectedSchoolName = null;
        UpdateSchoolSuggestions(sender.Text);
    }

    private void UpdateSchoolSuggestions(string? text)
    {
        var searchText = text?.Trim() ?? "";
        SchoolNameInput.ItemsSource = string.IsNullOrWhiteSpace(searchText)
            ? KoreanSchoolNames
            : KoreanSchoolNames
                .Where(name => name.Contains(searchText, StringComparison.OrdinalIgnoreCase))
                .ToList();
    }

    private void OnSchoolNameSuggestionChosen(AutoSuggestBox sender, AutoSuggestBoxSuggestionChosenEventArgs args)
    {
        if (args.SelectedItem is string schoolName)
        {
            _selectedSchoolName = schoolName;
            sender.Text = schoolName;
            ValidationText.Visibility = Visibility.Collapsed;
        }
    }

    private void OnPrimaryButtonClick(ContentDialog sender, ContentDialogButtonClickEventArgs args)
    {
        var schoolName = SchoolNameInput.Text?.Trim() ?? "";
        var contactPersonName = ContactPersonNameInput.Text?.Trim() ?? "";
        if (string.IsNullOrWhiteSpace(schoolName) || string.IsNullOrWhiteSpace(contactPersonName))
        {
            args.Cancel = true;
            ValidationText.Text = "학교명과 담당자명을 모두 입력하세요.";
            ValidationText.Visibility = Visibility.Visible;
            return;
        }

        if (SchoolNameInput.IsEnabled && !string.Equals(schoolName, _selectedSchoolName, StringComparison.Ordinal))
        {
            args.Cancel = true;
            ValidationText.Text = "학교 목록에서 학교를 선택하세요.";
            ValidationText.Visibility = Visibility.Visible;
            SchoolNameInput.IsSuggestionListOpen = true;
            return;
        }

        SchoolOnboardingSettings.Complete(schoolName, contactPersonName);
    }
}
