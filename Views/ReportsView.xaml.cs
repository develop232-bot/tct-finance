using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.Win32;
using TctFinance.Models;
using TctFinance.Services;
using TctFinance.Utils;

namespace TctFinance.Views;

public partial class ReportsView : UserControl
{
    private AppState? _state;
    private bool _initializing = true;

    private List<IncomeRecord> _incAll = new();
    private List<IncomeRecord> _incClient = new();
    private List<IncomeRecord> _incCand = new();
    private List<ExpenseRecord> _expList = new();
    private List<InvestmentRecord> _invList = new();
    private List<(string Period, double Income, double Expenses, double Pl)> _plData = new();

    public ReportsView()
    {
        InitializeComponent();

        int yr = DateTime.Now.Year;
        FromDateInput.SelectedDate = new DateTime(yr, 1, 1);
        ToDateInput.SelectedDate = new DateTime(yr, 12, 31);

        SectionFilterInput.ItemsSource = new FilterOption[]
        {
            new("all", "All Sections"),
            new("inc", "All Income (Client & Candidate)"),
            new("inc_client", "Income - By Client"),
            new("inc_candidate", "Income - By Candidate"),
            new("exp", "Expenses"),
            new("pl", "Profit & Loss"),
            new("inv", "Investment")
        };
        SectionFilterInput.DisplayMemberPath = "Label";
        SectionFilterInput.SelectedValuePath = "Key";
        SectionFilterInput.SelectedValue = "all";

        var cats = new List<string> { "All Categories" };
        cats.AddRange(FinanceConstants.ExpenseTypes.Keys);
        ExpCatFilterInput.ItemsSource = cats;
        ExpCatFilterInput.SelectedIndex = 0;

        PopulateExpenseTypes("All Categories");

        _initializing = false;
    }

    public void Bind(AppState state)
    {
        _state = state;
        _state.StateChanged += Refresh;
        ThemeService.ThemeChanged += Refresh;
        Refresh();
    }

    private void PopulateExpenseTypes(string category)
    {
        var prev = ExpTypeFilterInput.SelectedItem as string;
        var types = new List<string> { "All Types" };
        if (category == "All Categories")
            types.AddRange(FinanceConstants.ExpenseTypes.Values.SelectMany(v => v).Distinct());
        else if (FinanceConstants.ExpenseTypes.TryGetValue(category, out var list))
            types.AddRange(list);

        _initializing = true;
        ExpTypeFilterInput.ItemsSource = types;
        ExpTypeFilterInput.SelectedItem = prev != null && types.Contains(prev) ? prev : "All Types";
        _initializing = false;
    }

    private void ExpCatFilter_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (_initializing) return;
        PopulateExpenseTypes(ExpCatFilterInput.SelectedItem as string ?? "All Categories");
        Refresh();
    }

    public void Refresh()
    {
        if (_state == null || _initializing) return;

        var selectedB = BranchFilterInput.SelectedItem as string ?? "All";
        var branches = new List<string> { "All" };
        branches.AddRange(_state.Firebase.Branches);

        var entityText = EntityFilterInput.Text ?? "All";
        var entities = new List<string> { "All" };
        entities.AddRange(
            _state.Firebase.Expenses.Select(x => x.Who)
                .Concat(_state.Firebase.Income.Select(x => x.Client))
                .Concat(_state.Firebase.Income.Select(x => x.Country))
                .Where(x => !string.IsNullOrWhiteSpace(x))
                .Select(x => x.Trim())
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(x => x));

        _initializing = true;
        BranchFilterInput.ItemsSource = branches;
        BranchFilterInput.SelectedItem = branches.Contains(selectedB) ? selectedB : "All";

        EntityFilterInput.ItemsSource = entities;
        if (string.IsNullOrWhiteSpace(entityText)) entityText = "All";
        EntityFilterInput.Text = entityText;
        _initializing = false;

        string from = (FromDateInput.SelectedDate ?? new DateTime(DateTime.Now.Year, 1, 1)).ToString("yyyy-MM-dd");
        string to = (ToDateInput.SelectedDate ?? new DateTime(DateTime.Now.Year, 12, 31)).ToString("yyyy-MM-dd");
        string branch = BranchFilterInput.SelectedItem as string ?? "All";
        string section = SectionFilterInput.SelectedValue as string ?? "all";
        string expCat = ExpCatFilterInput.SelectedItem as string ?? "All Categories";
        string expType = ExpTypeFilterInput.SelectedItem as string ?? "All Types";
        string entityQuery = (EntityFilterInput.Text ?? string.Empty).Trim();
        bool hasEntity = !string.IsNullOrEmpty(entityQuery) && !entityQuery.Equals("All", StringComparison.OrdinalIgnoreCase);
        bool isMonthly = (PlGroupingInput.SelectedItem as ComboBoxItem)?.Content?.ToString() != "Daily";

        bool InRange(string d) => !string.IsNullOrEmpty(d) && string.CompareOrdinal(d, from) >= 0 && string.CompareOrdinal(d, to) <= 0;

        _incAll = _state.Firebase.Income
            .Where(x => InRange(x.Date)
                        && (branch == "All" || string.IsNullOrEmpty(x.Branch) || x.Branch == branch)
                        && (!hasEntity
                            || x.Client.Contains(entityQuery, StringComparison.OrdinalIgnoreCase)
                            || x.Country.Contains(entityQuery, StringComparison.OrdinalIgnoreCase)
                            || x.Cand.Contains(entityQuery, StringComparison.OrdinalIgnoreCase)))
            .OrderByDescending(x => x.Date)
            .ToList();
        _incClient = _incAll.Where(x => x.Itype == "By Client").ToList();
        _incCand = _incAll.Where(x => x.Itype != "By Client").ToList();

        _expList = _state.Firebase.Expenses
            .Where(x => InRange(x.Date)
                        && (branch == "All" || x.Branch == branch)
                        && (expCat == "All Categories" || x.Group == expCat)
                        && (expType == "All Types" || x.Type == expType)
                        && (!hasEntity
                            || x.Who.Contains(entityQuery, StringComparison.OrdinalIgnoreCase)
                            || x.Role.Contains(entityQuery, StringComparison.OrdinalIgnoreCase)))
            .OrderByDescending(x => x.Date)
            .ToList();

        _invList = _state.Firebase.Investments
            .Where(x => InRange(x.Date) && (branch == "All" || x.Branch == branch))
            .OrderByDescending(x => x.Date)
            .ToList();

        if (isMonthly)
        {
            var months = _incAll.Select(x => x.Date.Length >= 7 ? x.Date[..7] : "")
                .Concat(_expList.Select(x => x.Date.Length >= 7 ? x.Date[..7] : ""))
                .Where(m => m.Length == 7)
                .Distinct()
                .OrderBy(m => m)
                .ToList();

            _plData = months.Select(m =>
            {
                double i = _incAll.Where(x => x.Date.StartsWith(m, StringComparison.Ordinal)).Sum(x => x.Amt);
                double e = _expList.Where(x => x.Date.StartsWith(m, StringComparison.Ordinal)).Sum(x => x.Amt);
                string label = DateTime.TryParseExact(m + "-01", "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var dt)
                    ? dt.ToString("MMMM yyyy", CultureInfo.InvariantCulture)
                    : m;
                return (label, i, e, i - e);
            }).ToList();
        }
        else
        {
            var dates = _incAll.Select(x => x.Date)
                .Concat(_expList.Select(x => x.Date))
                .Where(d => !string.IsNullOrEmpty(d))
                .Distinct()
                .OrderBy(d => d)
                .ToList();

            _plData = dates.Select(d =>
            {
                double i = _incAll.Where(x => x.Date == d).Sum(x => x.Amt);
                double e = _expList.Where(x => x.Date == d).Sum(x => x.Amt);
                return (Formatters.Dfmt(d), i, e, i - e);
            }).ToList();
        }

        RangeCtxText.Text = $"{(branch == "All" ? "All Branches" : branch)} - {Formatters.Dfmt(from)} to {Formatters.Dfmt(to)} (income is common to all branches)";

        double totalInc = _incAll.Sum(x => x.Amt);
        double totalClientInc = _incClient.Sum(x => x.Amt);
        double totalCandInc = _incCand.Sum(x => x.Amt);
        double totalExp = _expList.Sum(x => x.Amt);
        double totalInv = _invList.Sum(x => x.Amt);
        double totalPl = totalInc - totalExp;

        var green = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#10b981"));
        var red = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#f43f5e"));

        KpiTotalInc.Text = Formatters.Fmt(totalInc);
        KpiIncSplit.Text = $"Client: {Formatters.Fmt(totalClientInc)} | Cand: {Formatters.Fmt(totalCandInc)}";
        KpiTotalExp.Text = Formatters.Fmt(totalExp);
        KpiTotalPl.Text = Formatters.Fmt(totalPl);
        KpiTotalPl.Foreground = totalPl >= 0 ? green : red;
        KpiTotalInv.Text = Formatters.Fmt(totalInv);

        ClientIncCard.Visibility = section is "all" or "inc" or "inc_client" ? Visibility.Visible : Visibility.Collapsed;
        CandIncCard.Visibility = section is "all" or "inc" or "inc_candidate" ? Visibility.Visible : Visibility.Collapsed;
        ExpCard.Visibility = section is "all" or "exp" ? Visibility.Visible : Visibility.Collapsed;
        PlCard.Visibility = section is "all" or "pl" ? Visibility.Visible : Visibility.Collapsed;
        InvCard.Visibility = section is "all" or "inv" ? Visibility.Visible : Visibility.Collapsed;

        ClientIncHeader.Text = $"Client Income Records ({_incClient.Count})";
        ClientIncSub.Text = $"Subtotal: {Formatters.Fmt(totalClientInc)}";
        ClientIncGrid.ItemsSource = _incClient.Select(x => new
        {
            DateFmt = Formatters.Dfmt(x.Date),
            x.Cat,
            x.Client,
            x.Country,
            x.CandCount,
            x.Cur,
            Famt = x.Famt.HasValue ? x.Famt.Value.ToString("N2") : "",
            RateFmt = x.Rate.HasValue ? $"@ {x.Rate.Value}" : "",
            AmtFmt = Formatters.Fmt(x.Amt),
            x.Note
        }).ToList();

        CandIncHeader.Text = $"Candidate Income Records ({_incCand.Count})";
        CandIncSub.Text = $"Subtotal: {Formatters.Fmt(totalCandInc)}";
        CandIncGrid.ItemsSource = _incCand.Select(x => new
        {
            DateFmt = Formatters.Dfmt(x.Date),
            x.Cat,
            x.Client,
            x.Country,
            x.Cand,
            x.Src,
            x.Sub,
            x.Recr,
            x.Bd,
            AmtFmt = Formatters.Fmt(x.Amt),
            x.Note
        }).ToList();

        ExpHeader.Text = $"Expense Records ({_expList.Count})";
        ExpSub.Text = $"Total: {Formatters.Fmt(totalExp)}";
        ExpGrid.ItemsSource = _expList.Select(x =>
        {
            var cols = Formatters.ExpenseColumns(x);
            return new
            {
                DateFmt = Formatters.Dfmt(x.Date),
                x.Branch,
                x.Group,
                x.Type,
                EmployeeDisplay = cols.EmployeeOrCountry,
                RoleDisplay = cols.Designation,
                ClientDisplay = cols.Client,
                CandCountDisplay = cols.CandidateCount,
                AmtFmt = Formatters.Fmt(x.Amt),
                NoteDisplay = string.IsNullOrWhiteSpace(x.Note) ? "-" : x.Note
            };
        }).ToList();

        PlHeader.Text = isMonthly
            ? $"Profit & Loss Monthly Summary ({_plData.Count})"
            : $"Profit & Loss Daily Timeline ({_plData.Count})";
        PlSub.Text = $"Net P&L: {Formatters.Fmt(totalPl)}";
        PlSub.Foreground = totalPl >= 0 ? green : red;
        PlGrid.ItemsSource = _plData.Select(x => new
        {
            DateFmt = x.Period,
            IncFmt = Formatters.Fmt(x.Income),
            ExpFmt = Formatters.Fmt(x.Expenses),
            PlFmt = Formatters.Fmt(x.Pl)
        }).ToList();

        InvHeader.Text = $"Investment Records ({_invList.Count})";
        InvSub.Text = $"Total: {Formatters.Fmt(totalInv)}";
        InvGrid.ItemsSource = _invList.Select(x => new
        {
            DateFmt = Formatters.Dfmt(x.Date),
            x.Branch,
            x.Type,
            NoteDisplay = string.IsNullOrWhiteSpace(x.Note) ? "-" : x.Note,
            AmtFmt = Formatters.Fmt(x.Amt)
        }).ToList();
    }

    private void Filter_Changed(object sender, EventArgs e) => Refresh();

    private void ExportExcel_Click(object sender, RoutedEventArgs e)
    {
        string from = (FromDateInput.SelectedDate ?? new DateTime(DateTime.Now.Year, 1, 1)).ToString("yyyy-MM-dd");
        string to = (ToDateInput.SelectedDate ?? new DateTime(DateTime.Now.Year, 12, 31)).ToString("yyyy-MM-dd");
        string section = SectionFilterInput.SelectedValue as string ?? "all";

        var dlg = new SaveFileDialog
        {
            FileName = $"Finance-Report-{from}-to-{to}.xlsx",
            Filter = "Excel Workbook (*.xlsx)|*.xlsx"
        };
        if (dlg.ShowDialog() == true)
        {
            ExcelService.ExportFinanceReport(dlg.FileName, section, _incAll, _incClient, _incCand, _expList, _plData, _invList);
            MessageBox.Show("Report saved (Excel).", "Export Complete", MessageBoxButton.OK, MessageBoxImage.Information);
        }
    }

    private void ExportCsv_Click(object sender, RoutedEventArgs e)
    {
        string from = (FromDateInput.SelectedDate ?? new DateTime(DateTime.Now.Year, 1, 1)).ToString("yyyy-MM-dd");
        string to = (ToDateInput.SelectedDate ?? new DateTime(DateTime.Now.Year, 12, 31)).ToString("yyyy-MM-dd");
        string section = SectionFilterInput.SelectedValue as string ?? "all";
        string branch = BranchFilterInput.SelectedItem as string ?? "All";

        var dlg = new SaveFileDialog
        {
            FileName = $"Finance-Report-{(branch == "All" ? "All-Branches" : branch)}-{from}-to-{to}.csv",
            Filter = "CSV File (*.csv)|*.csv"
        };
        if (dlg.ShowDialog() == true)
        {
            ExcelService.ExportFinanceReportCsv(dlg.FileName, section, _incAll, _expList, _plData, _invList);
            MessageBox.Show("Report saved (CSV).", "Export Complete", MessageBoxButton.OK, MessageBoxImage.Information);
        }
    }
}
