using System.Globalization;
using TctFinance.Models;

namespace TctFinance.Utils;

public static class Formatters
{
    private static readonly CultureInfo InCulture = new("en-IN");

    public static string Fmt(double n)
    {
        if (double.IsNaN(n) || double.IsInfinity(n)) return "₹0";
        long rounded = (long)Math.Round(n, MidpointRounding.AwayFromZero);
        string prefix = rounded < 0 ? "-₹" : "₹";
        return prefix + Math.Abs(rounded).ToString("N0", InCulture);
    }

    public static string Dfmt(string? d)
    {
        if (string.IsNullOrWhiteSpace(d)) return "-";
        var p = d.Split('-');
        if (p.Length < 3) return d;
        return $"{p[2]}-{p[1]}-{p[0]}";
    }

    public static string Today() => DateTime.Now.ToString("yyyy-MM-dd");

    public static List<(string Label, double Value)> CalcIncomeCategories(IEnumerable<IncomeRecord> incomeList)
    {
        var list = incomeList.ToList();
        var result = new List<(string Label, double Value)>();
        foreach (var c in FinanceConstants.ClientIncomeCats)
        {
            double val = list.Where(x => x.Itype == "By Client" && x.Cat == c).Sum(x => x.Amt);
            result.Add(($"Client: {c}", val));
        }
        foreach (var c in FinanceConstants.CandidateIncomeCats)
        {
            double val = list.Where(x => x.Itype != "By Client" && x.Cat == c).Sum(x => x.Amt);
            result.Add(($"Candidate: {c}", val));
        }
        return result;
    }
}
