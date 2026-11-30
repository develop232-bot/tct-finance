using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using TctFinance.Services;

namespace TctFinance.Views;

public partial class AddBranchWindow : Window
{
    private readonly AppState _state;

    public AddBranchWindow(AppState state)
    {
        InitializeComponent();
        _state = state;
        _state.StateChanged += RefreshList;
        Closed += (_, _) => _state.StateChanged -= RefreshList;
        RefreshList();
    }

    private void RefreshList()
    {
        var branches = _state.Firebase.Branches;
        CountHeader.Text = $"ACTIVE ENTERPRISE BRANCHES ({branches.Count})";
        BranchesListPanel.Children.Clear();

        foreach (var b in branches)
        {
            var border = new Border
            {
                Background = (Brush)Application.Current.Resources["InputBgBrush"],
                BorderBrush = (Brush)Application.Current.Resources["LineBrush"],
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(8),
                Padding = new Thickness(10, 7, 10, 7),
                Margin = new Thickness(0, 0, 0, 6)
            };

            var grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var nameTxt = new TextBlock
            {
                Text = b,
                FontSize = 12,
                FontWeight = FontWeights.Medium,
                Foreground = (Brush)Application.Current.Resources["InkBrush"],
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(nameTxt, 0);
            grid.Children.Add(nameTxt);

            if (branches.Count > 1)
            {
                var delBtn = new Button
                {
                    Content = "✕",
                    Tag = b,
                    Background = Brushes.Transparent,
                    BorderThickness = new Thickness(0),
                    Foreground = Brushes.IndianRed,
                    FontWeight = FontWeights.Bold,
                    Cursor = System.Windows.Input.Cursors.Hand,
                    Padding = new Thickness(6, 2, 6, 2)
                };
                delBtn.Click += async (s, _) =>
                {
                    var branchName = (string)((Button)s).Tag;
                    if (MessageBox.Show($"Are you sure you want to remove the \"{branchName}\" branch?",
                        "Confirm", MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes)
                    {
                        var res = await _state.Firebase.DeleteBranchAsync(branchName);
                        if (!res.Success)
                        {
                            ErrorText.Text = res.Message;
                            ErrorBanner.Visibility = Visibility.Visible;
                        }
                    }
                };
                Grid.SetColumn(delBtn, 1);
                grid.Children.Add(delBtn);
            }

            border.Child = grid;
            BranchesListPanel.Children.Add(border);
        }
    }

    private async void CreateBranch_Click(object sender, RoutedEventArgs e)
    {
        ErrorBanner.Visibility = Visibility.Collapsed;
        SuccessBanner.Visibility = Visibility.Collapsed;

        var res = await _state.Firebase.AddBranchAsync(BranchInput.Text);
        if (!res.Success)
        {
            ErrorText.Text = res.Message;
            ErrorBanner.Visibility = Visibility.Visible;
            return;
        }

        SuccessText.Text = res.Message;
        SuccessBanner.Visibility = Visibility.Visible;
        BranchInput.Text = string.Empty;
    }

    private void Close_Click(object sender, RoutedEventArgs e) => Close();
}
