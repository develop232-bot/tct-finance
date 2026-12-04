using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using TctFinance.Models;
using TctFinance.Services;
using TctFinance.Utils;

namespace TctFinance.Views;

public partial class DashboardView : UserControl
{
    private AppState? _state;

    private static readonly Dictionary<string, string> BranchHex = new()
    {
        ["Bangalore"] = "#06b6d4",
        ["Kolkata"] = "#f59e0b",
        ["Chennai"] = "#6366f1",
        ["Mumbai"] = "#a855f7",
        ["Saudi"] = "#10b981",
        ["Dubai"] = "#f43f5e",
        ["Trichy"] = "#0ea5e9"
    };

    private static readonly string[] Palette =
    {
        "#06b6d4", "#f59e0b", "#6366f1", "#a855f7", "#10b981", "#f43f5e", "#0ea5e9"
    };

    public DashboardView()
    {
        InitializeComponent();
    }

    public void Bind(AppState state)
    {
        _state = state;
        _state.StateChanged += Refresh;
        ThemeService.ThemeChanged += Refresh;
        Refresh();
    }

    public void Refresh()
    {
        if (_state == null) return;

        var fb = _state.Firebase;
        bool isEmpty = fb.Expenses.Count == 0 && fb.Income.Count == 0 && fb.Investments.Count == 0;
        EmptyBanner.Visibility = isEmpty ? Visibility.Visible : Visibility.Collapsed;

        var incList = _state.FilteredIncome;
        var expList = _state.FilteredExpenses;
        var invList = _state.FilteredInvestments;

        double totalInc = incList.Sum(x => x.Amt);
        double totalExp = expList.Sum(x => x.Amt);
        double totalInv = invList.Sum(x => x.Amt);
        double net = totalInc - totalExp;
        bool isLoss = net < 0;

        string ctx = _state.GetContextString();
        KpiCtx1.Text = ctx;
        KpiCtx2.Text = ctx;
        KpiCtx3.Text = ctx;
        KpiCtx4.Text = ctx;

        KpiIncome.Text = Formatters.Fmt(totalInc);
        KpiExpenses.Text = Formatters.Fmt(totalExp);
        KpiProfitLabel.Text = isLoss ? "Loss" : "Profit";
        KpiProfit.Text = Formatters.Fmt(Math.Abs(net));
        KpiInvestment.Text = Formatters.Fmt(totalInv);

        // Monthly chart
        var monthly = new List<(string MonthShort, double Income, double Expenses)>();
        for (int i = 0; i < 12; i++)
        {
            string mKey = $"{_state.SelectedYear}-{(i + 1):D2}";
            double incM = fb.Income.Where(x => x.Date.StartsWith(mKey, StringComparison.Ordinal)).Sum(x => x.Amt);
            double expM = fb.Expenses
                .Where(x => x.Date.StartsWith(mKey, StringComparison.Ordinal) && (_state.SelectedBranch == "All" || x.Branch == _state.SelectedBranch))
                .Sum(x => x.Amt);
            monthly.Add((FinanceConstants.MonthNames[i][..3], incM, expM));
        }
        MonthlyChart.SetData(ctx, monthly);

        // Expense pie
        var grp = new[] { "Employee", "Utility", "Interview Trip", "Business Trip", "Candidate" };
        var expCat = grp.Select(g => (g, expList.Where(x => x.Group == g).Sum(x => x.Amt))).ToList();
        ExpensePieChart.SetData("Expenses by category", ctx, expCat, new[] { "#0b2a5b", "#1d4ed8", "#38bdf8", "#93c5fd", "#0ea5e9" });

        // Income pie
        var incCat = Formatters.CalcIncomeCategories(incList);
        IncomePieChart.SetData("Income by category", ctx, incCat, new[] { "#0b2a5b", "#1d4ed8", "#2563eb", "#38bdf8", "#60a5fa", "#93c5fd" });

        // Branch table
        BranchPerfTitle.Text = $"Branch financial performance ({_state.SelectedYear})";
        var greenBrush = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#10b981"));
        var redBrush = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#f43f5e"));

        var rows = new List<object>();
        for (int i = 0; i < fb.Branches.Count; i++)
        {
            var b = fb.Branches[i];
            double bExp = fb.Expenses
                .Where(x => x.Date.StartsWith(_state.SelectedYear, StringComparison.Ordinal)
                            && (_state.SelectedMonth == "All" || x.Date.StartsWith(_state.SelectedMonth, StringComparison.Ordinal))
                            && x.Branch == b)
                .Sum(x => x.Amt);

            double bInc = fb.Income
                .Where(x => x.Date.StartsWith(_state.SelectedYear, StringComparison.Ordinal)
                            && (_state.SelectedMonth == "All" || x.Date.StartsWith(_state.SelectedMonth, StringComparison.Ordinal))
                            && (string.IsNullOrEmpty(x.Branch) || x.Branch == b))
                .Sum(x => x.Amt);

            double prof = bInc - bExp;
            string hex = BranchHex.TryGetValue(b, out var bh) ? bh : Palette[i % Palette.Length];

            rows.Add(new
            {
                Branch = b,
                DotBrush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex)),
                IncomeFmt = Formatters.Fmt(bInc),
                ExpensesFmt = Formatters.Fmt(bExp),
                ProfitFmt = Formatters.Fmt(prof),
                ProfitBrush = prof >= 0 ? greenBrush : redBrush
            });
        }
        BranchPerfGrid.ItemsSource = rows;
    }
}
