using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using TimetableScheduler.ViewModel.Editors;
using TimetableScheduler.Services;

namespace TimetableScheduler.Controls;

public sealed partial class FixedSlotEditorControl : UserControl
{
    public FixedSlotEditorViewModel? Editor { get; private set; }

    public FixedSlotEditorControl()
    {
        InitializeComponent();
        DataContextChanged += OnDataContextChanged;
        ActualThemeChanged += (_, _) => Build();
    }

    public void SetEditor(FixedSlotEditorViewModel? editor)
    {
        Editor = editor;
        DataContext = editor;
        Build();
    }

    private void OnDataContextChanged(FrameworkElement sender, DataContextChangedEventArgs args)
    {
        Editor = args.NewValue as FixedSlotEditorViewModel;
        Build();
    }

    private void Build()
    {
        RootPanel.Children.Clear();
        if (Editor is not { IsFixed: true } editor)
            return;

        RootPanel.Children.Add(new TextBlock
        {
            Text = editor.BlockSummary,
            FontSize = UiScale.Font(11),
            FontWeight = FontWeights.SemiBold,
            Foreground = ThemeBrushes.Get(this, "InkSecondaryBrush"),
        });

        foreach (var section in editor.SectionEditors)
        {
            var expander = new Expander
            {
                Header = section.SectionLabel,
                IsExpanded = true,
                Margin = new Thickness(0, 0, 0, 4),
            };
            var panel = new StackPanel { Spacing = 6, Margin = new Thickness(8, 4, 8, 8) };
            foreach (var block in section.BlockEntries)
                panel.Children.Add(BuildBlockEditor(block));
            expander.Content = panel;
            RootPanel.Children.Add(expander);
        }
    }

    private static UIElement BuildBlockEditor(BlockSlotEntry block)
    {
        var grid = new Grid { ColumnSpacing = 6 };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(112) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(64) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(170) });

        grid.Children.Add(new TextBlock
        {
            Text = block.BlockLabel,
            FontSize = UiScale.Font(11),
            VerticalAlignment = VerticalAlignment.Center,
        });

        var dayLabel = new TextBlock
        {
            Text = "요일",
            FontSize = UiScale.Font(11),
            VerticalAlignment = VerticalAlignment.Center,
        };
        Grid.SetColumn(dayLabel, 1);
        grid.Children.Add(dayLabel);

        var dayCombo = new ComboBox
        {
            ItemsSource = block.DayOptions,
            SelectedIndex = block.SelectedDayIndex,
            MinWidth = 56,
        };
        dayCombo.SelectionChanged += (_, _) =>
        {
            if (dayCombo.SelectedIndex >= 0)
                block.SelectedDayIndex = dayCombo.SelectedIndex;
        };
        Grid.SetColumn(dayCombo, 2);
        grid.Children.Add(dayCombo);

        var periodLabel = new TextBlock
        {
            Text = "시간",
            FontSize = UiScale.Font(11),
            VerticalAlignment = VerticalAlignment.Center,
        };
        Grid.SetColumn(periodLabel, 3);
        grid.Children.Add(periodLabel);

        var periodOptions = block.PeriodOptions.ToList();
        var periodCombo = new ComboBox
        {
            ItemsSource = periodOptions,
            DisplayMemberPath = nameof(TimePeriodOption.Label),
            SelectedValuePath = nameof(TimePeriodOption.Period),
            SelectedValue = block.SelectedPeriod,
            MinWidth = 150,
        };
        periodCombo.SelectionChanged += (_, _) =>
        {
            if (periodCombo.SelectedItem is TimePeriodOption option)
                block.SelectedPeriod = option.Period;
        };
        Grid.SetColumn(periodCombo, 4);
        grid.Children.Add(periodCombo);

        return grid;
    }
}
