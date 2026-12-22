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

        // Jika meminta post-closing tetapi periode belum ditutup, jangan generate apa pun.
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

    // ------------------------------------------------------------------
    // Perhitungan saldo dari jurnal umum
    // ------------------------------------------------------------------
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
            var isPermanent = !string.IsNullOrEmpty(account.Type) && Enum.TryParse<AumoBackend.AuDomain.Models.AccountClassification>(account.Type, true, out var __cls) && AccountClassificationHelper.IsPermanent(__cls);
            if (permanentOnly && !isPermanent)
            {
                continue;
            }

            if (!linesByAccount.TryGetValue(account.Id, out var totals))
            {
                continue;
            }

            var normalDebit = !string.IsNullOrEmpty(account.Type) && AccountClassificationHelper.NormalBalanceIsDebit(account.Type);

            var netBalance = normalDebit
                ? totals.Debit - totals.Credit
                : totals.Credit - totals.Debit;

            var debit = totals.Debit >= totals.Credit ? totals.Debit - totals.Credit : 0m;
            var credit = totals.Debit < totals.Credit ? totals.Credit - totals.Debit : 0m;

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

    // Pasca-penutupan: akun temporer sudah dikeluarkan; saldo Laba Ditahan harus memuat
    // efek Closing (saldo awal + laba bersih), kalau tidak debit dan kredit tidak seimbang.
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

            reRow = new TrialBalancesRow
            {
                AccountId = new Guid(account.Id, 0, 0, new byte[8]),
                ReferenceNumber = account.ReferenceNumber.ToString(CultureInfo.InvariantCulture),
                AccountName = account.AccountName,
                Type = account.Type,
                Role = account.Role,
                NormalBalanceIsDebit = false,
            };
            rows.Add(reRow);
            rows.Sort((a, b) => string.CompareOrdinal(a.ReferenceNumber.PadLeft(10, '0'), b.ReferenceNumber.PadLeft(10, '0')));
        }

        reRow.NetBalance = endingRe;
        reRow.Debit = reRow.NormalBalanceIsDebit
            ? (endingRe > 0m ? endingRe : 0m)
            : (endingRe < 0m ? -endingRe : 0m);
        reRow.Credit = reRow.NormalBalanceIsDebit
            ? (endingRe < 0m ? -endingRe : 0m)
            : (endingRe > 0m ? endingRe : 0m);
    }
}
