using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using TctFinance.Utils;

namespace TctFinance.Controls;

public partial class MonthlyBarChart : UserControl
{
    public MonthlyBarChart()
    {
        InitializeComponent();
    }

    public void SetData(string subtitle, IReadOnlyList<(string MonthShort, double Income, double Expenses)> data)
    {
        SubtitleText.Text = subtitle;
        BarsGrid.Children.Clear();
        BarsGrid.ColumnDefinitions.Clear();
        LabelsGrid.Children.Clear();
        LabelsGrid.ColumnDefinitions.Clear();

        bool hasData = data.Any(d => d.Income > 0 || d.Expenses > 0);
        if (!hasData)
        {
            EmptyText.Visibility = Visibility.Visible;
            BarsHost.Visibility = Visibility.Collapsed;
            LegendBar.Visibility = Visibility.Collapsed;
            return;
        }

        EmptyText.Visibility = Visibility.Collapsed;
        BarsHost.Visibility = Visibility.Visible;
        LegendBar.Visibility = Visibility.Visible;

        double maxVal = Math.Max(1, data.Max(d => Math.Max(d.Income, d.Expenses)));
        const double maxBarHeight = 148;

        var incBrush = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#0b2a5b"));
        var expBrush = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#38bdf8"));

        for (int i = 0; i < data.Count; i++)
        {
            var item = data[i];
            BarsGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            LabelsGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            var pairPanel = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Bottom
            };

            double incH = item.Income > 0 ? Math.Max(8, (item.Income / maxVal) * maxBarHeight) : 0;
            double expH = item.Expenses > 0 ? Math.Max(8, (item.Expenses / maxVal) * maxBarHeight) : 0;

            pairPanel.Children.Add(new Border
            {
                Width = 9,
                Height = incH,
                Background = incBrush,
                CornerRadius = new CornerRadius(3, 3, 0, 0),
                Margin = new Thickness(0, 0, 2, 0),
                VerticalAlignment = VerticalAlignment.Bottom,
                ToolTip = $"{item.MonthShort} Income: {Formatters.Fmt(item.Income)}"
            });

            pairPanel.Children.Add(new Border
            {
                Width = 9,
                Height = expH,
                Background = expBrush,
                CornerRadius = new CornerRadius(3, 3, 0, 0),
                VerticalAlignment = VerticalAlignment.Bottom,
                ToolTip = $"{item.MonthShort} Expenses: {Formatters.Fmt(item.Expenses)}"
            });

            Grid.SetColumn(pairPanel, i);
            BarsGrid.Children.Add(pairPanel);

            var lbl = new TextBlock
            {
                Text = item.MonthShort,
                FontSize = 10,
                FontWeight = FontWeights.Medium,
                Foreground = (Brush)Application.Current.Resources["MutedBrush"],
                HorizontalAlignment = HorizontalAlignment.Center
            };
            Grid.SetColumn(lbl, i);
            LabelsGrid.Children.Add(lbl);
        }
    }
}
