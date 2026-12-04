using Google.Cloud.Firestore;

namespace TctFinance.Models;

public sealed record FilterOption(string Key, string Label)
{
    public override string ToString() => Label;
}

[FirestoreData]
public sealed class AppUser
{
    [FirestoreDocumentId]
    public string Id { get; set; } = string.Empty;

    [FirestoreProperty("name")]
    public string Name { get; set; } = string.Empty;

    [FirestoreProperty("email")]
    public string Email { get; set; } = string.Empty;

    [FirestoreProperty("password")]
    public string Password { get; set; } = string.Empty;

    [FirestoreProperty("role")]
    public string Role { get; set; } = string.Empty;

    [FirestoreProperty("title")]
    public string Title { get; set; } = string.Empty;

    [FirestoreProperty("badge")]
    public string Badge { get; set; } = string.Empty;

    public bool IsAdmin => string.Equals(Role, "ADMIN", StringComparison.OrdinalIgnoreCase);
}

[FirestoreData]
public sealed class ExpenseRecord
{
    [FirestoreDocumentId]
    public string Id { get; set; } = string.Empty;

    [FirestoreProperty("date")]
    public string Date { get; set; } = string.Empty;

    [FirestoreProperty("branch")]
    public string Branch { get; set; } = string.Empty;

    [FirestoreProperty("group")]
    public string Group { get; set; } = string.Empty;

    [FirestoreProperty("type")]
    public string Type { get; set; } = string.Empty;

    [FirestoreProperty("who")]
    public string Who { get; set; } = string.Empty;

    [FirestoreProperty("role")]
    public string Role { get; set; } = string.Empty;

    [FirestoreProperty("amt")]
    public double Amt { get; set; }

    [FirestoreProperty("note")]
    public string Note { get; set; } = string.Empty;

    [FirestoreProperty("createdAt")]
    public Timestamp? CreatedAt { get; set; }
}

[FirestoreData]
public sealed class IncomeRecord
{
    [FirestoreDocumentId]
    public string Id { get; set; } = string.Empty;

    [FirestoreProperty("date")]
    public string Date { get; set; } = string.Empty;

    [FirestoreProperty("itype")]
    public string Itype { get; set; } = "By Client";

    [FirestoreProperty("cat")]
    public string Cat { get; set; } = string.Empty;

    [FirestoreProperty("client")]
    public string Client { get; set; } = string.Empty;

    [FirestoreProperty("country")]
    public string Country { get; set; } = string.Empty;

    [FirestoreProperty("candCount")]
    public string CandCount { get; set; } = string.Empty;

    [FirestoreProperty("cur")]
    public string Cur { get; set; } = string.Empty;

    [FirestoreProperty("famt")]
    public double? Famt { get; set; }

    [FirestoreProperty("rate")]
    public double? Rate { get; set; }

    [FirestoreProperty("amt")]
    public double Amt { get; set; }

    [FirestoreProperty("cand")]
    public string Cand { get; set; } = string.Empty;

    [FirestoreProperty("src")]
    public string Src { get; set; } = string.Empty;

    [FirestoreProperty("sub")]
    public string Sub { get; set; } = string.Empty;

    [FirestoreProperty("recr")]
    public string Recr { get; set; } = string.Empty;

    [FirestoreProperty("bd")]
    public string Bd { get; set; } = string.Empty;

    [FirestoreProperty("branch")]
    public string Branch { get; set; } = string.Empty;

    [FirestoreProperty("note")]
    public string Note { get; set; } = string.Empty;

    [FirestoreProperty("createdAt")]
    public Timestamp? CreatedAt { get; set; }
}

[FirestoreData]
public sealed class InvestmentRecord
{
    [FirestoreDocumentId]
    public string Id { get; set; } = string.Empty;

    [FirestoreProperty("date")]
    public string Date { get; set; } = string.Empty;

    [FirestoreProperty("branch")]
    public string Branch { get; set; } = string.Empty;

    [FirestoreProperty("type")]
    public string Type { get; set; } = string.Empty;

    [FirestoreProperty("note")]
    public string Note { get; set; } = string.Empty;

    [FirestoreProperty("amt")]
    public double Amt { get; set; }

    [FirestoreProperty("createdAt")]
    public Timestamp? CreatedAt { get; set; }
}

[FirestoreData]
public sealed class FinanceSettings
{
    [FirestoreProperty("branches")]
    public List<string> Branches { get; set; } = new();

    [FirestoreProperty("rates")]
    public Dictionary<string, double> Rates { get; set; } = new();

    [FirestoreProperty("rdate")]
    public string Rdate { get; set; } = string.Empty;
}

public static class FinanceConstants
{
    public static readonly string[] DefaultBranches =
    {
        "Bangalore", "Chennai", "Kolkata", "Mumbai", "Saudi", "Dubai", "Trichy"
    };

    public static readonly Dictionary<string, double> DefaultRates = new()
    {
        ["USD"] = 95,
        ["AED"] = 25.87,
        ["SAR"] = 25.33,
        ["QAR"] = 26.1,
        ["OMR"] = 247.07,
        ["BHD"] = 252.66,
        ["KWD"] = 309.5,
        ["INR"] = 1
    };

    public static readonly string[] Currencies = { "USD", "AED", "SAR", "QAR", "OMR", "BHD", "KWD", "INR" };

    public static readonly (string Code, string Label)[] CurrencyOptions =
    {
        ("USD", "USD - US Dollar"),
        ("AED", "AED - Dirham (DHMS)"),
        ("SAR", "SAR - Saudi Riyal"),
        ("QAR", "QAR - Qatari Riyal"),
        ("OMR", "OMR - Omani Rial"),
        ("BHD", "BHD - Bahraini Dinar"),
        ("KWD", "KWD - Kuwaiti Dinar"),
        ("INR", "INR - Indian Rupee")
    };

    public static readonly string[] ClientIncomeCats =
    {
        "Nominated Candidate",
        "TCT Candidate",
        "Ticket Reimbursement",
        "Others"
    };

    public static readonly string[] CandidateIncomeCats =
    {
        "Sourcing & Processing Fees",
        "Processing Fees",
        "Others"
    };

    public static readonly string[] InvestmentTypes =
    {
        "Office setup",
        "Furniture",
        "Computers & equipment",
        "Security deposit",
        "Licence / registration",
        "Working capital",
        "Other"
    };

    public static readonly Dictionary<string, string[]> ExpenseTypes = new()
    {
        ["Employee"] = new[] { "Salary", "OT", "Incentives", "BD Incentive", "Recruiter Incentive", "Admin Incentive", "Travel Allowance", "Bonus", "Others" },
        ["Utility"] = new[] { "Rent", "EB", "Phone bill", "Mobile bill", "Tea", "Tax", "Others" },
        ["Interview Trip"] = new[] { "Hotel", "Flight", "Cab", "Venue", "Trade test", "Food", "Commission", "Other" },
        ["Business Trip"] = new[] { "Flight", "Cab", "Hotel", "Food", "Other" },
        ["Candidate"] = new[] { "Mofa", "Ticket", "Trade Test", "Emigration", "Others" }
    };

    public static readonly string[] MonthNames =
    {
        "January", "February", "March", "April", "May", "June",
        "July", "August", "September", "October", "November", "December"
    };

    public static readonly AppUser[] Users =
    {
        new()
        {
            Id = "admin",
            Name = "Administrator",
            Email = "admin@tct.com",
            Password = "admin123",
            Role = "ADMIN",
            Title = "Super Administrator",
            Badge = "Admin Access"
        },
        new()
        {
            Id = "finance",
            Name = "Finance Person",
            Email = "finance@tct.com",
            Password = "finance123",
            Role = "FINANCE",
            Title = "Finance Operations",
            Badge = "Finance Person"
        }
    };
}
