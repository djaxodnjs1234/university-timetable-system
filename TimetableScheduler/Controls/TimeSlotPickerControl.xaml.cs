using System.ComponentModel;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using TimetableScheduler.ViewModel.Editors;
using Windows.UI;

namespace TimetableScheduler.Controls;

public sealed partial class TimeSlotPickerControl : UserControl
{
    private static readonly SolidColorBrush HeaderBg = new(Color.FromArgb(255, 0, 95, 184));
    private static readonly SolidColorBrush LunchBg = new(Color.FromArgb(255, 215, 230, 247));
    private static readonly SolidColorBrush EmptyBg = new(Color.FromArgb(255, 255, 255, 255));
    private static readonly SolidColorBrush SelectedBg = new(Color.FromArgb(255, 226, 229, 234));
    private static readonly SolidColorBrush SlotBorderBrush = new(Color.FromArgb(255, 194, 198, 212));
    private static readonly SolidColorBrush HeaderForeground = new(Color.FromArgb(255, 255, 255, 255));
    private static readonly SolidColorBrush SelectedStroke = new(Color.FromArgb(255, 107, 114, 125));

    private TimeSlotPickerViewModel? _viewModel;

    public TimeSlotPickerControl()
    {
        InitializeComponent();
        DataContextChanged += OnDataContextChanged;
    }

    private void OnDataContextChanged(FrameworkElement sender, DataContextChangedEventArgs args)
    {
        Unsubscribe();
        _viewModel = args.NewValue as TimeSlotPickerViewModel;
        if (_viewModel == null)
        {
            RootGrid.Children.Clear();
            return;
        }

        foreach (var cell in _viewModel.Cells)
            cell.PropertyChanged += OnCellPropertyChanged;
        Build(_viewModel);
    }

    private void Unsubscribe()
    {
        if (_viewModel == null)
            return;

        foreach (var cell in _viewModel.Cells)
            cell.PropertyChanged -= OnCellPropertyChanged;
        _viewModel = null;
    }

    private void OnCellPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(TimeSlotPickerCell.IsSelected) || sender is not TimeSlotPickerCell cell)
            return;

        foreach (var child in RootGrid.Children.OfType<Border>())
        {
            if (child.Tag is ValueTuple<int, int> key && key.Item1 == cell.Day && key.Item2 == cell.Period)
            {
                child.Background = cell.IsSelected ? SelectedBg : EmptyBg;
                child.Child = BuildSlotContent(cell);
                break;
            }
        }
    }

    private void Build(TimeSlotPickerViewModel vm)
    {
        RootGrid.Children.Clear();
        RootGrid.RowDefinitions.Clear();
        RootGrid.ColumnDefinitions.Clear();

        var periods = vm.Cells
            .Select(cell => cell.Period)
            .Distinct()
            .OrderBy(period => period)
            .ToList();
        var rowByPeriod = periods
            .Select((period, index) => new { period, row = index + 1 })
            .ToDictionary(item => item.period, item => item.row);

        RootGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        foreach (var _ in periods)
            RootGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        RootGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(56) });
        for (var i = 0; i < 5; i++)
            RootGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        string[] dayNames = { "월", "화", "수", "목", "금" };
        for (var day = 0; day < 5; day++)
        {
            var header = CreateHeaderCell(dayNames[day], 11, FontWeights.Bold);
            Grid.SetRow(header, 0);
            Grid.SetColumn(header, day + 1);
            RootGrid.Children.Add(header);
        }

        foreach (var cell in vm.Cells)
        {
            var row = rowByPeriod[cell.Period];
            if (cell.Day == 0)
            {
                var periodHeader = CreateHeaderCell(
                    cell.IsLunch ? "점심" : $"{cell.Period}교시\n{8 + cell.Period:00}:00~{9 + cell.Period:00}:00",
                    11,
                    FontWeights.Normal);
                Grid.SetRow(periodHeader, row);
                Grid.SetColumn(periodHeader, 0);
                RootGrid.Children.Add(periodHeader);
            }

            var slot = new Border
            {
                BorderBrush = SlotBorderBrush,
                BorderThickness = new Thickness(0.5),
                Background = cell.IsLunch ? LunchBg : cell.IsSelected ? SelectedBg : EmptyBg,
                MinHeight = 34,
                Tag = (cell.Day, cell.Period),
                Child = BuildSlotContent(cell),
            };
            if (!cell.IsLunch)
                slot.Tapped += OnSlotTapped;

            Grid.SetRow(slot, row);
            Grid.SetColumn(slot, cell.Day + 1);
            RootGrid.Children.Add(slot);
        }
    }

    private static Border CreateHeaderCell(string text, double fontSize, Windows.UI.Text.FontWeight fontWeight) =>
        new()
        {
            Background = HeaderBg,
            BorderBrush = SlotBorderBrush,
            BorderThickness = new Thickness(0.5),
            Child = new TextBlock
            {
                Text = text,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                TextAlignment = TextAlignment.Center,
                FontSize = fontSize,
                FontWeight = fontWeight,
                Foreground = HeaderForeground,
            },
        };

    private void OnSlotTapped(object sender, Microsoft.UI.Xaml.Input.TappedRoutedEventArgs e)
    {
        if (_viewModel == null || sender is not Border { Tag: ValueTuple<int, int> key })
            return;

        _viewModel.Toggle(key.Item1, key.Item2);
        e.Handled = true;
    }

    private static UIElement BuildSlotContent(TimeSlotPickerCell cell)
    {
        if (cell.IsLunch)
        {
            return new TextBlock
            {
                Text = "점심",
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                FontSize = 9,
                Foreground = HeaderForeground,
            };
        }

        if (!cell.IsSelected)
            return new Grid();

        return new TextBlock
        {
            Text = "×",
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            FontSize = 22,
            FontWeight = FontWeights.SemiBold,
            Foreground = SelectedStroke,
        };
    }
}
