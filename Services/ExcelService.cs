using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;
using ClosedXML.Excel;
using TctFinance.Models;
using TctFinance.Utils;

namespace TctFinance.Services;

public static class ExcelService
{
    public static void SaveExpensesTemplate(string filePath, IEnumerable<string> branches)
    {
        using var wb = new XLWorkbook();
        var ws = wb.Worksheets.Add("Expenses");
        string[] headers = { "Date", "Branch", "Category", "Type", "Employee / Candidate", "Designation", "Client", "Candidate count", "Amount", "Note" };
        for (int i = 0; i < headers.Length; i++)
            ws.Cell(1, i + 1).Value = headers[i];
        ws.Row(1).Style.Font.Bold = true;

        var ins = wb.Worksheets.Add("Instructions");
        var rows = new List<(string A, string B)>
        {
            ("How to fill", ""),
            ("Date", "Use YYYY-MM-DD or DD-MM-YYYY"),
            ("Amount", "Numbers only"),
            ("Branch", string.Join(", ", branches))
        };
        foreach (var kv in FinanceConstants.ExpenseTypes)
            rows.Add(($"Category: {kv.Key} | Types", string.Join(", ", kv.Value)));
        rows.Add(("Employee / Candidate", "Employee name or country (Business Trip). Leave blank for Utility / Candidate / Interview Trip"));
        rows.Add(("Designation", "Only for Employee rows"));
        rows.Add(("Client", "Client name for Candidate or Interview Trip rows"));
        rows.Add(("Candidate count", "Only for Candidate rows"));

        for (int r = 0; r < rows.Count; r++)
        {
            ins.Cell(r + 1, 1).Value = rows[r].A;
            ins.Cell(r + 1, 2).Value = rows[r].B;
        }
        ins.Columns().AdjustToContents();
        ws.Columns().AdjustToContents();
        wb.SaveAs(filePath);
    }

    public static void SaveIncomeTemplate(string filePath)
    {
        using var wb = new XLWorkbook();
        var ws = wb.Worksheets.Add("Income");
        string[] headers =
        {
            "Date", "Type of Income", "Category", "Client", "Country", "Candidate Name", "Number of Candidates",
            "Currency", "Foreign Amount", "Rate", "Source", "Subagent name", "Recruiter name", "BD Name", "Amount (INR)", "Note"
        };
        for (int i = 0; i < headers.Length; i++)
            ws.Cell(1, i + 1).Value = headers[i];
        ws.Row(1).Style.Font.Bold = true;

        var ins = wb.Worksheets.Add("Instructions");
        var rows = new (string A, string B)[]
        {
            ("How to fill", ""),
            ("Date", "Use YYYY-MM-DD or DD-MM-YYYY"),
            ("Amount", "Numbers only"),
            ("Type of Income", "By Client or By Candidate"),
            ("Category if By Client", string.Join(", ", FinanceConstants.ClientIncomeCats)),
            ("Category if By Candidate", string.Join(", ", FinanceConstants.CandidateIncomeCats)),
            ("By Client rows", $"Fill Client, Country, Number of Candidates (optional), Currency ({string.Join(", ", FinanceConstants.Currencies)}) and Foreign Amount. Rate is optional: the saved rate is used and INR is calculated."),
            ("By Candidate rows", "Fill Client, Country, Candidate Name, Source (Direct or Subagent), Recruiter name (Direct) or Subagent name (Subagent), BD Name and Amount (INR).")
        };
        for (int r = 0; r < rows.Length; r++)
        {
            ins.Cell(r + 1, 1).Value = rows[r].A;
            ins.Cell(r + 1, 2).Value = rows[r].B;
        }
        ins.Columns().AdjustToContents();
        ws.Columns().AdjustToContents();
        wb.SaveAs(filePath);
    }

    public static void SaveInvestmentTemplate(string filePath, IEnumerable<string> branches)
    {
        using var wb = new XLWorkbook();
        var ws = wb.Worksheets.Add("Investments");
        string[] headers = { "Date", "Branch", "Type", "Description", "Amount" };
        for (int i = 0; i < headers.Length; i++)
            ws.Cell(1, i + 1).Value = headers[i];
        ws.Row(1).Style.Font.Bold = true;

        var ins = wb.Worksheets.Add("Instructions");
        var rows = new (string A, string B)[]
        {
            ("How to fill", ""),
            ("Date", "Use YYYY-MM-DD or DD-MM-YYYY"),
            ("Branch", string.Join(", ", branches)),
            ("Type", string.Join(", ", FinanceConstants.InvestmentTypes)),
            ("Amount", "Numbers only"),
            ("Description", "Capex description or asset details")
        };
        for (int r = 0; r < rows.Length; r++)
        {
            ins.Cell(r + 1, 1).Value = rows[r].A;
            ins.Cell(r + 1, 2).Value = rows[r].B;
        }
        ins.Columns().AdjustToContents();
        ws.Columns().AdjustToContents();
        wb.SaveAs(filePath);
    }

    public static (List<ExpenseRecord> Items, string Message) ParseExpensesFile(string filePath, IReadOnlyList<string> branches)
    {
        var rows = ReadRows(filePath, "Expenses");
        var items = new List<ExpenseRecord>();
        var errors = new List<string>();

        for (int i = 0; i < rows.Count; i++)
        {
            var r = rows[i];
            if (r.Values.All(string.IsNullOrWhiteSpace)) continue;

            var d = ParseDate(GetVal(r, "date"));
            var b = Pick(GetVal(r, "branch"), branches) ?? (branches.Count > 0 ? branches[0] : "Bangalore");
            var g = Pick(GetVal(r, "category", "group"), FinanceConstants.ExpenseTypes.Keys);
            var t = g != null ? Pick(GetVal(r, "type"), FinanceConstants.ExpenseTypes[g]) : null;
            var empCountry = GetVal(r, "employeecandidate", "employeecountry", "employeeclientcountry", "employeename", "name", "country", "employee").Trim();
            var clientVal = GetVal(r, "client", "clientname", "employeeclientcountry", "name").Trim();
            var who = g is "Candidate" or "Interview Trip"
                ? (string.IsNullOrEmpty(clientVal) ? empCountry : clientVal)
                : empCountry;
            var amtOk = TryParseDouble(GetVal(r, "amount"), out var a);

            string err = d == null ? "date"
                : string.IsNullOrEmpty(b) ? "branch"
                : g == null ? "category"
                : t == null ? "type"
                : !amtOk ? "amount"
                : (g != "Utility" && string.IsNullOrEmpty(who)) ? "name"
                : string.Empty;

            if (!string.IsNullOrEmpty(err))
            {
                errors.Add($"Row {i + 2}: check {err}");
                continue;
            }

            items.Add(new ExpenseRecord
            {
                Date = d!,
                Branch = b,
                Group = g!,
                Type = t!,
                Who = g == "Utility" ? string.Empty : who,
                Role = g == "Employee"
                    ? GetVal(r, "designation", "role").Trim()
                    : g == "Candidate"
                        ? GetVal(r, "candidatecount", "candcount", "count", "candidatename", "candidate", "designation", "role").Trim()
                        : string.Empty,
                Amt = a,
                Note = GetVal(r, "note", "notes").Trim()
            });
        }

        string msg = $"{items.Count} expense row(s) added." +
                     (errors.Count > 0 ? $" {errors.Count} skipped: {string.Join("; ", errors.Take(5))}" : "");
        return (items, msg);
    }

    public static (List<IncomeRecord> Items, string Message) ParseIncomeFile(string filePath, IReadOnlyDictionary<string, double> rates)
    {
        var rows = ReadRows(filePath, "Income");
        var items = new List<IncomeRecord>();
        var errors = new List<string>();

        for (int i = 0; i < rows.Count; i++)
        {
            var r = rows[i];
            if (r.Values.All(string.IsNullOrWhiteSpace)) continue;

            var d = ParseDate(GetVal(r, "date"));
            var ty = Pick(GetVal(r, "typeofincome", "incometype"), new[] { "By Client", "By Candidate" });
            string err = string.Empty;

            if (d == null) err = "date";
            else if (ty == null) err = "type of income";
            else if (ty == "By Client")
            {
                var rawCat = GetVal(r, "category");
                var ct = Pick(rawCat, FinanceConstants.ClientIncomeCats);
                if (ct == null)
                {
                    var nkCat = NormalizeKey(rawCat);
                    if (nkCat is "nominatedcandidates" or "nominated") ct = "Nominated Candidate";
                    else if (nkCat is "tct" or "tctcandidates") ct = "TCT Candidate";
                    else if (nkCat is "ticketreimbursements") ct = "Ticket Reimbursement";
                    else if (nkCat is "other") ct = "Others";
                }
                var cc = GetVal(r, "clientconame", "client", "clientname").Trim();
                var co = GetVal(r, "country").Trim();
                var cd = GetVal(r, "candidatename", "candidate").Trim();
                var cno = GetVal(r, "numberofcandidates", "noofcandidates", "candidatescount", "candidatenumber", "candidateno", "candno").Trim();
                var cu = GetVal(r, "currency").Trim().ToUpperInvariant();
                var faOk = TryParseDouble(GetVal(r, "foreignamount", "amountincurrency"), out var fa);
                var rtOk = TryParseDouble(GetVal(r, "rate"), out var rt);
                if (!rtOk || rt <= 0)
                    rt = rates.TryGetValue(cu, out var sr) ? sr : FinanceConstants.DefaultRates.GetValueOrDefault(cu, 1);

                err = ct == null ? "category"
                    : string.IsNullOrEmpty(cc) ? "client"
                    : string.IsNullOrEmpty(co) ? "country"
                    : !FinanceConstants.DefaultRates.ContainsKey(cu) ? "currency"
                    : !faOk ? "foreign amount"
                    : string.Empty;

                if (string.IsNullOrEmpty(err))
                {
                    items.Add(new IncomeRecord
                    {
                        Date = d,
                        Itype = ty,
                        Cat = ct!,
                        Client = cc,
                        Country = co,
                        Cand = cd,
                        CandCount = cno,
                        Cur = cu,
                        Famt = fa,
                        Rate = rt,
                        Amt = Math.Round(fa * rt, 2),
                        Note = GetVal(r, "note", "notes").Trim()
                    });
                }
            }
            else
            {
                var rawCat = GetVal(r, "category");
                var ct2 = Pick(rawCat, FinanceConstants.CandidateIncomeCats);
                if (ct2 == null)
                {
                    var nkCat = NormalizeKey(rawCat);
                    if (nkCat == "sourcingprocessingfee") ct2 = "Sourcing & Processing Fees";
                    else if (nkCat == "processingfee") ct2 = "Processing Fees";
                    else if (nkCat == "other") ct2 = "Others";
                }
                var c = GetVal(r, "client", "clientname", "clientconame").Trim();
                var cd = GetVal(r, "candidatename", "candidate").Trim();
                var co2 = GetVal(r, "country").Trim();
                var sr = Pick(GetVal(r, "source"), new[] { "Direct", "Subagent" });
                var sa = GetVal(r, "subagentname", "subagent").Trim();
                var rc = GetVal(r, "recruitername", "recruiter").Trim();
                var bd = GetVal(r, "bdname", "bd").Trim();
                var aOk = TryParseDouble(GetVal(r, "amountinr", "amount"), out var a);

                err = ct2 == null ? "category"
                    : string.IsNullOrEmpty(c) ? "client"
                    : string.IsNullOrEmpty(cd) ? "candidate name"
                    : sr == null ? "source"
                    : string.IsNullOrEmpty(bd) ? "BD name"
                    : !aOk ? "amount"
                    : (sr == "Subagent" && string.IsNullOrEmpty(sa)) ? "subagent name"
                    : (sr == "Direct" && string.IsNullOrEmpty(rc)) ? "recruiter name"
                    : string.Empty;

                if (string.IsNullOrEmpty(err))
                {
                    items.Add(new IncomeRecord
                    {
                        Date = d,
                        Itype = ty,
                        Cat = ct2!,
                        Client = c,
                        Cand = cd,
                        Country = co2,
                        Src = sr!,
                        Sub = sr == "Subagent" ? sa : string.Empty,
                        Recr = sr == "Direct" ? rc : string.Empty,
                        Bd = bd,
                        Amt = a,
                        Note = GetVal(r, "note", "notes").Trim()
                    });
                }
            }

            if (!string.IsNullOrEmpty(err))
                errors.Add($"Row {i + 2}: check {err}");
        }

        string msg = $"{items.Count} row(s) added." +
                     (errors.Count > 0 ? $" {errors.Count} skipped: {string.Join("; ", errors.Take(5))}{(errors.Count > 5 ? "; ..." : "")}" : "");
        return (items, msg);
    }

    public static (List<InvestmentRecord> Items, string Message) ParseInvestmentsFile(string filePath, IReadOnlyList<string> branches)
    {
        var rows = ReadRows(filePath, "Investments");
        var items = new List<InvestmentRecord>();
        var errors = new List<string>();

        for (int i = 0; i < rows.Count; i++)
        {
            var r = rows[i];
            if (r.Values.All(string.IsNullOrWhiteSpace)) continue;

            var d = ParseDate(GetVal(r, "date"));
            var b = Pick(GetVal(r, "branch"), branches) ?? (branches.Count > 0 ? branches[0] : "Bangalore");
            var t = Pick(GetVal(r, "type", "investmenttype"), FinanceConstants.InvestmentTypes);
            var note = GetVal(r, "description", "note", "notes").Trim();
            var aOk = TryParseDouble(GetVal(r, "amount"), out var a);

            string err = d == null ? "date"
                : string.IsNullOrEmpty(b) ? "branch"
                : t == null ? "type"
                : !aOk ? "amount"
                : string.Empty;

            if (!string.IsNullOrEmpty(err))
            {
                errors.Add($"Row {i + 2}: check {err}");
                continue;
            }

            items.Add(new InvestmentRecord
            {
                Date = d!,
                Branch = b,
                Type = t!,
                Note = note,
                Amt = a
            });
        }

        string msg = $"{items.Count} investment row(s) added." +
                     (errors.Count > 0 ? $" {errors.Count} skipped: {string.Join("; ", errors.Take(5))}" : "");
        return (items, msg);
    }

    public static void ExportFinanceReport(
        string filePath,
        string reportView,
        IReadOnlyList<IncomeRecord> incAll,
        IReadOnlyList<IncomeRecord> incClient,
        IReadOnlyList<IncomeRecord> incCand,
        IReadOnlyList<ExpenseRecord> expList,
        IReadOnlyList<(string Date, double Income, double Expenses, double Pl)> plData,
        IReadOnlyList<InvestmentRecord> invList)
    {
        using var wb = new XLWorkbook();
        bool isIncSelected = reportView == "all" || reportView.StartsWith("inc", StringComparison.Ordinal);

        if (isIncSelected)
        {
            if (reportView is "all" or "inc" or "inc_client")
            {
                var ws = wb.Worksheets.Add("Income - By Client");
                string[] h = { "Date", "Category", "Client Co Name", "Country", "Number of Candidates", "Currency", "Foreign Amount", "Rate", "Amount (INR)", "Note" };
                WriteHeader(ws, h);
                int r = 2;
                foreach (var x in incClient)
                {
                    ws.Cell(r, 1).Value = Formatters.Dfmt(x.Date);
                    ws.Cell(r, 2).Value = x.Cat;
                    ws.Cell(r, 3).Value = x.Client;
                    ws.Cell(r, 4).Value = x.Country;
                    ws.Cell(r, 5).Value = x.CandCount;
                    ws.Cell(r, 6).Value = x.Cur;
                    ws.Cell(r, 7).Value = x.Famt ?? 0;
                    ws.Cell(r, 8).Value = x.Rate ?? 0;
                    ws.Cell(r, 9).Value = x.Amt;
                    ws.Cell(r, 10).Value = x.Note;
                    r++;
                }
                ws.Cell(r, 1).Value = "Total";
                ws.Cell(r, 9).Value = incClient.Sum(x => x.Amt);
                ws.Row(r).Style.Font.Bold = true;
                ws.Columns().AdjustToContents();
            }

            if (reportView is "all" or "inc" or "inc_candidate")
            {
                var ws = wb.Worksheets.Add("Income - By Candidate");
                string[] h = { "Date", "Category", "Client name", "Country", "Candidate Name", "Source", "Subagent", "Recruiter", "BD Name", "Amount (INR)", "Note" };
                WriteHeader(ws, h);
                int r = 2;
                foreach (var x in incCand)
                {
                    ws.Cell(r, 1).Value = Formatters.Dfmt(x.Date);
                    ws.Cell(r, 2).Value = x.Cat;
                    ws.Cell(r, 3).Value = x.Client;
                    ws.Cell(r, 4).Value = x.Country;
                    ws.Cell(r, 5).Value = x.Cand;
                    ws.Cell(r, 6).Value = x.Src;
                    ws.Cell(r, 7).Value = x.Sub;
                    ws.Cell(r, 8).Value = x.Recr;
                    ws.Cell(r, 9).Value = x.Bd;
                    ws.Cell(r, 10).Value = x.Amt;
                    ws.Cell(r, 11).Value = x.Note;
                    r++;
                }
                ws.Cell(r, 1).Value = "Total";
                ws.Cell(r, 10).Value = incCand.Sum(x => x.Amt);
                ws.Row(r).Style.Font.Bold = true;
                ws.Columns().AdjustToContents();
            }

            if (reportView is "all" or "inc")
            {
                var ws = wb.Worksheets.Add("Income - Combined");
                string[] h = { "Date", "Type of Income", "Category", "Client", "Country", "Candidate Name", "Number of Candidates", "Source", "Subagent", "Recruiter", "BD Name", "Currency", "Foreign Amount", "Rate", "Amount (INR)", "Note" };
                WriteHeader(ws, h);
                int r = 2;
                foreach (var x in incAll)
                {
                    ws.Cell(r, 1).Value = Formatters.Dfmt(x.Date);
                    ws.Cell(r, 2).Value = string.IsNullOrEmpty(x.Itype) ? "By Candidate" : x.Itype;
                    ws.Cell(r, 3).Value = x.Cat;
                    ws.Cell(r, 4).Value = x.Client;
                    ws.Cell(r, 5).Value = x.Country;
                    ws.Cell(r, 6).Value = x.Cand;
                    ws.Cell(r, 7).Value = x.CandCount;
                    ws.Cell(r, 8).Value = x.Src;
                    ws.Cell(r, 9).Value = x.Sub;
                    ws.Cell(r, 10).Value = x.Recr;
                    ws.Cell(r, 11).Value = x.Bd;
                    ws.Cell(r, 12).Value = x.Cur;
                    ws.Cell(r, 13).Value = x.Famt ?? 0;
                    ws.Cell(r, 14).Value = x.Rate ?? 0;
                    ws.Cell(r, 15).Value = x.Amt;
                    ws.Cell(r, 16).Value = x.Note;
                    r++;
                }
                ws.Cell(r, 1).Value = "Total";
                ws.Cell(r, 15).Value = incAll.Sum(x => x.Amt);
                ws.Row(r).Style.Font.Bold = true;
                ws.Columns().AdjustToContents();
            }
        }

        if (reportView is "all" or "exp")
        {
            var ws = wb.Worksheets.Add("Expenses");
            string[] h = { "Date", "Branch", "Category", "Type", "Employee / Candidate", "Designation", "Client", "Candidate count", "Note", "Amount" };
            WriteHeader(ws, h);
            int r = 2;
            foreach (var x in expList)
            {
                var cols = Formatters.ExpenseColumns(x, "");
                ws.Cell(r, 1).Value = Formatters.Dfmt(x.Date);
                ws.Cell(r, 2).Value = x.Branch;
                ws.Cell(r, 3).Value = x.Group;
                ws.Cell(r, 4).Value = x.Type;
                ws.Cell(r, 5).Value = cols.EmployeeOrCountry;
                ws.Cell(r, 6).Value = cols.Designation;
                ws.Cell(r, 7).Value = cols.Client;
                ws.Cell(r, 8).Value = cols.CandidateCount;
                ws.Cell(r, 9).Value = x.Note;
                ws.Cell(r, 10).Value = x.Amt;
                r++;
            }
            ws.Cell(r, 1).Value = "Total";
            ws.Cell(r, 10).Value = expList.Sum(x => x.Amt);
            ws.Row(r).Style.Font.Bold = true;
            ws.Columns().AdjustToContents();
        }

        if (reportView is "all" or "pl")
        {
            var ws = wb.Worksheets.Add("P&L");
            string[] h = { "Period", "Income", "Expenses", "P&L" };
            WriteHeader(ws, h);
            int r = 2;
            foreach (var x in plData)
            {
                ws.Cell(r, 1).Value = x.Date;
                ws.Cell(r, 2).Value = x.Income;
                ws.Cell(r, 3).Value = x.Expenses;
                ws.Cell(r, 4).Value = x.Pl;
                r++;
            }
            ws.Cell(r, 1).Value = "Total";
            ws.Cell(r, 2).Value = plData.Sum(x => x.Income);
            ws.Cell(r, 3).Value = plData.Sum(x => x.Expenses);
            ws.Cell(r, 4).Value = plData.Sum(x => x.Pl);
            ws.Row(r).Style.Font.Bold = true;
            ws.Columns().AdjustToContents();
        }

        if (reportView is "all" or "inv")
        {
            var ws = wb.Worksheets.Add("Investment");
            string[] h = { "Date", "Branch", "Type", "Description", "Amount" };
            WriteHeader(ws, h);
            int r = 2;
            foreach (var x in invList)
            {
                ws.Cell(r, 1).Value = Formatters.Dfmt(x.Date);
                ws.Cell(r, 2).Value = x.Branch;
                ws.Cell(r, 3).Value = x.Type;
                ws.Cell(r, 4).Value = x.Note;
                ws.Cell(r, 5).Value = x.Amt;
                r++;
            }
            ws.Cell(r, 1).Value = "Total";
            ws.Cell(r, 5).Value = invList.Sum(x => x.Amt);
            ws.Row(r).Style.Font.Bold = true;
            ws.Columns().AdjustToContents();
        }

        wb.SaveAs(filePath);
    }

    public static void ExportFinanceReportCsv(
        string filePath,
        string reportView,
        IReadOnlyList<IncomeRecord> incAll,
        IReadOnlyList<ExpenseRecord> expList,
        IReadOnlyList<(string Date, double Income, double Expenses, double Pl)> plData,
        IReadOnlyList<InvestmentRecord> invList)
    {
        var sb = new System.Text.StringBuilder();
        void AddRow(params object?[] cols) =>
            sb.AppendLine(string.Join(",", cols.Select(c => $"\"{Convert.ToString(c, CultureInfo.InvariantCulture)?.Replace("\"", "\"\"")}\"")));

        bool first = true;
        void Section(string title)
        {
            if (!first) sb.AppendLine();
            first = false;
            AddRow(title);
        }

        if (reportView is "all" or "inc" or "inc_client" or "inc_candidate")
        {
            Section("Income");
            AddRow("Date", "Type of Income", "Category", "Client", "Country", "Candidate Name", "Source", "Subagent", "Recruiter", "BD Name", "Currency", "Foreign Amount", "Rate", "Amount (INR)", "Note");
            foreach (var x in incAll)
                AddRow(Formatters.Dfmt(x.Date), string.IsNullOrEmpty(x.Itype) ? "By Candidate" : x.Itype, x.Cat, x.Client, x.Country, x.Cand, x.Src, x.Sub, x.Recr, x.Bd, x.Cur, x.Famt, x.Rate, x.Amt, x.Note);
            if (incAll.Count > 0)
                AddRow("Total", "", "", "", "", "", "", "", "", "", "", "", "", incAll.Sum(x => x.Amt), "");
        }

        if (reportView is "all" or "exp")
        {
            Section("Expenses");
            AddRow("Date", "Branch", "Category", "Type", "Employee / Candidate", "Designation", "Client", "Candidate count", "Note", "Amount");
            foreach (var x in expList)
            {
                var cols = Formatters.ExpenseColumns(x, "");
                AddRow(Formatters.Dfmt(x.Date), x.Branch, x.Group, x.Type, cols.EmployeeOrCountry, cols.Designation, cols.Client, cols.CandidateCount, x.Note, x.Amt);
            }
            if (expList.Count > 0)
                AddRow("Total", "", "", "", "", "", "", "", "", expList.Sum(x => x.Amt));
        }

        if (reportView is "all" or "pl")
        {
            Section("P&L");
            AddRow("Period", "Income", "Expenses", "P&L");
            foreach (var x in plData)
                AddRow(x.Date, x.Income, x.Expenses, x.Pl);
            if (plData.Count > 0)
                AddRow("Total", plData.Sum(x => x.Income), plData.Sum(x => x.Expenses), plData.Sum(x => x.Pl));
        }

        if (reportView is "all" or "inv")
        {
            Section("Investment");
            AddRow("Date", "Branch", "Type", "Description", "Amount");
            foreach (var x in invList)
                AddRow(Formatters.Dfmt(x.Date), x.Branch, x.Type, x.Note, x.Amt);
            if (invList.Count > 0)
                AddRow("Total", "", "", "", invList.Sum(x => x.Amt));
        }

        File.WriteAllText(filePath, sb.ToString(), new System.Text.UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
    }

    private static void WriteHeader(IXLWorksheet ws, string[] headers)
    {
        for (int i = 0; i < headers.Length; i++)
            ws.Cell(1, i + 1).Value = headers[i];
        ws.Row(1).Style.Font.Bold = true;
    }

    private static List<Dictionary<string, string>> ReadRows(string filePath, string preferredSheet)
    {
        var result = new List<Dictionary<string, string>>();
        if (Path.GetExtension(filePath).Equals(".csv", StringComparison.OrdinalIgnoreCase))
        {
            using var fsCsv = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            using var sr = new StreamReader(fsCsv);
            var lines = new List<string>();
            while (!sr.EndOfStream)
            {
                var line = sr.ReadLine();
                if (line != null) lines.Add(line);
            }
            if (lines.Count < 2) return result;
            var headers = SplitCsvLine(lines[0]).Select(NormalizeKey).ToArray();
            for (int i = 1; i < lines.Count; i++)
            {
                if (lines[i].StartsWith("How to fill", StringComparison.OrdinalIgnoreCase)) break;
                var cols = SplitCsvLine(lines[i]);
                var dict = new Dictionary<string, string>();
                for (int c = 0; c < headers.Length; c++)
                    dict[headers[c]] = c < cols.Count ? cols[c] : string.Empty;
                result.Add(dict);
            }
            return result;
        }

        using var fs = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        using var wb = new XLWorkbook(fs);
        var ws = wb.Worksheets.TryGetWorksheet(preferredSheet, out var found) ? found : wb.Worksheet(1);
        var range = ws.RangeUsed();
        if (range == null) return result;

        int firstRow = range.FirstRow().RowNumber();
        int lastRow = range.LastRow().RowNumber();
        int firstCol = range.FirstColumn().ColumnNumber();
        int lastCol = range.LastColumn().ColumnNumber();

        var colHeaders = new string[lastCol - firstCol + 1];
        for (int c = firstCol; c <= lastCol; c++)
            colHeaders[c - firstCol] = NormalizeKey(ws.Cell(firstRow, c).GetString());

        for (int r = firstRow + 1; r <= lastRow; r++)
        {
            var dict = new Dictionary<string, string>();
            for (int c = firstCol; c <= lastCol; c++)
            {
                var cell = ws.Cell(r, c);
                string val = cell.DataType == XLDataType.DateTime
                    ? cell.GetDateTime().ToString("yyyy-MM-dd")
                    : cell.GetString();
                dict[colHeaders[c - firstCol]] = val;
            }
            result.Add(dict);
        }
        return result;
    }

    private static List<string> SplitCsvLine(string line)
    {
        var list = new List<string>();
        bool inQuotes = false;
        var cur = new System.Text.StringBuilder();
        foreach (char ch in line)
        {
            if (ch == '"') { inQuotes = !inQuotes; continue; }
            if (ch == ',' && !inQuotes) { list.Add(cur.ToString()); cur.Clear(); continue; }
            cur.Append(ch);
        }
        list.Add(cur.ToString());
        return list;
    }

    private static string NormalizeKey(string s) =>
        Regex.Replace((s ?? string.Empty).ToLowerInvariant(), "[^a-z0-9]", "");

    private static string GetVal(Dictionary<string, string> row, params string[] keys)
    {
        foreach (var k in keys)
            if (row.TryGetValue(k, out var v) && !string.IsNullOrWhiteSpace(v))
                return v;
        return string.Empty;
    }

    private static string? Pick(string value, IEnumerable<string> candidates)
    {
        var n = NormalizeKey(value);
        if (string.IsNullOrEmpty(n)) return null;
        return candidates.FirstOrDefault(c => NormalizeKey(c) == n);
    }

    private static string? ParseDate(string v)
    {
        v = (v ?? string.Empty).Trim();
        if (string.IsNullOrEmpty(v)) return null;
        if (double.TryParse(v, NumberStyles.Any, CultureInfo.InvariantCulture, out var oa) && oa > 20000)
            return DateTime.FromOADate(oa).ToString("yyyy-MM-dd");

        var m1 = Regex.Match(v, @"^(\d{4})-(\d{1,2})-(\d{1,2})");
        if (m1.Success)
            return $"{m1.Groups[1].Value}-{m1.Groups[2].Value.PadLeft(2, '0')}-{m1.Groups[3].Value.PadLeft(2, '0')}";

        var m2 = Regex.Match(v, @"^(\d{1,2})[-/.](\d{1,2})[-/.](\d{4})$");
        if (m2.Success)
            return $"{m2.Groups[3].Value}-{m2.Groups[2].Value.PadLeft(2, '0')}-{m2.Groups[1].Value.PadLeft(2, '0')}";

        return null;
    }

    private static bool TryParseDouble(string v, out double result) =>
        double.TryParse((v ?? string.Empty).Replace(",", "").Trim(), NumberStyles.Any, CultureInfo.InvariantCulture, out result);
}
