using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using TctFinance.Models;
using TctFinance.Services;
using TctFinance.Utils;

namespace TctFinance.Views;

public partial class EditRecordWindow : Window
{
    private readonly AppState _state;
    private readonly ExpenseRecord? _expense;
    private readonly IncomeRecord? _income;
    private readonly InvestmentRecord? _investment;

    private DatePicker? _dpDate;
    private ComboBox? _cbBranch;
    private ComboBox? _cbGroup;
    private ComboBox? _cbType;
    private ComboBox? _cbWho;
    private TextBlock? _lblWho;
    private StackPanel? _cellWho;
    private TextBox? _tbRole;
    private TextBlock? _lblRole;
    private StackPanel? _cellRole;
    private TextBox? _tbAmt;
    private TextBox? _tbNote;

    // Income fields
    private ComboBox? _cbItype;
    private ComboBox? _cbCat;
    private ComboBox? _cbClient;
    private TextBox? _tbCountry;
    private TextBox? _tbCandCount;
    private ComboBox? _cbCur;
    private TextBox? _tbFamt;
    private TextBox? _tbRate;
    private TextBox? _tbInr;
    private TextBox? _tbCand;
    private ComboBox? _cbSrc;
    private TextBox? _tbSub;
    private StackPanel? _cellSub;
    private TextBox? _tbRecr;
    private StackPanel? _cellRecr;
    private TextBox? _tbBd;

    public EditRecordWindow(AppState state, ExpenseRecord expense)
    {
        InitializeComponent();
        ApplyResponsiveBounds();
        _state = state;
        _expense = expense;
        HeaderTitle.Text = "Edit Expense";
        HeaderSubtitle.Text = $"Update expense entry ({expense.Date})";
        BuildExpenseForm(expense);
    }

    public EditRecordWindow(AppState state, IncomeRecord income)
    {
        InitializeComponent();
        ApplyResponsiveBounds();
        _state = state;
        _income = income;
        HeaderTitle.Text = "Edit Income";
        HeaderSubtitle.Text = $"Update {income.Itype} income entry ({income.Date})";
        BuildIncomeForm(income);
    }

    public EditRecordWindow(AppState state, InvestmentRecord investment)
    {
        InitializeComponent();
        ApplyResponsiveBounds();
        _state = state;
        _investment = investment;
        HeaderTitle.Text = "Edit Investment";
        HeaderSubtitle.Text = $"Update investment entry ({investment.Date})";
        BuildInvestmentForm(investment);
    }

    private void ApplyResponsiveBounds()
    {
        var workArea = SystemParameters.WorkArea;
        Width = Math.Min(700, Math.Max(460, workArea.Width * 0.85));
        MaxHeight = workArea.Height * 0.88;
        FieldsScroll.MaxHeight = Math.Max(260, MaxHeight - 150);
    }

    private void BuildExpenseForm(ExpenseRecord exp)
    {
        _dpDate = AddDateRow("Date", exp.Date);
        _cbBranch = AddComboRow("Branch", _state.Firebase.Branches, exp.Branch);
        _cbGroup = AddComboRow("Category", FinanceConstants.ExpenseTypes.Keys, exp.Group);
        _cbType = AddComboRow("Type", FinanceConstants.ExpenseTypes.GetValueOrDefault(exp.Group, Array.Empty<string>()), exp.Type);

        (_cbWho, _lblWho, _cellWho) = AddEditableComboRow("Employee name", GetExpenseWhoSuggestions(exp.Group), exp.Who);
        (_tbRole, _lblRole, _cellRole) = AddTextRowWithRefs("Designation", exp.Role);
        _tbAmt = AddTextRow("Amount (₹)", exp.Amt.ToString(CultureInfo.InvariantCulture));
        _tbNote = AddTextRow("Note", exp.Note);

        void ApplyCategoryVisibility(string g, bool resetType)
        {
            if (resetType && FinanceConstants.ExpenseTypes.TryGetValue(g, out var types))
            {
                _cbType.ItemsSource = types;
                _cbType.SelectedIndex = 0;
            }

            _lblWho.Text = g switch
            {
                "Employee" => "Employee name",
                "Interview Trip" => "Client name",
                "Candidate" => "Client name",
                "Business Trip" => "Country",
                _ => "Not needed"
            };

            _cbWho.ItemsSource = GetExpenseWhoSuggestions(g);
            _cellWho.Visibility = g == "Utility" ? Visibility.Collapsed : Visibility.Visible;
            if (g == "Utility") _cbWho.Text = string.Empty;

            bool showRoleOrCand = g is "Employee" or "Candidate";
            _lblRole!.Text = g == "Candidate" ? "Candidate count" : "Designation";
            _cellRole.Visibility = showRoleOrCand ? Visibility.Visible : Visibility.Collapsed;
            if (!showRoleOrCand) _tbRole.Text = string.Empty;
        }

        _cbGroup.SelectionChanged += (_, _) =>
        {
            var g = _cbGroup.SelectedItem as string ?? "Employee";
            ApplyCategoryVisibility(g, resetType: true);
        };

        void AutoDetectDesignation()
        {
            var g = _cbGroup.SelectedItem as string ?? "Employee";
            if (g != "Employee") return;
            var name = (_cbWho.SelectedItem as string ?? _cbWho.Text ?? string.Empty).Trim();
            if (string.IsNullOrEmpty(name)) return;
            var match = _state.Firebase.Expenses
                .Where(x => x.Group == "Employee"
                            && string.Equals(x.Who?.Trim(), name, StringComparison.OrdinalIgnoreCase)
                            && !string.IsNullOrWhiteSpace(x.Role))
                .OrderByDescending(x => x.Date)
                .FirstOrDefault();
            if (match != null)
                _tbRole.Text = match.Role.Trim();
        }

        _cbWho.SelectionChanged += (_, _) => AutoDetectDesignation();
        _cbWho.AddHandler(TextBoxBase.TextChangedEvent, new RoutedEventHandler((_, _) => AutoDetectDesignation()));

        ApplyCategoryVisibility(exp.Group, resetType: false);
    }

    private List<string> GetExpenseWhoSuggestions(string cat)
    {
        if (cat == "Employee")
        {
            return _state.Firebase.Expenses
                .Where(x => x.Group == "Employee" && !string.IsNullOrWhiteSpace(x.Who))
                .Select(x => x.Who.Trim())
                .Distinct()
                .OrderBy(x => x)
                .ToList();
        }
        if (cat is "Interview Trip" or "Candidate")
        {
            return _state.Firebase.Income
                .Select(x => x.Client)
                .Concat(_state.Firebase.Expenses.Where(x => x.Group is "Interview Trip" or "Candidate").Select(x => x.Who))
                .Where(x => !string.IsNullOrWhiteSpace(x))
                .Select(x => x.Trim())
                .Distinct()
                .OrderBy(x => x)
                .ToList();
        }
        return new List<string>();
    }

    private void BuildIncomeForm(IncomeRecord inc)
    {
        _dpDate = AddDateRow("Date", inc.Date);
        _cbItype = AddComboRow("Type of Income", new[] { "By Client", "By Candidate" }, inc.Itype);
        _cbItype.IsEnabled = false;

        var clients = _state.Firebase.Income
            .Select(x => x.Client)
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .Select(x => x.Trim())
            .Distinct()
            .OrderBy(x => x)
            .ToList();

        if (inc.Itype == "By Client")
        {
            _cbCat = AddComboRow("Category", FinanceConstants.ClientIncomeCats, inc.Cat);
            (_cbClient, _, _) = AddEditableComboRow("Client Co Name", clients, inc.Client);
            _tbCountry = AddTextRow("Country", inc.Country);
            _tbCandCount = AddTextRow("Number of candidates", inc.CandCount);
            _cbCur = AddComboRow("Currency", FinanceConstants.Currencies, string.IsNullOrEmpty(inc.Cur) ? "USD" : inc.Cur);
            _tbFamt = AddTextRow("Amount (in currency)", inc.Famt?.ToString(CultureInfo.InvariantCulture) ?? "0");
            _tbRate = AddTextRow("Rate (₹ per 1 unit)", inc.Rate?.ToString(CultureInfo.InvariantCulture) ?? "1");
            _tbInr = AddTextRow("Amount in INR", Formatters.Fmt(inc.Amt));
            _tbInr.IsReadOnly = true;

            void Recalc()
            {
                if (double.TryParse(_tbFamt.Text.Trim(), NumberStyles.Any, CultureInfo.InvariantCulture, out var fa) &&
                    double.TryParse(_tbRate.Text.Trim(), NumberStyles.Any, CultureInfo.InvariantCulture, out var rt))
                    _tbInr.Text = Formatters.Fmt(fa * rt);
            }

            _cbCur.SelectionChanged += (_, _) =>
            {
                if (_cbCur.SelectedItem is string code)
                {
                    double r = _state.Firebase.Rates.TryGetValue(code, out var sr)
                        ? sr
                        : FinanceConstants.DefaultRates.GetValueOrDefault(code, 1);
                    _tbRate.Text = r.ToString(CultureInfo.InvariantCulture);
                    Recalc();
                }
            };
            _tbFamt.TextChanged += (_, _) => Recalc();
            _tbRate.TextChanged += (_, _) => Recalc();
        }
        else
        {
            _cbCat = AddComboRow("Category", FinanceConstants.CandidateIncomeCats, inc.Cat);
            (_cbClient, _, _) = AddEditableComboRow("Client name", clients, inc.Client);
            _tbCountry = AddTextRow("Country", inc.Country);
            _tbCand = AddTextRow("Candidate Name", inc.Cand);
            _cbSrc = AddComboRow("Source", new[] { "Direct", "Subagent" }, string.IsNullOrEmpty(inc.Src) ? "Direct" : inc.Src);
            (_tbSub, _cellSub) = AddTextRowWithCell("Subagent name", inc.Sub);
            (_tbRecr, _cellRecr) = AddTextRowWithCell("Recruiter name", inc.Recr);
            _tbBd = AddTextRow("BD Name", inc.Bd);
            _tbAmt = AddTextRow("Amount (₹)", inc.Amt.ToString(CultureInfo.InvariantCulture));

            void ApplySourceVisibility()
            {
                bool isSub = (_cbSrc.SelectedItem as string) == "Subagent";
                _cellSub.Visibility = isSub ? Visibility.Visible : Visibility.Collapsed;
                _cellRecr.Visibility = isSub ? Visibility.Collapsed : Visibility.Visible;
            }

            _cbSrc.SelectionChanged += (_, _) => ApplySourceVisibility();
            ApplySourceVisibility();
        }

        _tbNote = AddTextRow("Note", inc.Note);
    }

    private void BuildInvestmentForm(InvestmentRecord inv)
    {
        _dpDate = AddDateRow("Date", inv.Date);
        _cbBranch = AddComboRow("Branch", _state.Firebase.Branches, inv.Branch);
        _cbType = AddComboRow("Type", FinanceConstants.InvestmentTypes, inv.Type);
        _tbAmt = AddTextRow("Amount (₹)", inv.Amt.ToString(CultureInfo.InvariantCulture));
        _tbNote = AddTextRow("Description", inv.Note);
    }

    private DatePicker AddDateRow(string label, string dateStr)
    {
        var dp = new DatePicker
        {
            SelectedDate = DateTime.TryParse(dateStr, out var dt) ? dt : DateTime.Today,
            FontSize = 12
        };
        AddFieldCell(label, dp);
        return dp;
    }

    private ComboBox AddComboRow(string label, IEnumerable<string> items, string selected)
    {
        var list = items.ToList();
        var cb = new ComboBox
        {
            ItemsSource = list,
            FontSize = 12,
            Padding = new Thickness(8, 6, 8, 6)
        };
        cb.SelectedItem = list.Contains(selected) ? selected : list.FirstOrDefault();
        AddFieldCell(label, cb);
        return cb;
    }

    private (ComboBox Box, TextBlock Label, StackPanel Cell) AddEditableComboRow(string label, IEnumerable<string> items, string currentText)
    {
        var list = items.ToList();
        var cb = new ComboBox
        {
            IsEditable = true,
            ItemsSource = list,
            Text = currentText ?? string.Empty,
            FontSize = 12,
            Padding = new Thickness(8, 6, 8, 6)
        };
        var (lbl, cell) = AddFieldCellWithRefs(label, cb);
        return (cb, lbl, cell);
    }

    private TextBox AddTextRow(string label, string text) => AddTextRowWithCell(label, text).Box;

    private (TextBox Box, StackPanel Cell) AddTextRowWithCell(string label, string text)
    {
        var (box, _, cell) = AddTextRowWithRefs(label, text);
        return (box, cell);
    }

    private (TextBox Box, TextBlock Label, StackPanel Cell) AddTextRowWithRefs(string label, string text)
    {
        var tb = new TextBox
        {
            Text = text ?? string.Empty,
            FontSize = 12,
            Padding = new Thickness(8, 6, 8, 6)
        };
        var (lbl, cell) = AddFieldCellWithRefs(label, tb);
        return (tb, lbl, cell);
    }

    private void AddFieldCell(string label, UIElement control) => AddFieldCellWithRefs(label, control);

    private (TextBlock Label, StackPanel Cell) AddFieldCellWithRefs(string label, UIElement control)
    {
        var cell = new StackPanel { Margin = new Thickness(0, 0, 12, 10) };
        var lbl = new TextBlock
        {
            Text = label,
            FontSize = 11.5,
            Foreground = (Brush)Application.Current.Resources["MutedBrush"],
            Margin = new Thickness(0, 0, 0, 3)
        };
        cell.Children.Add(lbl);
        cell.Children.Add(control);
        FieldsHost.Children.Add(cell);
        return (lbl, cell);
    }

    private async void Save_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            if (_expense != null)
            {
                if (!double.TryParse(_tbAmt!.Text.Replace(",", "").Trim(), NumberStyles.Any, CultureInfo.InvariantCulture, out var amt) || amt < 0)
                {
                    MessageBox.Show("Please enter a valid Amount.", "Validation", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }
                var g = _cbGroup!.SelectedItem as string ?? "Employee";
                _expense.Date = (_dpDate!.SelectedDate ?? DateTime.Today).ToString("yyyy-MM-dd");
                _expense.Branch = _cbBranch!.SelectedItem as string ?? "Bangalore";
                _expense.Group = g;
                _expense.Type = _cbType!.SelectedItem as string ?? "Salary";
                _expense.Who = g == "Utility" ? string.Empty : (_cbWho!.Text ?? string.Empty).Trim();
                _expense.Role = (g is "Employee" or "Candidate") ? _tbRole!.Text.Trim() : string.Empty;
                _expense.Amt = amt;
                _expense.Note = _tbNote!.Text.Trim();

                await _state.Firebase.UpdateExpenseAsync(_expense);
            }
            else if (_income != null)
            {
                _income.Date = (_dpDate!.SelectedDate ?? DateTime.Today).ToString("yyyy-MM-dd");
                _income.Cat = _cbCat!.SelectedItem as string ?? _income.Cat;
                _income.Client = (_cbClient!.Text ?? string.Empty).Trim();
                _income.Country = _tbCountry!.Text.Trim();
                _income.Note = _tbNote!.Text.Trim();

                if (_income.Itype == "By Client")
                {
                    if (!double.TryParse(_tbFamt!.Text.Trim(), NumberStyles.Any, CultureInfo.InvariantCulture, out var fa) || fa <= 0 ||
                        !double.TryParse(_tbRate!.Text.Trim(), NumberStyles.Any, CultureInfo.InvariantCulture, out var rt) || rt <= 0)
                    {
                        MessageBox.Show("Please enter valid Foreign Amount and Rate.", "Validation", MessageBoxButton.OK, MessageBoxImage.Warning);
                        return;
                    }
                    _income.CandCount = _tbCandCount!.Text.Trim();
                    _income.Cur = _cbCur!.SelectedItem as string ?? "USD";
                    _income.Famt = fa;
                    _income.Rate = rt;
                    _income.Amt = Math.Round(fa * rt, 2);
                }
                else
                {
                    if (!double.TryParse(_tbAmt!.Text.Replace(",", "").Trim(), NumberStyles.Any, CultureInfo.InvariantCulture, out var a) || a <= 0)
                    {
                        MessageBox.Show("Please enter a valid Amount (₹).", "Validation", MessageBoxButton.OK, MessageBoxImage.Warning);
                        return;
                    }
                    var src = _cbSrc!.SelectedItem as string ?? "Direct";
                    _income.Cand = _tbCand!.Text.Trim();
                    _income.Src = src;
                    _income.Sub = src == "Subagent" ? _tbSub!.Text.Trim() : string.Empty;
                    _income.Recr = src == "Direct" ? _tbRecr!.Text.Trim() : string.Empty;
                    _income.Bd = _tbBd!.Text.Trim();
                    _income.Amt = a;
                }

                await _state.Firebase.UpdateIncomeAsync(_income);
            }
            else if (_investment != null)
            {
                if (!double.TryParse(_tbAmt!.Text.Replace(",", "").Trim(), NumberStyles.Any, CultureInfo.InvariantCulture, out var amt) || amt < 0)
                {
                    MessageBox.Show("Please enter a valid Amount.", "Validation", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }
                _investment.Date = (_dpDate!.SelectedDate ?? DateTime.Today).ToString("yyyy-MM-dd");
                _investment.Branch = _cbBranch!.SelectedItem as string ?? "Bangalore";
                _investment.Type = _cbType!.SelectedItem as string ?? FinanceConstants.InvestmentTypes[0];
                _investment.Amt = amt;
                _investment.Note = _tbNote!.Text.Trim();

                await _state.Firebase.UpdateInvestmentAsync(_investment);
            }

            DialogResult = true;
            Close();
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Failed to save changes: {ex.Message}", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void Cancel_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
        Close();
    }
}
