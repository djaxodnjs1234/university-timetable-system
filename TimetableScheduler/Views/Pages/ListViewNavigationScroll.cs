using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace TimetableScheduler.Views.Pages;

internal static class ListViewNavigationScroll
{
    public static void ScrollSelectedIntoViewAfterLoad(ListView listView)
    {
        var selectedItem = listView.SelectedItem;
        if (selectedItem is null)
            return;

        void QueueScroll() => listView.DispatcherQueue.TryEnqueue(DispatcherQueuePriority.Low, () =>
        {
            if (listView.IsLoaded && ReferenceEquals(listView.SelectedItem, selectedItem))
                listView.ScrollIntoView(selectedItem);
        });

        if (listView.IsLoaded)
        {
            QueueScroll();
            return;
        }

        void OnLoaded(object sender, RoutedEventArgs args)
        {
            listView.Loaded -= OnLoaded;
            QueueScroll();
        }

        listView.Loaded += OnLoaded;
    }
}
