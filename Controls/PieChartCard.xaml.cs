using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using TctFinance.Utils;

namespace TctFinance.Controls;

public partial class PieChartCard : UserControl
{
    private static readonly string[] DefaultColors =
    {
        "#0b2a5b", "#1d4ed8", "#38bdf8", "#93c5fd", "#60a5fa", "#7dd3fc", "#1e3a8a"
    };

    public PieChartCard()
    {
        InitializeComponent();
    }

    public void SetData(string title, string subtitle, IReadOnlyList<(string Label, double Value)> data, string[]? colors = null)
    {
        TitleText.Text = title;
        SubtitleText.Text = subtitle;
        SubtitleText.Visibility = string.IsNullOrWhiteSpace(subtitle) ? Visibility.Collapsed : Visibility.Visible;

        PieCanvas.Children.Clear();
        LegendPanel.Children.Clear();

        double total = data.Sum(d => Math.Max(0, d.Value));
        if (total <= 0)
        {
            EmptyText.Visibility = Visibility.Visible;
            ChartGrid.Visibility = Visibility.Collapsed;
            return;
        }

        EmptyText.Visibility = Visibility.Collapsed;
        ChartGrid.Visibility = Visibility.Visible;

        var palette = colors ?? DefaultColors;
        const double cx = 68;
        const double cy = 68;
        const double r = 58;
        double startAngle = -Math.PI / 2;

        for (int i = 0; i < data.Count; i++)
        {
            var (label, val) = data[i];
            if (val < 0) val = 0;
            var hex = palette[i % palette.Length];
            var fillBrush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));

            if (val > 0)
            {
                double fraction = val / total;
                if (fraction >= 0.9999)
                {
                    var circle = new Ellipse
                    {
                        Width = r * 2,
                        Height = r * 2,
                        Fill = fillBrush,
                        ToolTip = $"{label}: {Formatters.Fmt(val)} (100%)"
                    };
                    Canvas.SetLeft(circle, cx - r);
                    Canvas.SetTop(circle, cy - r);
                    PieCanvas.Children.Add(circle);
                }
                else
                {
                    double endAngle = startAngle + fraction * 2 * Math.PI;
                    var p1 = new Point(cx + r * Math.Cos(startAngle), cy + r * Math.Sin(startAngle));
                    var p2 = new Point(cx + r * Math.Cos(endAngle), cy + r * Math.Sin(endAngle));
                    bool isLarge = fraction > 0.5;

                    var geom = new StreamGeometry();
                    using (var ctx = geom.Open())
                    {
                        ctx.BeginFigure(new Point(cx, cy), true, true);
                        ctx.LineTo(p1, true, true);
                        ctx.ArcTo(p2, new Size(r, r), 0, isLarge, SweepDirection.Clockwise, true, true);
                    }
                    geom.Freeze();

                    var path = new Path
                    {
                        Data = geom,
                        Fill = fillBrush,
                        Stroke = (Brush)Application.Current.Resources["PanelBrush"],
                        StrokeThickness = 1.5,
                        ToolTip = $"{label}: {Formatters.Fmt(val)} ({Math.Round(fraction * 100)}%)"
                    };
                    PieCanvas.Children.Add(path);
                    startAngle = endAngle;
                }
            }

            int pct = total > 0 ? (int)Math.Round((val / total) * 100) : 0;
            var rowBorder = new Border
            {
                BorderBrush = (Brush)Application.Current.Resources["LineBrush"],
                BorderThickness = new Thickness(0, 0, 0, 1),
                Padding = new Thickness(0, 4, 0, 4)
            };

            var rowGrid = new Grid();
            rowGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            rowGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var leftStack = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            leftStack.Children.Add(new Border
            {
                Width = 10,
                Height = 10,
                CornerRadius = new CornerRadius(2),
                Background = fillBrush,
                Margin = new Thickness(0, 0, 7, 0),
                VerticalAlignment = VerticalAlignment.Center
            });
            leftStack.Children.Add(new TextBlock
            {
                Text = label,
                FontSize = 11.5,
                Foreground = (Brush)Application.Current.Resources["InkBrush"],
                TextTrimming = TextTrimming.CharacterEllipsis,
                VerticalAlignment = VerticalAlignment.Center
            });

            var rightText = new TextBlock
            {
                FontSize = 11.5,
                FontWeight = FontWeights.SemiBold,
                Foreground = (Brush)Application.Current.Resources["InkBrush"],
                Margin = new Thickness(8, 0, 0, 0),
                VerticalAlignment = VerticalAlignment.Center
            };
            rightText.Inlines.Add(new System.Windows.Documents.Run(Formatters.Fmt(val) + " "));
            rightText.Inlines.Add(new System.Windows.Documents.Run($"({pct}%)")
            {
                FontWeight = FontWeights.Normal,
                FontSize = 10.5,
                Foreground = (Brush)Application.Current.Resources["MutedBrush"]
            });

            Grid.SetColumn(leftStack, 0);
            Grid.SetColumn(rightText, 1);
            rowGrid.Children.Add(leftStack);
            rowGrid.Children.Add(rightText);
            rowBorder.Child = rowGrid;
            LegendPanel.Children.Add(rowBorder);
        }
    }
}
