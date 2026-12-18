using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using TctFinance.Models;
using TctFinance.Services;
using TctFinance.Utils;

namespace TctFinance.Views;

public partial class ExpensesView : UserControl
{
    private AppState? _state;
    private string? _editingId;
    private List<ExpenseRecord> _pendingUpload = new();

    public ExpensesView()
    {
        InitializeComponent();
        DateInput.SelectedDate = DateTime.Today;
        CategoryInput.ItemsSource = FinanceConstants.ExpenseTypes.Keys.ToList();
        CategoryInput.SelectedIndex = 0;
        UpdateCategoryFields();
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

        AddBranchBtn.Visibility = _state.IsAdmin ? Visibility.Visible : Visibility.Collapsed;

        var currentBranch = BranchInput.SelectedItem as string;
        BranchInput.ItemsSource = _state.Firebase.Branches.ToList();
        if (_state.SelectedBranch != "All" && _state.Firebase.Branches.Contains(_state.SelectedBranch))
            BranchInput.SelectedItem = _state.SelectedBranch;
        else if (currentBranch != null && _state.Firebase.Branches.Contains(currentBranch))
            BranchInput.SelectedItem = currentBranch;
        else if (_state.Firebase.Branches.Count > 0)
            BranchInput.SelectedIndex = 0;

        UpdateWhoSuggestions();

        var list = _state.FilteredExpenses;
        double total = list.Sum(x => x.Amt);
        string ctx = _state.GetContextString();

        TableCtxText.Text = ctx;
        TotalHeaderText.Text = $"Total: {Formatters.Fmt(total)}";
        FooterTotalLabel.Text = $"{ctx} Total";
        FooterTotalText.Text = Formatters.Fmt(total);

        if (list.Count == 0)
        {
            ExpensesGrid.ItemsSource = null;
            ExpensesGrid.Visibility = Visibility.Collapsed;
            EmptyTableText.Visibility = Visibility.Visible;
            FooterTotalBar.Visibility = Visibility.Collapsed;
        }
        else
        {
            ExpensesGrid.Visibility = Visibility.Visible;
            EmptyTableText.Visibility = Visibility.Collapsed;
            FooterTotalBar.Visibility = Visibility.Visible;
            ExpensesGrid.ItemsSource = list.Select(x =>
            {
                var cols = Formatters.ExpenseColumns(x);
                return new
                {
                    x.Id,
                    x.Date,
                    x.Branch,
                    x.Group,
                    x.Type,
                    EmployeeDisplay = cols.EmployeeOrCountry,
                    RoleDisplay = cols.Designation,
                    ClientDisplay = cols.Client,
                    CandCountDisplay = cols.CandidateCount,
                    NoteDisplay = string.IsNullOrWhiteSpace(x.Note) ? "-" : x.Note,
                    AmtFmt = Formatters.Fmt(x.Amt)
                };
            }).ToList();
        }

        var grp = new[] { "Employee", "Utility", "Interview Trip", "Business Trip", "Candidate" };
        var pie = grp.Select(g => (g, list.Where(x => x.Group == g).Sum(x => x.Amt))).ToList();
        ExpensePieChart.SetData("Expenses by category", ctx, pie);
    }

    private void CategoryInput_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        UpdateCategoryFields();
        UpdateWhoSuggestions();
    }

    private void WhoInput_Changed(object sender, EventArgs e)
    {
        if (_state == null || _editingId != null) return;
        var cat = CategoryInput.SelectedItem as string ?? "Employee";
        if (cat != "Employee") return;

        var name = (WhoInput.SelectedItem as string ?? WhoInput.Text ?? string.Empty).Trim();
        if (string.IsNullOrEmpty(name)) return;

        var match = _state.Firebase.Expenses
            .Where(x => x.Group == "Employee"
                        && string.Equals(x.Who?.Trim(), name, StringComparison.OrdinalIgnoreCase)
                        && !string.IsNullOrWhiteSpace(x.Role))
            .OrderByDescending(x => x.Date)
            .FirstOrDefault();

        if (match != null)
            RoleInput.Text = match.Role.Trim();
    }

    private void UpdateCategoryFields()
    {
        var cat = CategoryInput.SelectedItem as string ?? "Employee";
        if (FinanceConstants.ExpenseTypes.TryGetValue(cat, out var types))
        {
            TypeInput.ItemsSource = types;
            TypeInput.SelectedIndex = 0;
        }

        WhoLabel.Text = cat switch
        {
            "Employee" => "Employee name",
            "Interview Trip" => "Client name",
            "Candidate" => "Client name",
            "Business Trip" => "Country",
            _ => "Not needed"
        };

        WhoWrap.Visibility = cat == "Utility" ? Visibility.Collapsed : Visibility.Visible;
        WhoInput.IsEnabled = cat != "Utility";
        if (cat == "Utility") WhoInput.Text = string.Empty;

        bool showRoleOrCand = cat is "Employee" or "Candidate";
        RoleLabel.Text = cat == "Candidate" ? "Candidate count" : "Designation";
        RoleWrap.Visibility = showRoleOrCand ? Visibility.Visible : Visibility.Collapsed;
        RoleInput.IsEnabled = showRoleOrCand;
        if (!showRoleOrCand) RoleInput.Text = string.Empty;
    }

    private void UpdateWhoSuggestions()
    {
        if (_state == null) return;
        var cat = CategoryInput.SelectedItem as string ?? "Employee";
        if (cat == "Employee")
        {
            WhoInput.ItemsSource = _state.Firebase.Expenses
                .Where(x => x.Group == "Employee" && !string.IsNullOrWhiteSpace(x.Who))
                .Select(x => x.Who.Trim())
                .Distinct()
                .OrderBy(x => x)
                .ToList();
        }
        else if (cat is "Interview Trip" or "Candidate")
        {
            WhoInput.ItemsSource = _state.Firebase.Income
                .Select(x => x.Client)
                .Concat(_state.Firebase.Expenses.Where(x => x.Group is "Interview Trip" or "Candidate").Select(x => x.Who))
                .Where(x => !string.IsNullOrWhiteSpace(x))
                .Select(x => x.Trim())
                .Distinct()
                .OrderBy(x => x)
                .ToList();
        }
        else
        {
            WhoInput.ItemsSource = null;
        }
    }

    private async void AddExpense_Click(object sender, RoutedEventArgs e)
    {
        if (_state == null) return;
        if (!double.TryParse(AmtInput.Text.Replace(",", "").Trim(), NumberStyles.Any, CultureInfo.InvariantCulture, out var amt) || amt < 0)
        {
            MessageBox.Show("Please enter a valid Amount.", "Validation", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        var cat = CategoryInput.SelectedItem as string ?? "Employee";
        var record = new ExpenseRecord
        {
            Id = _editingId ?? string.Empty,
            Date = (DateInput.SelectedDate ?? DateTime.Today).ToString("yyyy-MM-dd"),
            Branch = BranchInput.SelectedItem as string ?? "Bangalore",
            Group = cat,
            Type = TypeInput.SelectedItem as string ?? "Salary",
            Who = cat == "Utility" ? string.Empty : (WhoInput.Text ?? string.Empty).Trim(),
            Role = (cat is "Employee" or "Candidate") ? (RoleInput.Text ?? string.Empty).Trim() : string.Empty,
            Amt = amt,
            Note = (NoteInput.Text ?? string.Empty).Trim()
        };

        try
        {
            if (_editingId != null)
                await _state.Firebase.UpdateExpenseAsync(record);
            else
                await _state.Firebase.AddExpenseAsync(record);
            ResetForm();
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Failed to save expense: {ex.Message}", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void EditExpense_Click(object sender, RoutedEventArgs e)
    {
        if (_state == null) return;
        if (sender is Button btn && btn.Tag is string id)
        {
            var rec = _state.Firebase.Expenses.FirstOrDefault(x => x.Id == id);
            if (rec == null) return;

            var win = new EditRecordWindow(_state, rec) { Owner = Window.GetWindow(this) };
            win.ShowDialog();
        }
    }

    private void CancelEdit_Click(object sender, RoutedEventArgs e) => ResetForm();

    private void ResetForm()
    {
        _editingId = null;
        AmtInput.Text = string.Empty;
        NoteInput.Text = string.Empty;
        WhoInput.Text = string.Empty;
        RoleInput.Text = string.Empty;
        SubmitBtn.Content = "+ Add";
        CancelEditBtn.Visibility = Visibility.Collapsed;
    }

    private async void DeleteExpense_Click(object sender, RoutedEventArgs e)
    {
        if (_state == null) return;
        if (sender is Button btn && btn.Tag is string id)
        {
            if (MessageBox.Show("Are you sure you want to delete this expense entry?", "Confirm Delete",
                    MessageBoxButton.YesNo, MessageBoxImage.Warning) == MessageBoxResult.Yes)
            {
                await _state.Firebase.DeleteExpenseAsync(id);
            }
        }
    }

    private void AddBranch_Click(object sender, RoutedEventArgs e)
    {
        if (_state == null) return;
        var win = new AddBranchWindow(_state) { Owner = Window.GetWindow(this) };
        win.ShowDialog();
    }

    private void DownloadTemplate_Click(object sender, RoutedEventArgs e)
    {
        if (_state == null) return;
        var dlg = new SaveFileDialog
        {
            FileName = "Expenses-Upload-Format.xlsx",
            Filter = "Excel Workbook (*.xlsx)|*.xlsx"
        };
        if (dlg.ShowDialog() == true)
        {
            ExcelService.SaveExpensesTemplate(dlg.FileName, _state.Firebase.Branches);
        }
    }

    private void UploadExcel_Click(object sender, RoutedEventArgs e)
    {
        if (_state == null) return;
        var dlg = new OpenFileDialog
        {
            Filter = "Excel or CSV (*.xlsx;*.csv)|*.xlsx;*.csv"
        };
        if (dlg.ShowDialog() != true) return;

        try
        {
            var (items, msg) = ExcelService.ParseExpensesFile(dlg.FileName, _state.Firebase.Branches);
            _pendingUpload = items;
            UploadMsgText.Text = msg.Replace("added.", "ready to upload.");

            if (items.Count > 0)
            {
                var fileName = System.IO.Path.GetFileName(dlg.FileName);
                UploadPreviewTitle.Text = $"{fileName} — {items.Count} row(s) | Total: {Formatters.Fmt(items.Sum(x => x.Amt))}";
                UploadPreviewGrid.ItemsSource = items.Select(x =>
                {
                    var cols = Formatters.ExpenseColumns(x);
                    return new
                    {
                        x.Date,
                        x.Branch,
                        x.Group,
                        x.Type,
                        EmployeeDisplay = cols.EmployeeOrCountry,
                        RoleDisplay = cols.Designation,
                        ClientDisplay = cols.Client,
                        CandCountDisplay = cols.CandidateCount,
                        x.Amt,
                        x.Note
                    };
                }).ToList();
                UploadPreviewPanel.Visibility = Visibility.Visible;
                SubmitUploadBtn.Content = $"✓ Submit ({items.Count})";
                SubmitUploadBtn.IsEnabled = true;
            }
            else
            {
                UploadPreviewPanel.Visibility = Visibility.Collapsed;
            }
        }
        catch (Exception ex)
        {
            _pendingUpload.Clear();
            UploadPreviewPanel.Visibility = Visibility.Collapsed;
            UploadMsgText.Text = $"Could not read this file: {ex.Message}";
        }
    }

    private async void SubmitUpload_Click(object sender, RoutedEventArgs e)
    {
        if (_state == null || _pendingUpload.Count == 0) return;

        SubmitUploadBtn.IsEnabled = false;
        ResetUploadBtn.IsEnabled = false;
        SubmitUploadBtn.Content = "Uploading...";

        try
        {
            var toUpload = _pendingUpload.ToList();
            _pendingUpload.Clear();
            await _state.Firebase.AddExpensesBatchAsync(toUpload);
            UploadMsgText.Text = $"{toUpload.Count} expense row(s) uploaded to live database.";
            UploadPreviewGrid.ItemsSource = null;
            UploadPreviewPanel.Visibility = Visibility.Collapsed;
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Upload failed: {ex.Message}", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
        }
        finally
        {
            SubmitUploadBtn.IsEnabled = true;
            ResetUploadBtn.IsEnabled = true;
            SubmitUploadBtn.Content = "✓ Submit";
        }
    }

    private void ResetUpload_Click(object sender, RoutedEventArgs e)
    {
        _pendingUpload.Clear();
        UploadPreviewGrid.ItemsSource = null;
        UploadPreviewPanel.Visibility = Visibility.Collapsed;
        UploadMsgText.Text = "Upload cleared. Download the format, fill in your details, then upload the file here.";
    }
}
