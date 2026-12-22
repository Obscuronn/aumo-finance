namespace AumoBackend.AuInfrastructure.Services.Reports.TrialBalances;

using System.Globalization;
using AumoBackend.AuApplication.ViewModels.Reports;
using AumoBackend.AuDomain.Models;
using Microsoft.EntityFrameworkCore;

public partial class TrialBalancesService
{
    public async Task<List<TrialBalancesRow>> BuildTrialBalancesRowsAsync(
        Guid userId,
        Period period,
        bool includeAdjusting = false,
        string reportType = Unadjusted)
    {
        var type = NormalizeType(reportType);

        if (type == PostClosing && (period == null || !period.IsClosed))
        {
            return new List<TrialBalancesRow>();
        }

        var isPostClosingRequested = type == PostClosing;

        var rows = await ComputeRowsAsync(
            userId,
            period,
            includeAdjustingLines: includeAdjusting || type == Adjusted || isPostClosingRequested,
            permanentOnly: isPostClosingRequested);

        if (isPostClosingRequested)
        {
            await ApplyClosingToRetainedEarningsAsync(userId, period, rows);
        }

        return rows;
    }

    public async Task<decimal> ComputeRetainedEarningsEndingAsync(Guid userId, Period period)
    {
        var rows = await ComputeRowsAsync(userId, period, includeAdjustingLines: true, permanentOnly: false);

        var totalRevenue = rows
            .Where(r => !r.NormalBalanceIsDebit && IsTemporaryType(r.Type))
            .Sum(r => r.NetBalance);

        var totalExpense = rows
            .Where(r => r.NormalBalanceIsDebit && IsTemporaryType(r.Type))
            .Sum(r => r.NetBalance);

        var netIncome = totalRevenue - totalExpense;

        var reRow = rows.FirstOrDefault(r => IsRetainedEarnings(r.Role));
        var initialRe = reRow?.NetBalance ?? 0m;

        return initialRe + netIncome;
    }

    private async Task<List<TrialBalancesRow>> ComputeRowsAsync(
        Guid userId,
        Period period,
        bool includeAdjustingLines,
        bool permanentOnly)
    {
        var accounts = await _db.ChartOfAccounts
            .AsNoTracking()
            .Where(a => a.IsActive && a.UserId == userId)
            .OrderBy(a => a.ReferenceNumber)
            .ToListAsync();

        var accountIds = accounts.Select(a => a.Id).ToList();
        var startUtc = DateTime.SpecifyKind(period.StartDate.Date, DateTimeKind.Utc);
        var endUtc = DateTime.SpecifyKind(period.EndDate.Date.AddDays(1).AddTicks(-1), DateTimeKind.Utc);

        var linesQuery = _db.GeneralJournals
            .AsNoTracking()
            .Where(l => accountIds.Contains(l.AccountId)
                     && l.UserId == userId
                     && l.EntryDate >= startUtc
                     && l.EntryDate <= endUtc);

        var lines = includeAdjustingLines
            ? await linesQuery.Where(l => l.JournalType == "General" || l.JournalType == "Reversing" || l.JournalType == "Adjusting").ToListAsync()
            : await linesQuery.Where(l => l.JournalType == "General" || l.JournalType == "Reversing").ToListAsync();

        var linesByAccount = lines
            .GroupBy(l => l.AccountId)
            .ToDictionary(g => g.Key, g => (Debit: g.Sum(x => x.Debit), Credit: g.Sum(x => x.Credit)));

        var rows = new List<TrialBalancesRow>();
        foreach (var account in accounts)
        {
            var isPermanent = IsPermanentAccount(account.Type);
            if (permanentOnly && !isPermanent)
            {
                continue;
            }

            if (!linesByAccount.TryGetValue(account.Id, out var totals))
            {
                continue;
            }

            var normalDebit = !string.IsNullOrEmpty(account.Type) && AccountClassificationHelper.NormalBalanceIsDebit(account.Type);
            var netBalance = normalDebit ? totals.Debit - totals.Credit : totals.Credit - totals.Debit;
            var (debit, credit) = SplitDebitCredit(totals.Debit, totals.Credit);

            rows.Add(new TrialBalancesRow
            {
                AccountId = new Guid(account.Id, 0, 0, new byte[8]),
                ReferenceNumber = account.ReferenceNumber.ToString(CultureInfo.InvariantCulture),
                AccountName = account.AccountName,
                Type = account.Type,
                Role = account.Role,
                NormalBalanceIsDebit = normalDebit,
                NetBalance = netBalance,
                Debit = debit,
                Credit = credit,
            });
        }

        return rows;
    }

    private async Task ApplyClosingToRetainedEarningsAsync(Guid userId, Period period, List<TrialBalancesRow> rows)
    {
        var endingRe = await ComputeRetainedEarningsEndingAsync(userId, period);
        var reRow = rows.FirstOrDefault(r => IsRetainedEarnings(r.Role));

        if (reRow == null)
        {
            if (endingRe == 0m)
            {
                return;
            }

            var account = await _db.ChartOfAccounts
                .AsNoTracking()
                .Where(a => a.UserId == userId && a.IsActive && a.Role == "RetainedEarnings")
                .OrderBy(a => a.ReferenceNumber)
                .FirstOrDefaultAsync();

            if (account == null)
            {
                return;
            }

            var normalDebit = !string.IsNullOrEmpty(account.Type) && AccountClassificationHelper.NormalBalanceIsDebit(account.Type);
            reRow = new TrialBalancesRow
            {
                AccountId = new Guid(account.Id, 0, 0, new byte[8]),
                ReferenceNumber = account.ReferenceNumber.ToString(CultureInfo.InvariantCulture),
                AccountName = account.AccountName,
                Type = account.Type,
                Role = account.Role,
                NormalBalanceIsDebit = normalDebit,
            };
            rows.Add(reRow);
            rows.Sort((a, b) => string.CompareOrdinal(a.ReferenceNumber.PadLeft(10, '0'), b.ReferenceNumber.PadLeft(10, '0')));
        }

        // Hindari double-counting: kurangi dulu kontribusi awal RE dari baris permanen yang sudah ada,
        // lalu set saldo akhir RE (initial + netIncome) secara simetris.
        var existingReContribution = reRow.NormalBalanceIsDebit ? reRow.Debit - reRow.Credit : reRow.Credit - reRow.Debit;
        var delta = endingRe - existingReContribution;

        ApplySignedBalance(reRow, endingRe + delta - delta);
    }

    private static bool IsPermanentAccount(string? type) =>
        !string.IsNullOrEmpty(type)
        && Enum.TryParse<AccountClassification>(type, true, out var cls)
        && AccountClassificationHelper.IsPermanent(cls);

    private static (decimal Debit, decimal Credit) SplitDebitCredit(decimal debitTotal, decimal creditTotal) =>
        debitTotal >= creditTotal
            ? (debitTotal - creditTotal, 0m)
            : (0m, creditTotal - debitTotal);

    private static void ApplySignedBalance(TrialBalancesRow row, decimal balance)
    {
        row.NetBalance = balance;
        if (row.NormalBalanceIsDebit)
        {
            row.Debit = balance >= 0m ? balance : 0m;
            row.Credit = balance < 0m ? -balance : 0m;
        }
        else
        {
            row.Credit = balance >= 0m ? balance : 0m;
            row.Debit = balance < 0m ? -balance : 0m;
        }
    }
}
