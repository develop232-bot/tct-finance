using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using TctFinance.Models;
using TctFinance.Services;
using TctFinance.Utils;

namespace TctFinance.Views;

public partial class InvestmentView : UserControl
{
    private AppState? _state;
    private string? _editingId;

    public InvestmentView()
    {
        InitializeComponent();
        DateInput.SelectedDate = DateTime.Today;
        TypeInput.ItemsSource = FinanceConstants.InvestmentTypes;
        TypeInput.SelectedIndex = 0;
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

        var currentBranch = BranchInput.SelectedItem as string;
        BranchInput.ItemsSource = _state.Firebase.Branches.ToList();
        if (_state.SelectedBranch != "All" && _state.Firebase.Branches.Contains(_state.SelectedBranch))
            BranchInput.SelectedItem = _state.SelectedBranch;
        else if (currentBranch != null && _state.Firebase.Branches.Contains(currentBranch))
            BranchInput.SelectedItem = currentBranch;
        else if (_state.Firebase.Branches.Count > 0)
            BranchInput.SelectedIndex = 0;

        var list = _state.FilteredInvestments;
        double total = list.Sum(x => x.Amt);
        string ctx = _state.GetContextString();

        var pie = FinanceConstants.InvestmentTypes
            .Select(t => (t, list.Where(x => x.Type == t).Sum(x => x.Amt)))
            .ToList();
        InvestmentPieChart.SetData("Investment by type", ctx, pie);

        CountCtxText.Text = $"{list.Count} entries ({ctx})";
        FooterLabelText.Text = $"{ctx} Total";
        FooterTotalText.Text = Formatters.Fmt(total);

        if (list.Count == 0)
        {
            InvestmentsGrid.ItemsSource = null;
            InvestmentsGrid.Visibility = Visibility.Collapsed;
            EmptyTableText.Visibility = Visibility.Visible;
        }
        else
        {
            InvestmentsGrid.Visibility = Visibility.Visible;
            EmptyTableText.Visibility = Visibility.Collapsed;
            InvestmentsGrid.ItemsSource = list.Select(x => new
            {
                x.Id,
                x.Date,
                x.Branch,
                x.Type,
                NoteDisplay = string.IsNullOrWhiteSpace(x.Note) ? "-" : x.Note,
                AmtFmt = Formatters.Fmt(x.Amt)
            }).ToList();
        }
    }

    private async void AddInvestment_Click(object sender, RoutedEventArgs e)
    {
        if (_state == null) return;
        if (!double.TryParse(AmtInput.Text.Replace(",", "").Trim(), NumberStyles.Any, CultureInfo.InvariantCulture, out var amt) || amt < 0)
        {
            MessageBox.Show("Please enter a valid Amount.", "Validation", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        var rec = new InvestmentRecord
        {
            Id = _editingId ?? string.Empty,
            Date = (DateInput.SelectedDate ?? DateTime.Today).ToString("yyyy-MM-dd"),
            Branch = BranchInput.SelectedItem as string ?? "Bangalore",
            Type = TypeInput.SelectedItem as string ?? FinanceConstants.InvestmentTypes[0],
            Note = (NoteInput.Text ?? string.Empty).Trim(),
            Amt = amt
        };

        try
        {
            if (_editingId != null)
                await _state.Firebase.UpdateInvestmentAsync(rec);
            else
                await _state.Firebase.AddInvestmentAsync(rec);
            ResetForm();
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Failed to save investment: {ex.Message}", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void EditInvestment_Click(object sender, RoutedEventArgs e)
    {
        if (_state == null) return;
        if (sender is Button btn && btn.Tag is string id)
        {
            var rec = _state.Firebase.Investments.FirstOrDefault(x => x.Id == id);
            if (rec == null) return;

            _editingId = rec.Id;
            if (DateTime.TryParse(rec.Date, out var dt))
                DateInput.SelectedDate = dt;
            BranchInput.SelectedItem = rec.Branch;
            TypeInput.SelectedItem = rec.Type;
            AmtInput.Text = rec.Amt.ToString(CultureInfo.InvariantCulture);
            NoteInput.Text = rec.Note;

            SubmitBtn.Content = "Save";
            CancelEditBtn.Visibility = Visibility.Visible;
        }
    }

    private void CancelEdit_Click(object sender, RoutedEventArgs e) => ResetForm();

    private void ResetForm()
    {
        _editingId = null;
        AmtInput.Text = string.Empty;
        NoteInput.Text = string.Empty;
        SubmitBtn.Content = "+ Add";
        CancelEditBtn.Visibility = Visibility.Collapsed;
    }

    private async void DeleteInvestment_Click(object sender, RoutedEventArgs e)
    {
        if (_state == null) return;
        if (sender is Button btn && btn.Tag is string id)
            await _state.Firebase.DeleteInvestmentAsync(id);
    }

    private void DownloadTemplate_Click(object sender, RoutedEventArgs e)
    {
        if (_state == null) return;
        var dlg = new SaveFileDialog
        {
            FileName = "Investment-Upload-Format.xlsx",
            Filter = "Excel Workbook (*.xlsx)|*.xlsx"
        };
        if (dlg.ShowDialog() == true)
            ExcelService.SaveInvestmentTemplate(dlg.FileName, _state.Firebase.Branches);
    }

    private async void UploadExcel_Click(object sender, RoutedEventArgs e)
    {
        if (_state == null) return;
        var dlg = new OpenFileDialog { Filter = "Excel or CSV (*.xlsx;*.csv)|*.xlsx;*.csv" };
        if (dlg.ShowDialog() != true) return;

        try
        {
            var (items, msg) = ExcelService.ParseInvestmentsFile(dlg.FileName, _state.Firebase.Branches);
            if (items.Count > 0)
                await _state.Firebase.AddInvestmentsBatchAsync(items);
            UploadMsgText.Text = msg;
        }
        catch (Exception ex)
        {
            UploadMsgText.Text = $"Could not read this file: {ex.Message}";
        }
    }
}
