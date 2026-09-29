using System.IO;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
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
        _selectedSchoolName = saved.SchoolName;
        ContactPersonNameInput.Text = saved.ContactPersonName;
        SchoolNameInput.SizeChanged += (_, _) => UpdateSearchActionButtonSize();
    }

    private void Dialog_Opened(ContentDialog sender, ContentDialogOpenedEventArgs args)
    {
        if (XamlRoot is null)
            return;

        XamlRoot.Changed += XamlRoot_Changed;
        UpdateResponsiveLayout();
        UpdateSearchActionButtonSize();
    }

    private void Dialog_Closed(ContentDialog sender, ContentDialogClosedEventArgs args)
    {
        if (XamlRoot is not null)
            XamlRoot.Changed -= XamlRoot_Changed;
    }


    private void XamlRoot_Changed(XamlRoot sender, XamlRootChangedEventArgs args) => UpdateResponsiveLayout();

    private void UpdateResponsiveLayout()
    {
        if (XamlRoot is null)
            return;

        // The ContentDialog template centers its panel; size only the content inside it.
        var contentWidth = Math.Min(672, Math.Max(0, XamlRoot.Size.Width - 112));
        DialogContent.Width = contentWidth;

        var isCompact = contentWidth < 452;
        DialogContent.Spacing = isCompact ? 24 : 32;
        ActionPanel.Orientation = isCompact ? Orientation.Vertical : Orientation.Horizontal;
        ActionPanel.HorizontalAlignment = isCompact ? HorizontalAlignment.Stretch : HorizontalAlignment.Right;
        SkipButton.HorizontalAlignment = isCompact ? HorizontalAlignment.Stretch : HorizontalAlignment.Center;
        CompleteButton.Width = isCompact ? double.NaN : 180;
        CompleteButton.HorizontalAlignment = isCompact ? HorizontalAlignment.Stretch : HorizontalAlignment.Center;
    }

    private void UpdateSearchActionButtonSize()
    {
        var inputTextBox = FindDescendantByName<TextBox>(SchoolNameInput, "TextBox");
        if (inputTextBox is null)
            return;

        var actionButtonSize = SchoolNameInput.ActualHeight > 0 ? SchoolNameInput.ActualHeight : SchoolNameInput.Height;
        if (actionButtonSize <= 0)
            return;

        foreach (var buttonName in new[] { "DeleteButton", "QueryButton" })
        {
            var button = FindDescendantByName<Button>(inputTextBox, buttonName);
            if (button is null)
                continue;

            button.Width = actionButtonSize;
            button.MinWidth = actionButtonSize;
        }
    }

    private void DialogContent_PointerPressed(object sender, PointerRoutedEventArgs args)
    {
        if (args.OriginalSource is DependencyObject source
            && (IsDescendantOf(source, SchoolNameInput) || IsDescendantOf(source, ContactPersonNameInput)))
            return;

        FocusSink.Focus(FocusState.Programmatic);
    }

    private static T? FindDescendantByName<T>(DependencyObject root, string name)
        where T : FrameworkElement
    {
        var childCount = VisualTreeHelper.GetChildrenCount(root);
        for (var index = 0; index < childCount; index++)
        {
            var child = VisualTreeHelper.GetChild(root, index);
            if (child is T element && element.Name == name)
                return element;

            var match = FindDescendantByName<T>(child, name);
            if (match is not null)
                return match;
        }

        return null;
    }

    private static bool IsDescendantOf(DependencyObject source, DependencyObject ancestor)
    {
        for (DependencyObject? current = source; current is not null; current = VisualTreeHelper.GetParent(current))
        {
            if (current == ancestor)
                return true;
        }

        return false;
    }

    private void OnSchoolNameTextChanged(AutoSuggestBox sender, AutoSuggestBoxTextChangedEventArgs args)
    {
        if (args.Reason != AutoSuggestionBoxTextChangeReason.UserInput)
            return;

        _selectedSchoolName = null;
        UpdateSchoolSuggestions(sender.Text);
        sender.IsSuggestionListOpen = !string.IsNullOrWhiteSpace(sender.Text);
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

    private void CompleteButton_Click(object sender, RoutedEventArgs args)
    {
        var schoolName = SchoolNameInput.Text?.Trim() ?? "";
        var contactPersonName = ContactPersonNameInput.Text?.Trim() ?? "";
        if (string.IsNullOrWhiteSpace(contactPersonName))
        {
            ValidationText.Text = "담당자명을 입력하세요.";
            ValidationText.Visibility = Visibility.Visible;
            return;
        }

        if (!string.IsNullOrWhiteSpace(schoolName)
            && !string.Equals(schoolName, _selectedSchoolName, StringComparison.Ordinal))
        {
            ValidationText.Text = "학교 목록에서 학교를 선택하세요.";
            ValidationText.Visibility = Visibility.Visible;
            SchoolNameInput.IsSuggestionListOpen = true;
            return;
        }

        SchoolOnboardingSettings.Complete(schoolName, contactPersonName);
        Hide();
    }

    private void SkipButton_Click(object sender, RoutedEventArgs args) => Hide();
}
