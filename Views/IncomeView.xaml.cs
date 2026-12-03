using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.Win32;
using TctFinance.Models;
using TctFinance.Services;
using TctFinance.Utils;

namespace TctFinance.Views;

public partial class IncomeView : UserControl
{
    private AppState? _state;
    private string _activeViewTab = "all";
    private bool _buildingRates;
    private string? _editingId;
    private List<IncomeRecord> _pendingUpload = new();

    public IncomeView()
    {
        InitializeComponent();
        DateInput.SelectedDate = DateTime.Today;
        ClientCatInput.ItemsSource = FinanceConstants.ClientIncomeCats;
        ClientCatInput.SelectedIndex = 0;
        CandCatInput.ItemsSource = FinanceConstants.CandidateIncomeCats;
        CandCatInput.SelectedIndex = 0;

        CurrencyInput.ItemsSource = FinanceConstants.CurrencyOptions.Select(c => new FilterOption(c.Code, c.Label)).ToList();
        CurrencyInput.DisplayMemberPath = "Label";
        CurrencyInput.SelectedValuePath = "Code";
        CurrencyInput.SelectedValue = "USD";
        RateInput.Text = FinanceConstants.DefaultRates["USD"].ToString(CultureInfo.InvariantCulture);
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

        var clients = _state.Firebase.Income
            .Select(x => x.Client)
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .Distinct()
            .OrderBy(x => x)
            .ToList();
        ClientCoInput.ItemsSource = clients;
        CandClientInput.ItemsSource = clients;

        BuildExchangeRatesUi();

        var list = _state.FilteredIncome;
        var clientList = list.Where(x => x.Itype == "By Client").ToList();
        var candList = list.Where(x => x.Itype != "By Client").ToList();

        double totalClient = clientList.Sum(x => x.Amt);
        double totalCand = candList.Sum(x => x.Amt);
        double totalAll = list.Sum(x => x.Amt);
        string ctx = _state.GetContextString();

        var pie = Formatters.CalcIncomeCategories(list);
        IncomePieChart.SetData("Income by category", ctx, pie,
            new[] { "#0b2a5b", "#1d4ed8", "#38bdf8", "#93c5fd", "#60a5fa", "#7dd3fc", "#1e3a8a" });

        TabAllBtn.Content = $"All Income ({list.Count})";
        TabClientBtn.Content = $"By Client ({clientList.Count})";
        TabCandidateBtn.Content = $"By Candidate ({candList.Count})";
        TotalsRibbonText.Text = $"Client: {Formatters.Fmt(totalClient)}  •  Candidate: {Formatters.Fmt(totalCand)}  •  Total ({ctx}): {Formatters.Fmt(totalAll)}";

        UpdateTabButtonsStyle();

        ClientTableCard.Visibility = (_activeViewTab is "all" or "client") ? Visibility.Visible : Visibility.Collapsed;
        CandidateTableCard.Visibility = (_activeViewTab is "all" or "candidate") ? Visibility.Visible : Visibility.Collapsed;

        ClientTableHeader.Text = $"By Client Income ({clientList.Count})";
        ClientSubtotalText.Text = $"Subtotal: {Formatters.Fmt(totalClient)}";
        ClientGrid.ItemsSource = clientList.Select(x => new
        {
            x.Id,
            x.Date,
            x.Cat,
            x.Client,
            x.Country,
            x.CandCount,
            x.Cur,
            FamtDisplay = x.Famt.HasValue ? x.Famt.Value.ToString("N2", CultureInfo.InvariantCulture) : "",
            RateDisplay = x.Rate.HasValue ? $"@ {x.Rate.Value}" : "",
            AmtFmt = Formatters.Fmt(x.Amt),
            x.Note
        }).ToList();

        CandidateTableHeader.Text = $"By Candidate Income ({candList.Count})";
        CandidateSubtotalText.Text = $"Subtotal: {Formatters.Fmt(totalCand)}";
        CandidateGrid.ItemsSource = candList.Select(x => new
        {
            x.Id,
            x.Date,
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
    }

    private void BuildExchangeRatesUi()
    {
        if (_state == null) return;
        _buildingRates = true;
        RatesExpander.Header = $"Exchange rates (₹ per 1 unit): updated {Formatters.Dfmt(_state.Firebase.Rdate)}";
        RatesPanel.Children.Clear();

        foreach (var (code, label) in FinanceConstants.CurrencyOptions.Where(c => c.Code != "INR"))
        {
            double val = _state.Firebase.Rates.TryGetValue(code, out var r) ? r : 1;
            var stack = new StackPanel { Width = 175, Margin = new Thickness(0, 0, 12, 8) };
            stack.Children.Add(new TextBlock
            {
                Text = label,
                FontSize = 11.5,
                Foreground = (Brush)Application.Current.Resources["MutedBrush"],
                Margin = new Thickness(0, 0, 0, 3)
            });
            var tb = new TextBox
            {
                Text = val.ToString(CultureInfo.InvariantCulture),
                Tag = code,
                Padding = new Thickness(8, 5, 8, 5),
                FontSize = 12,
                Background = (Brush)Application.Current.Resources["InputBgBrush"],
                Foreground = (Brush)Application.Current.Resources["InkBrush"],
                BorderBrush = (Brush)Application.Current.Resources["LineBrush"]
            };
            tb.LostFocus += async (s, _) =>
            {
                if (_buildingRates || _state == null) return;
                if (s is TextBox box && box.Tag is string cur &&
                    double.TryParse(box.Text.Trim(), NumberStyles.Any, CultureInfo.InvariantCulture, out var num) && num > 0)
                {
                    await _state.Firebase.UpdateRateAsync(cur, num);
                }
            };
            stack.Children.Add(tb);
            RatesPanel.Children.Add(stack);
        }
        _buildingRates = false;
    }

    private void TypeOfIncome_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (CfCat == null || CdCat == null) return;
        bool isClient = (TypeOfIncomeInput.SelectedItem as ComboBoxItem)?.Content?.ToString() == "By Client";
        var cVis = isClient ? Visibility.Visible : Visibility.Collapsed;
        var dVis = isClient ? Visibility.Collapsed : Visibility.Visible;

        CfCat.Visibility = cVis;
        CfClient.Visibility = cVis;
        CfCountry.Visibility = cVis;
        CfCandCount.Visibility = cVis;
        CfCur.Visibility = cVis;
        CfFamt.Visibility = cVis;
        CfRate.Visibility = cVis;
        CfInr.Visibility = cVis;

        CdCat.Visibility = dVis;
        CdClient.Visibility = dVis;
        CdCountry.Visibility = dVis;
        CdCand.Visibility = dVis;
        CdSrc.Visibility = dVis;
        CdBd.Visibility = dVis;
        CdAmt.Visibility = dVis;

        if (isClient)
        {
            RecruiterWrap.Visibility = Visibility.Collapsed;
            SubagentWrap.Visibility = Visibility.Collapsed;
        }
        else
        {
            bool isSub = (SourceInput.SelectedItem as ComboBoxItem)?.Content?.ToString() == "Subagent";
            RecruiterWrap.Visibility = isSub ? Visibility.Collapsed : Visibility.Visible;
            SubagentWrap.Visibility = isSub ? Visibility.Visible : Visibility.Collapsed;
        }
    }

    private void SourceInput_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (RecruiterWrap == null || SubagentWrap == null) return;
        bool isSub = (SourceInput.SelectedItem as ComboBoxItem)?.Content?.ToString() == "Subagent";
        RecruiterWrap.Visibility = isSub ? Visibility.Collapsed : Visibility.Visible;
        SubagentWrap.Visibility = isSub ? Visibility.Visible : Visibility.Collapsed;
    }

    private void CurrencyInput_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_state == null || RateInput == null) return;
        if (CurrencyInput.SelectedValue is string code)
        {
            double rate = _state.Firebase.Rates.TryGetValue(code, out var r)
                ? r
                : FinanceConstants.DefaultRates.GetValueOrDefault(code, 1);
            RateInput.Text = rate.ToString(CultureInfo.InvariantCulture);
            UpdateInrPreview();
        }
    }

    private void ForeignOrRate_Changed(object sender, TextChangedEventArgs e) => UpdateInrPreview();

    private void UpdateInrPreview()
    {
        if (ForeignAmtInput == null || RateInput == null || InrAmtDisplay == null) return;
        if (double.TryParse(ForeignAmtInput.Text.Trim(), NumberStyles.Any, CultureInfo.InvariantCulture, out var fa) && fa > 0 &&
            double.TryParse(RateInput.Text.Trim(), NumberStyles.Any, CultureInfo.InvariantCulture, out var rt) && rt > 0)
        {
            InrAmtDisplay.Text = Formatters.Fmt(fa * rt);
        }
        else
        {
            InrAmtDisplay.Text = string.Empty;
        }
    }

    private async void AddIncome_Click(object sender, RoutedEventArgs e)
    {
        if (_state == null) return;
        string date = (DateInput.SelectedDate ?? DateTime.Today).ToString("yyyy-MM-dd");
        bool isClient = (TypeOfIncomeInput.SelectedItem as ComboBoxItem)?.Content?.ToString() == "By Client";

        IncomeRecord rec;
        if (isClient)
        {
            if (!double.TryParse(ForeignAmtInput.Text.Trim(), NumberStyles.Any, CultureInfo.InvariantCulture, out var fa) || fa <= 0 ||
                !double.TryParse(RateInput.Text.Trim(), NumberStyles.Any, CultureInfo.InvariantCulture, out var rt) || rt <= 0)
            {
                MessageBox.Show("Please enter valid Foreign Amount and Rate.", "Validation", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            rec = new IncomeRecord
            {
                Id = _editingId ?? string.Empty,
                Date = date,
                Itype = "By Client",
                Cat = ClientCatInput.SelectedItem as string ?? FinanceConstants.ClientIncomeCats[0],
                Client = (ClientCoInput.Text ?? string.Empty).Trim(),
                Country = (ClientCountryInput.Text ?? string.Empty).Trim(),
                CandCount = (CandCountInput.Text ?? string.Empty).Trim(),
                Cur = CurrencyInput.SelectedValue as string ?? "USD",
                Famt = fa,
                Rate = rt,
                Amt = Math.Round(fa * rt, 2),
                Note = (NoteInput.Text ?? string.Empty).Trim()
            };
        }
        else
        {
            if (!double.TryParse(CandAmtInput.Text.Trim(), NumberStyles.Any, CultureInfo.InvariantCulture, out var a) || a <= 0)
            {
                MessageBox.Show("Please enter a valid Amount (₹).", "Validation", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            string src = (SourceInput.SelectedItem as ComboBoxItem)?.Content?.ToString() ?? "Direct";
            rec = new IncomeRecord
            {
                Id = _editingId ?? string.Empty,
                Date = date,
                Itype = "By Candidate",
                Cat = CandCatInput.SelectedItem as string ?? FinanceConstants.CandidateIncomeCats[0],
                Client = (CandClientInput.Text ?? string.Empty).Trim(),
                Country = (CandCountryInput.Text ?? string.Empty).Trim(),
                Cand = (CandNameInput.Text ?? string.Empty).Trim(),
                Src = src,
                Sub = src == "Subagent" ? (SubagentInput.Text ?? string.Empty).Trim() : string.Empty,
                Recr = src == "Direct" ? (RecruiterInput.Text ?? string.Empty).Trim() : string.Empty,
                Bd = (BdInput.Text ?? string.Empty).Trim(),
                Amt = a,
                Note = (NoteInput.Text ?? string.Empty).Trim()
            };
        }

        try
        {
            if (_editingId != null)
                await _state.Firebase.UpdateIncomeAsync(rec);
            else
                await _state.Firebase.AddIncomeAsync(rec);
            ResetForm();
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Failed to save income: {ex.Message}", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void EditIncome_Click(object sender, RoutedEventArgs e)
    {
        if (_state == null) return;
        if (sender is Button btn && btn.Tag is string id)
        {
            var rec = _state.Firebase.Income.FirstOrDefault(x => x.Id == id);
            if (rec == null) return;

            var win = new EditRecordWindow(_state, rec) { Owner = Window.GetWindow(this) };
            win.ShowDialog();
        }
    }

    private void CancelEdit_Click(object sender, RoutedEventArgs e) => ResetForm();

    private void ResetForm()
    {
        _editingId = null;
        ClientCoInput.Text = string.Empty;
        ClientCountryInput.Text = string.Empty;
        CandCountInput.Text = string.Empty;
        ForeignAmtInput.Text = string.Empty;
        InrAmtDisplay.Text = string.Empty;
        CandClientInput.Text = string.Empty;
        CandCountryInput.Text = string.Empty;
        CandNameInput.Text = string.Empty;
        SubagentInput.Text = string.Empty;
        RecruiterInput.Text = string.Empty;
        BdInput.Text = string.Empty;
        CandAmtInput.Text = string.Empty;
        NoteInput.Text = string.Empty;
        SubmitBtn.Content = "+ Add";
        CancelEditBtn.Visibility = Visibility.Collapsed;
    }

    private async void DeleteIncome_Click(object sender, RoutedEventArgs e)
    {
        if (_state == null) return;
        if (sender is Button btn && btn.Tag is string id)
        {
            if (MessageBox.Show("Are you sure you want to delete this income entry?", "Confirm Delete",
                    MessageBoxButton.YesNo, MessageBoxImage.Warning) == MessageBoxResult.Yes)
            {
                await _state.Firebase.DeleteIncomeAsync(id);
            }
        }
    }

    private void ViewTab_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button btn && btn.Tag is string tab)
        {
            _activeViewTab = tab;
            Refresh();
        }
    }

    private void UpdateTabButtonsStyle()
    {
        var activeBg = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#1d4ed8"));
        var inactiveBg = (Brush)Application.Current.Resources["SoftBrush"];
        var activeFg = Brushes.White;
        var inactiveFg = (Brush)Application.Current.Resources["MutedBrush"];

        void StyleBtn(Button b, bool active)
        {
            b.Background = active ? activeBg : inactiveBg;
            b.Foreground = active ? activeFg : inactiveFg;
            b.BorderThickness = new Thickness(0);
        }

        StyleBtn(TabAllBtn, _activeViewTab == "all");
        StyleBtn(TabClientBtn, _activeViewTab == "client");
        StyleBtn(TabCandidateBtn, _activeViewTab == "candidate");
    }

    private void DownloadTemplate_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new SaveFileDialog
        {
            FileName = "Income-Upload-Format.xlsx",
            Filter = "Excel Workbook (*.xlsx)|*.xlsx"
        };
        if (dlg.ShowDialog() == true)
            ExcelService.SaveIncomeTemplate(dlg.FileName);
    }

    private void UploadExcel_Click(object sender, RoutedEventArgs e)
    {
        if (_state == null) return;
        var dlg = new OpenFileDialog { Filter = "Excel or CSV (*.xlsx;*.csv)|*.xlsx;*.csv" };
        if (dlg.ShowDialog() != true) return;

        try
        {
            var (items, msg) = ExcelService.ParseIncomeFile(dlg.FileName, _state.Firebase.Rates);
            _pendingUpload = items;
            UploadMsgText.Text = msg.Replace("added.", "ready to upload.");

            if (items.Count > 0)
            {
                var fileName = System.IO.Path.GetFileName(dlg.FileName);
                UploadPreviewTitle.Text = $"{fileName} — {items.Count} row(s) | Total: {Formatters.Fmt(items.Sum(x => x.Amt))}";
                UploadPreviewGrid.ItemsSource = items;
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
            await _state.Firebase.AddIncomeBatchAsync(toUpload);
            UploadMsgText.Text = $"{toUpload.Count} income row(s) uploaded to live database.";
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
