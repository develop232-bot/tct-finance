using System.IO;
using System.Windows;
using Google.Cloud.Firestore;
using TctFinance.Models;
using TctFinance.Utils;

namespace TctFinance.Services;

public sealed class FirebaseService
{
    private const string ProjectId = "asi-finance";
    private const string ExpensesCollection = "tct_expenses";
    private const string IncomeCollection = "tct_income";
    private const string InvestmentsCollection = "tct_investments";
    private const string UsersCollection = "tct_users";
    private const string SettingsCollection = "tct_settings";
    private const string ConfigDocId = "config";

    private FirestoreDb? _db;
    private readonly List<FirestoreChangeListener> _listeners = new();

    public bool IsConnected { get; private set; }
    public string StatusText { get; private set; } = "Connecting to live database...";
    public string? LastError { get; private set; }

    public List<AppUser> Users { get; private set; } = new();
    public List<ExpenseRecord> Expenses { get; private set; } = new();
    public List<IncomeRecord> Income { get; private set; } = new();
    public List<InvestmentRecord> Investments { get; private set; } = new();
    public List<string> Branches { get; private set; } = new(FinanceConstants.DefaultBranches);
    public Dictionary<string, double> Rates { get; private set; } = new(FinanceConstants.DefaultRates);
    public string Rdate { get; private set; } = Formatters.Today();

    public event Action? DataChanged;
    public event Action? StatusChanged;

    public async Task InitializeAsync()
    {
        try
        {
            var keyPath = FindKeyFile();
            if (keyPath == null)
            {
                IsConnected = false;
                StatusText = "Database key not found";
                LastError = "Could not locate database key in application directory.";
                NotifyStatus();
                return;
            }

            Environment.SetEnvironmentVariable("GOOGLE_APPLICATION_CREDENTIALS", keyPath);
            _db = await FirestoreDb.CreateAsync(ProjectId);

            await EnsureConfigExistsAsync();
            await EnsureUsersExistAsync();
            StartListeners();

            IsConnected = true;
            StatusText = "Live database connected";
            LastError = null;
            NotifyStatus();
        }
        catch (Exception ex)
        {
            IsConnected = false;
            StatusText = "Database connection error";
            LastError = ex.Message;
            NotifyStatus();
        }
    }

    private static string? FindKeyFile()
    {
        var candidates = new[]
        {
            Path.Combine(AppContext.BaseDirectory, "firebase-key.json"),
            Path.Combine(Directory.GetCurrentDirectory(), "firebase-key.json")
        };
        return candidates.FirstOrDefault(File.Exists);
    }

    private async Task EnsureConfigExistsAsync()
    {
        if (_db == null) return;
        var docRef = _db.Collection(SettingsCollection).Document(ConfigDocId);
        var snap = await docRef.GetSnapshotAsync();
        if (!snap.Exists)
        {
            var initial = new FinanceSettings
            {
                Branches = new List<string>(FinanceConstants.DefaultBranches),
                Rates = new Dictionary<string, double>(FinanceConstants.DefaultRates),
                Rdate = Formatters.Today()
            };
            await docRef.SetAsync(initial);
        }
    }

    private async Task EnsureUsersExistAsync()
    {
        if (_db == null) return;
        var col = _db.Collection(UsersCollection);
        var snap = await col.Limit(1).GetSnapshotAsync();
        if (snap.Count == 0)
        {
            foreach (var u in FinanceConstants.Users)
                await col.Document(u.Id).SetAsync(u);
        }
    }

    private void StartListeners()
    {
        if (_db == null) return;

        _listeners.Add(_db.Collection(UsersCollection).Listen(snapshot =>
        {
            var list = snapshot.Documents
                .Select(d => d.ConvertTo<AppUser>())
                .ToList();
            RunOnUi(() =>
            {
                Users = list;
                DataChanged?.Invoke();
            });
        }));

        _listeners.Add(_db.Collection(ExpensesCollection).Listen(snapshot =>
        {
            var list = snapshot.Documents
                .Select(d => d.ConvertTo<ExpenseRecord>())
                .OrderByDescending(x => x.Date)
                .ToList();
            RunOnUi(() =>
            {
                Expenses = list;
                DataChanged?.Invoke();
            });
        }));

        _listeners.Add(_db.Collection(IncomeCollection).Listen(snapshot =>
        {
            var list = snapshot.Documents
                .Select(d => d.ConvertTo<IncomeRecord>())
                .OrderByDescending(x => x.Date)
                .ToList();
            RunOnUi(() =>
            {
                Income = list;
                DataChanged?.Invoke();
            });
        }));

        _listeners.Add(_db.Collection(InvestmentsCollection).Listen(snapshot =>
        {
            var list = snapshot.Documents
                .Select(d => d.ConvertTo<InvestmentRecord>())
                .OrderByDescending(x => x.Date)
                .ToList();
            RunOnUi(() =>
            {
                Investments = list;
                DataChanged?.Invoke();
            });
        }));

        _listeners.Add(_db.Collection(SettingsCollection).Document(ConfigDocId).Listen(snapshot =>
        {
            if (!snapshot.Exists) return;
            var cfg = snapshot.ConvertTo<FinanceSettings>();
            RunOnUi(() =>
            {
                if (cfg.Branches != null && cfg.Branches.Count > 0)
                    Branches = cfg.Branches;
                if (cfg.Rates != null && cfg.Rates.Count > 0)
                    Rates = cfg.Rates;
                if (!string.IsNullOrWhiteSpace(cfg.Rdate))
                    Rdate = cfg.Rdate;
                DataChanged?.Invoke();
            });
        }));
    }

    public async Task AddExpenseAsync(ExpenseRecord record)
    {
        if (_db == null) throw new InvalidOperationException("Firestore is not connected.");
        record.CreatedAt = Timestamp.GetCurrentTimestamp();
        await _db.Collection(ExpensesCollection).AddAsync(record);
    }

    public async Task UpdateExpenseAsync(ExpenseRecord record)
    {
        if (_db == null || string.IsNullOrWhiteSpace(record.Id))
            throw new InvalidOperationException("Invalid expense record.");
        await _db.Collection(ExpensesCollection).Document(record.Id).SetAsync(record, SetOptions.MergeAll);
    }

    public async Task AddExpensesBatchAsync(IEnumerable<ExpenseRecord> records)
    {
        if (_db == null) throw new InvalidOperationException("Firestore is not connected.");
        var batch = _db.StartBatch();
        int count = 0;
        foreach (var r in records)
        {
            r.CreatedAt = Timestamp.GetCurrentTimestamp();
            var doc = _db.Collection(ExpensesCollection).Document();
            batch.Set(doc, r);
            count++;
            if (count % 400 == 0)
            {
                await batch.CommitAsync();
                batch = _db.StartBatch();
            }
        }
        if (count % 400 != 0)
            await batch.CommitAsync();
    }

    public async Task DeleteExpenseAsync(string id)
    {
        if (_db == null || string.IsNullOrWhiteSpace(id)) return;
        await _db.Collection(ExpensesCollection).Document(id).DeleteAsync();
    }

    public async Task AddIncomeAsync(IncomeRecord record)
    {
        if (_db == null) throw new InvalidOperationException("Firestore is not connected.");
        record.CreatedAt = Timestamp.GetCurrentTimestamp();
        await _db.Collection(IncomeCollection).AddAsync(record);
    }

    public async Task UpdateIncomeAsync(IncomeRecord record)
    {
        if (_db == null || string.IsNullOrWhiteSpace(record.Id))
            throw new InvalidOperationException("Invalid income record.");
        await _db.Collection(IncomeCollection).Document(record.Id).SetAsync(record, SetOptions.MergeAll);
    }

    public async Task AddIncomeBatchAsync(IEnumerable<IncomeRecord> records)
    {
        if (_db == null) throw new InvalidOperationException("Firestore is not connected.");
        var batch = _db.StartBatch();
        int count = 0;
        foreach (var r in records)
        {
            r.CreatedAt = Timestamp.GetCurrentTimestamp();
            var doc = _db.Collection(IncomeCollection).Document();
            batch.Set(doc, r);
            count++;
            if (count % 400 == 0)
            {
                await batch.CommitAsync();
                batch = _db.StartBatch();
            }
        }
        if (count % 400 != 0)
            await batch.CommitAsync();
    }

    public async Task DeleteIncomeAsync(string id)
    {
        if (_db == null || string.IsNullOrWhiteSpace(id)) return;
        await _db.Collection(IncomeCollection).Document(id).DeleteAsync();
    }

    public async Task AddInvestmentAsync(InvestmentRecord record)
    {
        if (_db == null) throw new InvalidOperationException("Firestore is not connected.");
        record.CreatedAt = Timestamp.GetCurrentTimestamp();
        await _db.Collection(InvestmentsCollection).AddAsync(record);
    }

    public async Task UpdateInvestmentAsync(InvestmentRecord record)
    {
        if (_db == null || string.IsNullOrWhiteSpace(record.Id))
            throw new InvalidOperationException("Invalid investment record.");
        await _db.Collection(InvestmentsCollection).Document(record.Id).SetAsync(record, SetOptions.MergeAll);
    }

    public async Task AddInvestmentsBatchAsync(IEnumerable<InvestmentRecord> records)
    {
        if (_db == null) throw new InvalidOperationException("Firestore is not connected.");
        var batch = _db.StartBatch();
        int count = 0;
        foreach (var r in records)
        {
            r.CreatedAt = Timestamp.GetCurrentTimestamp();
            var doc = _db.Collection(InvestmentsCollection).Document();
            batch.Set(doc, r);
            count++;
            if (count % 400 == 0)
            {
                await batch.CommitAsync();
                batch = _db.StartBatch();
            }
        }
        if (count % 400 != 0)
            await batch.CommitAsync();
    }

    public async Task DeleteInvestmentAsync(string id)
    {
        if (_db == null || string.IsNullOrWhiteSpace(id)) return;
        await _db.Collection(InvestmentsCollection).Document(id).DeleteAsync();
    }

    public async Task<(bool Success, string Message)> AddBranchAsync(string name)
    {
        var trimmed = (name ?? string.Empty).Trim();
        if (string.IsNullOrEmpty(trimmed))
            return (false, "Branch name cannot be empty.");
        if (Branches.Any(b => string.Equals(b, trimmed, StringComparison.OrdinalIgnoreCase)))
            return (false, $"Branch \"{trimmed}\" already exists.");
        if (_db == null)
            return (false, "Firestore is not connected.");

        var updated = new List<string>(Branches) { trimmed };
        await _db.Collection(SettingsCollection).Document(ConfigDocId)
            .UpdateAsync("branches", updated);
        return (true, $"Branch \"{trimmed}\" created successfully!");
    }

    public async Task<(bool Success, string Message)> DeleteBranchAsync(string name)
    {
        if (Branches.Count <= 1)
            return (false, "Cannot delete the only remaining branch.");
        if (_db == null)
            return (false, "Firestore is not connected.");

        var updated = Branches.Where(b => b != name).ToList();
        await _db.Collection(SettingsCollection).Document(ConfigDocId)
            .UpdateAsync("branches", updated);
        return (true, "Branch removed.");
    }

    public async Task UpdateRateAsync(string currency, double rate)
    {
        if (_db == null || rate <= 0) return;
        var updatedRates = new Dictionary<string, double>(Rates)
        {
            [currency] = rate
        };
        var rdate = Formatters.Today();
        await _db.Collection(SettingsCollection).Document(ConfigDocId).UpdateAsync(new Dictionary<string, object>
        {
            ["rates"] = updatedRates,
            ["rdate"] = rdate
        });
    }

    public async Task StopAsync()
    {
        foreach (var listener in _listeners)
        {
            try
            {
                await listener.StopAsync();
            }
            catch
            {
                // Ignore shutdown errors
            }
        }
        _listeners.Clear();
    }

    private static void RunOnUi(Action action)
    {
        var dispatcher = Application.Current?.Dispatcher;
        if (dispatcher == null || dispatcher.CheckAccess())
            action();
        else
            dispatcher.Invoke(action);
    }

    private void NotifyStatus() => RunOnUi(() => StatusChanged?.Invoke());
}
