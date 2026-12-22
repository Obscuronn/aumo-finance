namespace AumoBackend.Test.Integration;

using Microsoft.EntityFrameworkCore;

public partial class MainFlowTests
{
    private async Task<(int KasId, int PendapatanId, int BebanId)> SeedAccountsAsync(
        dynamic db, Guid userId)
    {
        await EnsureAccountAsync(db, userId, 301, "Laba Ditahan", "Equity", "RetainedEarnings");
        int kasId = await EnsureAccountAsync(db, userId, KasCode, "Kas", "Assets", "CashAndEquivalents");
        int pendapatanId = await EnsureAccountAsync(db, userId, PendapatanCode, "Pendapatan Usaha", "OperatingIncome", "Revenue");
        int bebanId = await EnsureAccountAsync(db, userId, BebanCode, "Beban Operasional", "OperatingExpense", "Expense");
        return (kasId, pendapatanId, bebanId);
    }

    private static async Task AssertLedgerBalancedAsync(dynamic db, Guid userId, int periodId)
    {
        var permanent = await ((IQueryable<dynamic>)db.GeneralLedgerPermanentAccounts)
            .AsNoTracking()
            .ToListAsync();
        var temporary = await ((IQueryable<dynamic>)db.GeneralLedgerTemporaryAccounts)
            .AsNoTracking()
            .ToListAsync();

        var permRows = permanent.Where(x => (Guid)x.UserId == userId && (int)x.PeriodId == periodId).ToList();
        var tempRows = temporary.Where(x => (Guid)x.UserId == userId && (int)x.PeriodId == periodId).ToList();

        Assert.NotEmpty(permRows.Cast<object>().Concat(tempRows.Cast<object>()));
        decimal totalDebit = permRows.Sum(x => (decimal)x.Debit) + tempRows.Sum(x => (decimal)x.Debit);
        decimal totalCredit = permRows.Sum(x => (decimal)x.Credit) + tempRows.Sum(x => (decimal)x.Credit);
        Assert.Equal(totalDebit, totalCredit);
    }
}
