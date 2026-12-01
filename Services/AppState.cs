using System.IO;
using System.Text.Json;
using TctFinance.Models;
using TctFinance.Utils;

namespace TctFinance.Services;

public sealed class AppState
{
    private static readonly string SessionPath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "TctFinance",
        "session.json");

    public FirebaseService Firebase { get; } = new();

    public AppUser? CurrentUser { get; private set; }
    public string ActiveTab { get; private set; } = "Overview";
    public string SelectedBranch { get; private set; } = "All";
    public string SelectedYear { get; private set; } = DateTime.Now.Year.ToString();
    public string SelectedMonth { get; private set; } = "All";

    public event Action? StateChanged;

    public bool IsAdmin => CurrentUser?.IsAdmin ?? false;

    public AppState()
    {
        LoadCachedSession();
    }

    public async Task InitializeAsync()
    {
        Firebase.DataChanged += () => StateChanged?.Invoke();
        Firebase.StatusChanged += () => StateChanged?.Invoke();
        await Firebase.InitializeAsync();
    }

    public (bool Success, string Message) Login(string emailOrUsername, string password)
    {
        var trimmed = (emailOrUsername ?? string.Empty).Trim().ToLowerInvariant();
        var cleanPass = (password ?? string.Empty).Trim();

        var pool = Firebase.Users.Count > 0 ? Firebase.Users : FinanceConstants.Users.ToList();
        var user = pool.FirstOrDefault(u =>
            (u.Email.Equals(trimmed, StringComparison.OrdinalIgnoreCase) ||
             u.Id.Equals(trimmed, StringComparison.OrdinalIgnoreCase)) &&
            u.Password == cleanPass);

        if (user != null)
        {
            CurrentUser = user;
            SaveCachedSession(user);
            StateChanged?.Invoke();
            return (true, string.Empty);
        }

        return (false, "Invalid email/username or password.");
    }

    public void QuickLogin(string roleOrId)
    {
        CurrentUser = FinanceConstants.Users.FirstOrDefault(u =>
            u.Id.Equals(roleOrId, StringComparison.OrdinalIgnoreCase) ||
            u.Role.Equals(roleOrId, StringComparison.OrdinalIgnoreCase)) ?? FinanceConstants.Users[0];
        SaveCachedSession(CurrentUser);
        StateChanged?.Invoke();
    }

    public void Logout()
    {
        CurrentUser = null;
        ActiveTab = "Overview";
        ClearCachedSession();
        StateChanged?.Invoke();
    }

    private void LoadCachedSession()
    {
        try
        {
            if (File.Exists(SessionPath))
            {
                var json = File.ReadAllText(SessionPath);
                var cached = JsonSerializer.Deserialize<AppUser>(json);
                if (cached != null && !string.IsNullOrWhiteSpace(cached.Email))
                    CurrentUser = cached;
            }
        }
        catch { }
    }

    private static void SaveCachedSession(AppUser user)
    {
        try
        {
            var dir = Path.GetDirectoryName(SessionPath)!;
            Directory.CreateDirectory(dir);
            var safeUser = new AppUser
            {
                Id = user.Id,
                Name = user.Name,
                Email = user.Email,
                Role = user.Role,
                Title = user.Title,
                Badge = user.Badge
            };
            File.WriteAllText(SessionPath, JsonSerializer.Serialize(safeUser));
        }
        catch { }
    }

    private static void ClearCachedSession()
    {
        try
        {
            if (File.Exists(SessionPath))
                File.Delete(SessionPath);
        }
        catch { }
    }

    public void SetActiveTab(string tab)
    {
        ActiveTab = tab;
        StateChanged?.Invoke();
    }

    public void SetFilters(string? branch = null, string? year = null, string? month = null)
    {
        if (branch != null) SelectedBranch = branch;
        if (year != null)
        {
            SelectedYear = year;
            if (SelectedMonth != "All" && SelectedMonth.Length >= 7)
                SelectedMonth = year + SelectedMonth[4..];
        }
        if (month != null) SelectedMonth = month;
        StateChanged?.Invoke();
    }

    public List<string> AvailableYears
    {
        get
        {
            var set = new SortedSet<string>
            {
                SelectedYear,
                DateTime.Now.Year.ToString()
            };
            foreach (var x in Firebase.Expenses)
                if (x.Date.Length >= 4) set.Add(x.Date[..4]);
            foreach (var x in Firebase.Income)
                if (x.Date.Length >= 4) set.Add(x.Date[..4]);
            foreach (var x in Firebase.Investments)
                if (x.Date.Length >= 4) set.Add(x.Date[..4]);
            return set.ToList();
        }
    }

    public List<ExpenseRecord> FilteredExpenses => Firebase.Expenses
        .Where(x => x.Date.StartsWith(SelectedYear, StringComparison.Ordinal)
                    && (SelectedBranch == "All" || x.Branch == SelectedBranch)
                    && (SelectedMonth == "All" || x.Date.StartsWith(SelectedMonth, StringComparison.Ordinal)))
        .OrderByDescending(x => x.Date)
        .ToList();

    public List<IncomeRecord> FilteredIncome => Firebase.Income
        .Where(x => x.Date.StartsWith(SelectedYear, StringComparison.Ordinal)
                    && (SelectedMonth == "All" || x.Date.StartsWith(SelectedMonth, StringComparison.Ordinal)))
        .OrderByDescending(x => x.Date)
        .ToList();

    public List<InvestmentRecord> FilteredInvestments => Firebase.Investments
        .Where(x => x.Date.StartsWith(SelectedYear, StringComparison.Ordinal)
                    && (SelectedBranch == "All" || x.Branch == SelectedBranch)
                    && (SelectedMonth == "All" || x.Date.StartsWith(SelectedMonth, StringComparison.Ordinal)))
        .OrderByDescending(x => x.Date)
        .ToList();

    public string GetContextString(string? from = null, string? to = null, bool forceAllBranches = false)
    {
        bool isAll = forceAllBranches || ActiveTab == "Income" || SelectedBranch == "All";
        string b = isAll ? "All Branches" : SelectedBranch;

        if (ActiveTab == "Reports" && (!string.IsNullOrEmpty(from) || !string.IsNullOrEmpty(to)))
        {
            var f = Formatters.Dfmt(string.IsNullOrEmpty(from) ? $"{SelectedYear}-01-01" : from);
            var t = Formatters.Dfmt(string.IsNullOrEmpty(to) ? $"{SelectedYear}-12-31" : to);
            return $"{b} - {f} to {t}";
        }

        string m = "All Months";
        if (SelectedMonth != "All" && SelectedMonth.Length >= 7 &&
            int.TryParse(SelectedMonth.AsSpan(5, 2), out int mo) && mo is >= 1 and <= 12)
        {
            m = FinanceConstants.MonthNames[mo - 1];
        }
        return $"{b} - {m}";
    }
}
