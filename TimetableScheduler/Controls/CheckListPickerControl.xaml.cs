using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using TimetableScheduler.ViewModel.Editors;

namespace TimetableScheduler.Controls;

public sealed partial class CheckListPickerControl : UserControl
{
    public CheckListPickerControl()
    {
        InitializeComponent();
    }

    public void SetItems(IEnumerable<CheckListItem>? items)
    {
        var list = items?.ToList() ?? new List<CheckListItem>();
        ItemsHost.ItemsSource = list;
        EmptyText.Visibility = list.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
    }
}
