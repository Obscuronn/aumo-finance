namespace AumoBackend.AuInfrastructure.Services.Periods;

using AumoBackend.AuApplication.Services.JournalEntry;
using AumoBackend.AuDomain.Domain;
using AumoBackend.AuDomain.Models;
using Microsoft.EntityFrameworkCore;

public partial class PeriodsService
{
    private sealed record OpeningResult(int AccountCount, string? Error);

    private async Task<OpeningResult> AddOpeningBalanceJournalAsync(Guid userId, DateTime startDate, ChartOfAccount retainedAccount)
    {
        var previous = await this.db.Periods
            .AsNoTracking()
            .Where(p => p.UserId == userId && p.StartDate < startDate)
            .OrderByDescending(p => p.StartDate)
            .FirstOrDefaultAsync();

        if (previous == null)
        {
            return new OpeningResult(0, null);
        }

        var prevStart = DateTime.SpecifyKind(previous.StartDate.Date, DateTimeKind.Utc);
        var prevEnd = DateTime.SpecifyKind(previous.EndDate.Date.AddDays(1).AddTicks(-1), DateTimeKind.Utc);

        if (!AccountType.IsPermanent(retainedAccount.Type))
        {
            return new OpeningResult(0, "The selected Retained Earnings account must be an Equity account.");
        }

        var accounts = await this.db.ChartOfAccounts
            .AsNoTracking()
            .Where(a => a.UserId == userId && a.IsActive)
            .ToListAsync();

        if (accounts.All(a => a.Id != retainedAccount.Id))
        {
            accounts.Add(retainedAccount);
        }

        var totals = await this.db.GeneralJournals
            .AsNoTracking()
            .Where(l => l.UserId == userId
                     && (l.JournalType == "General" || l.JournalType == "Adjusting" || l.JournalType == "Reversing")
                     && l.EntryDate >= prevStart
                     && l.EntryDate <= prevEnd)
            .GroupBy(l => l.AccountId)
            .Select(g => new { AccountId = g.Key, Debit = g.Sum(x => x.Debit), Credit = g.Sum(x => x.Credit) })
            .ToDictionaryAsync(x => x.AccountId);

        decimal Signed(ChartOfAccount a) =>
            totals.TryGetValue(a.Id, out var t) ? t.Debit - t.Credit : 0m;

        decimal netIncome = accounts
            .Where(a => AccountType.IsTemporary(a.Type))
            .Sum(a => -Signed(a));

        var balances = new List<(ChartOfAccount Account, decimal Signed)>();
        foreach (var account in accounts.Where(a => AccountType.IsPermanent(a.Type)).OrderBy(a => a.ReferenceNumber))
        {
            var balance = Signed(account);
            if (account.Id == retainedAccount.Id)
            {
                balance -= netIncome;
            }

            balance = Math.Round(balance, 2);
            if (balance != 0m)
            {
                balances.Add((account, balance));
            }
        }

        if (balances.Count == 0)
        {
            return new OpeningResult(0, null);
        }

        var totalDebit = balances.Where(b => b.Signed > 0).Sum(b => b.Signed);
        var totalCredit = balances.Where(b => b.Signed < 0).Sum(b => -b.Signed);
        if (Math.Round(totalDebit - totalCredit, 2) != 0m)
        {
            return new OpeningResult(
                0,
                $"Saldo Awal is not balanced (debit {totalDebit:N2} vs credit {totalCredit:N2}). Check the journals of {previous.PeriodName}.");
        }

        var openingLines = balances.Select(b => new JournalLine(
            b.Account.Id,
            "Saldo Awal",
            b.Signed > 0 ? b.Signed : 0m,
            b.Signed < 0 ? -b.Signed : 0m)).ToList();

        await this.posting.PostAsync(new PostJournalCommand(userId, "General", startDate, openingLines));

        return new OpeningResult(balances.Count, null);
    }
}
