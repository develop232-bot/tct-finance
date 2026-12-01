using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using TctFinance.Models;
using TctFinance.Services;

namespace TctFinance;

public partial class MainWindow : Window
{
    private readonly AppState _state = new();
    private bool _updatingFilters;

    public MainWindow()
    {
        InitializeComponent();

        LoginScreen.Bind(_state);
        DashboardScreen.Bind(_state);
        ExpensesScreen.Bind(_state);
        IncomeScreen.Bind(_state);
        InvestmentScreen.Bind(_state);
        ReportsScreen.Bind(_state);

        _state.StateChanged += RefreshShell;
        ThemeService.ThemeChanged += UpdateThemeUi;
        UpdateService.Instance.StatusChanged += status =>
            Dispatcher.Invoke(() => UpdateBtnText.Text = $"🔄 {status}");

        RefreshShell();

        Loaded += async (_, _) =>
        {
            UpdateThemeUi();
            await _state.InitializeAsync();
            RefreshShell();
            if (UpdateService.Instance.Config.AutoCheckOnStartup)
                _ = UpdateService.Instance.CheckAndApplyUpdatesAsync(isManualCheck: false);
        };

        Closing += async (_, _) =>
        {
            await _state.Firebase.StopAsync();
        };
    }

    private void RefreshShell()
    {
        bool loggedIn = _state.CurrentUser != null;
        LoginScreen.Visibility = loggedIn ? Visibility.Collapsed : Visibility.Visible;
        MainShell.Visibility = loggedIn ? Visibility.Visible : Visibility.Collapsed;
        if (!loggedIn) return;

        UserBadgeText.Text = $"{_state.CurrentUser!.Name} ({_state.CurrentUser.Badge})";

        ShellFbText.Text = _state.Firebase.StatusText;
        ShellFbDot.Fill = _state.Firebase.IsConnected
            ? new SolidColorBrush((Color)ColorConverter.ConvertFromString("#10b981"))
            : new SolidColorBrush((Color)ColorConverter.ConvertFromString("#f59e0b"));

        // Hero title & context
        HeroTitle.Text = _state.ActiveTab switch
        {
            "Overview" => "Dashboard",
            "Expenses" => "Expenses",
            "Income" => "Income",
            "Investment" => "Investment",
            "Reports" => "Reports",
            _ => _state.ActiveTab
        };
        HeroContext.Text = _state.GetContextString();

        bool showFilters = _state.ActiveTab != "Reports";
        HeroFiltersPanel.Visibility = showFilters ? Visibility.Visible : Visibility.Collapsed;
        HeroBranchFilter.Visibility = _state.ActiveTab == "Income" ? Visibility.Collapsed : Visibility.Visible;

        // Populate Hero Filters
        _updatingFilters = true;
        var branches = new List<string> { "All" };
        branches.AddRange(_state.Firebase.Branches);
        HeroBranchFilter.ItemsSource = branches
            .Select(b => new FilterOption(b, b == "All" ? "All Branches" : b))
            .ToList();
        HeroBranchFilter.DisplayMemberPath = "Label";
        HeroBranchFilter.SelectedValuePath = "Key";
        HeroBranchFilter.SelectedValue = branches.Contains(_state.SelectedBranch) ? _state.SelectedBranch : "All";

        HeroYearFilter.ItemsSource = _state.AvailableYears;
        HeroYearFilter.SelectedItem = _state.SelectedYear;

        var months = new List<FilterOption> { new("All", "All months") };
        for (int i = 0; i < 12; i++)
            months.Add(new FilterOption($"{_state.SelectedYear}-{(i + 1):D2}", FinanceConstants.MonthNames[i]));
        HeroMonthFilter.ItemsSource = months;
        HeroMonthFilter.DisplayMemberPath = "Label";
        HeroMonthFilter.SelectedValuePath = "Key";
        HeroMonthFilter.SelectedValue = _state.SelectedMonth;
        _updatingFilters = false;

        // Switch visible view
        DashboardScreen.Visibility = _state.ActiveTab == "Overview" ? Visibility.Visible : Visibility.Collapsed;
        ExpensesScreen.Visibility = _state.ActiveTab == "Expenses" ? Visibility.Visible : Visibility.Collapsed;
        IncomeScreen.Visibility = _state.ActiveTab == "Income" ? Visibility.Visible : Visibility.Collapsed;
        InvestmentScreen.Visibility = _state.ActiveTab == "Investment" ? Visibility.Visible : Visibility.Collapsed;
        ReportsScreen.Visibility = _state.ActiveTab == "Reports" ? Visibility.Visible : Visibility.Collapsed;

        // Nav button styles
        var navButtons = new[] { NavOverview, NavExpenses, NavIncome, NavInvestment, NavReports };
        foreach (var btn in navButtons)
        {
            bool active = (btn.Tag as string) == _state.ActiveTab;
            btn.Background = active
                ? new SolidColorBrush((Color)ColorConverter.ConvertFromString("#33FFFFFF"))
                : Brushes.Transparent;
            btn.Foreground = active
                ? Brushes.White
                : new SolidColorBrush((Color)ColorConverter.ConvertFromString("#D9FFFFFF"));
            btn.FontWeight = active ? FontWeights.Bold : FontWeights.Medium;
        }
    }

    private void UpdateThemeUi()
    {
        ShellThemeIcon.Text = ThemeService.IsDark ? "🌙" : "☀";
        ShellThemeLabel.Text = ThemeService.IsDark ? "Dark Mode" : "Light Mode";
        ShellThemeBadge.Text = ThemeService.IsDark ? "DARK" : "LIGHT";
    }

    private void Nav_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button btn && btn.Tag is string tab)
            _state.SetActiveTab(tab);
    }

    private void HeroFilter_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (_updatingFilters) return;
        string? branch = HeroBranchFilter.SelectedValue as string;
        string? year = HeroYearFilter.SelectedItem as string;
        string? month = HeroMonthFilter.SelectedValue as string;
        _state.SetFilters(branch, year, month);
    }

    private void ThemeToggle_Click(object sender, RoutedEventArgs e) => ThemeService.ToggleTheme();

    private async void CheckUpdates_Click(object sender, RoutedEventArgs e) =>
        await UpdateService.Instance.CheckAndApplyUpdatesAsync(isManualCheck: true);

    private void Logout_Click(object sender, RoutedEventArgs e) => _state.Logout();
}
