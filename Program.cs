using System;
using System.Linq;
using System.Threading.Tasks;
using TctFinance.Models;
using TctFinance.Services;
using Velopack;

namespace TctFinance;

public static class Program
{
    [STAThread]
    public static void Main(string[] args)
    {
        if (args.Contains("--verify-db"))
        {
            VerifyFirebaseAsync().GetAwaiter().GetResult();
            return;
        }

        try
        {
            VelopackApp.Build()
                .SetAutoApplyOnStartup(true)
                .Run();
        }
        catch
        {
            // Fallback gracefully in development / portable mode
        }

        var app = new App();
        app.InitializeComponent();
        app.Run();
    }

    private static async Task VerifyFirebaseAsync()
    {
        var fb = new FirebaseService();
        await fb.InitializeAsync();
        Console.WriteLine($"Connected: {fb.IsConnected} | {fb.StatusText}");
        if (!fb.IsConnected)
        {
            Console.WriteLine($"Error: {fb.LastError}");
            Environment.Exit(1);
        }

        Console.WriteLine($"Users in Firestore: {fb.Users.Count} | Branches: {fb.Branches.Count}");

        var exp = new ExpenseRecord
        {
            Date = "2026-12-01",
            Branch = fb.Branches.FirstOrDefault() ?? "Bangalore",
            Group = "Utility",
            Type = "Tea",
            Amt = 1,
            Note = "__verify_db__"
        };
        await fb.AddExpenseAsync(exp);
        await Task.Delay(1500);

        var addedExp = fb.Expenses.FirstOrDefault(x => x.Note == "__verify_db__");
        Console.WriteLine($"Expense real-time sync OK: {addedExp != null}");
        if (addedExp != null)
            await fb.DeleteExpenseAsync(addedExp.Id);

        var inc = new IncomeRecord
        {
            Date = "2026-12-01",
            Itype = "By Client",
            Cat = "Nominated Candidate",
            Client = "__verify_db__",
            Country = "UAE",
            Cur = "USD",
            Famt = 1,
            Rate = 95,
            Amt = 95
        };
        await fb.AddIncomeAsync(inc);
        await Task.Delay(1500);

        var addedInc = fb.Income.FirstOrDefault(x => x.Client == "__verify_db__");
        Console.WriteLine($"Income real-time sync OK: {addedInc != null}");
        if (addedInc != null)
            await fb.DeleteIncomeAsync(addedInc.Id);

        var inv = new InvestmentRecord
        {
            Date = "2026-12-01",
            Branch = fb.Branches.FirstOrDefault() ?? "Bangalore",
            Type = "Other",
            Note = "__verify_db__",
            Amt = 1
        };
        await fb.AddInvestmentAsync(inv);
        await Task.Delay(1500);

        var addedInv = fb.Investments.FirstOrDefault(x => x.Note == "__verify_db__");
        Console.WriteLine($"Investment real-time sync OK: {addedInv != null}");
        if (addedInv != null)
            await fb.DeleteInvestmentAsync(addedInv.Id);

        await fb.StopAsync();
        Console.WriteLine("Verification complete and test records cleaned up.");
    }
}
