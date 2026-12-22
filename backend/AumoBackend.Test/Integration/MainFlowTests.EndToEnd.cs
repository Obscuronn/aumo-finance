namespace AumoBackend.Test.Integration;

using AumoBackend.AuDomain.Models;
using Microsoft.EntityFrameworkCore;

public partial class MainFlowTests
{
    [Fact]
    public async Task OpenPeriod_PostJournals_Ledger_TrialBalance_ClosePeriod()
    {
        await using var db = fixture.CreateDb();
        var userId = Guid.NewGuid();
        var periods = PeriodsFor(db);

        var opened = await periods.CreatePeriodAsync(userId, CreateJan2026Request());
        Assert.True(opened.Success, opened.Message);
        int periodId = opened.PeriodId!.Value;

        var selected = await periods.SelectPeriodAsync(userId, periodId);
        Assert.True(selected is { Success: true });

        var (kasId, pendapatanId, bebanId) = await SeedAccountsAsync(db, userId);
        await PostAsync(db, userId, SeededUser.Utc(2026, 1, 10), kasId, pendapatanId, 800m);
        await PostAsync(db, userId, SeededUser.Utc(2026, 1, 15), bebanId, kasId, 300m);

        await AssertBalancedLedgerAsync(db, userId, periodId);

        var closed = await periods.ClosePeriodAsync(userId, periodId);
        Assert.True(closed.Success, closed.Message);
        await AssertPostClosingSnapshotAsync(userId, periodId, closed.Message);
    }

    private static CreatePeriodRequest CreateJan2026Request() => new()
    {
        Month = 1,
        Year = 2026,
        SetupMode = CreatePeriodRequest.ModeCreateNew,
        CashAccountCode = "101",
        CashAccountName = "Kas",
        CashBalance = 1000m,
        BankAccountCode = "102",
        BankAccountName = "Bank",
        BankBalance = 500m,
        RetainedEarningsAccountCode = "301",
        RetainedEarningsAccountName = "Laba Ditahan",
    };

    private async Task<(int KasId, int PendapatanId, int BebanId)> SeedAccountsAsync(
        dynamic db, Guid userId)
    {
        await EnsureAccountAsync(db, userId, 301, "Laba Ditahan", "Equity", "RetainedEarnings");
        int kasId = await EnsureAccountAsync(db, userId, KasCode, "Kas", "Assets", "CashAndEquivalents");
        int pendapatanId = await EnsureAccountAsync(db, userId, PendapatanCode, "Pendapatan Usaha", "OperatingIncome", "Revenue");
        int bebanId = await EnsureAccountAsync(db, userId, BebanCode, "Beban Operasional", "OperatingExpense", "Expense");
        return (kasId, pendapatanId, bebanId);
    }

    private static async Task AssertBalancedLedgerAsync(dynamic db, Guid userId, int periodId)
    {
        var permanent = await EntityFrameworkQueryableExtensions.ToListAsync(
            Queryable.Where((IQueryable<dynamic>)db.GeneralLedgerPermanentAccounts,
                x => x.UserId == userId && x.PeriodId == periodId));
        var temporary = await EntityFrameworkQueryableExtensions.ToListAsync(
            Queryable.Where((IQueryable<dynamic>)db.GeneralLedgerTemporaryAccounts,
                x => x.UserId == userId && x.PeriodId == periodId));

        Assert.NotEmpty(((IEnumerable<object>)permanent).Concat(temporary));
        decimal totalDebit = Enumerable.Sum((IEnumerable<dynamic>)permanent, x => (decimal)x.Debit)
            + Enumerable.Sum((IEnumerable<dynamic>)temporary, x => (decimal)x.Debit);
        decimal totalCredit = Enumerable.Sum((IEnumerable<dynamic>)permanent, x => (decimal)x.Credit)
            + Enumerable.Sum((IEnumerable<dynamic>)temporary, x => (decimal)x.Credit);
        Assert.Equal(totalDebit, totalCredit);
    }
}
