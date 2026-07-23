using Microsoft.UI.Xaml.Controls;
using TimetableScheduler.Navigation;

namespace TimetableScheduler.Views.Pages;

public sealed partial class NewProjectMethodPage : Page
{
    public NewProjectMethodPage()
    {
        InitializeComponent();
        NavigationIntent.Attach(this);
    }
}
