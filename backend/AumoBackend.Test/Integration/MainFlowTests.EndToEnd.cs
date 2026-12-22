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
        AumoDbContext db, Guid userId)
    {
        await EnsureAccountAsync(db, userId, 301, "Laba Ditahan", "Equity", "RetainedEarnings");
        int kasId = await EnsureAccountAsync(db, userId, KasCode, "Kas", "Assets", "CashAndEquivalents");
        int pendapatanId = await EnsureAccountAsync(db, userId, PendapatanCode, "Pendapatan Usaha", "OperatingIncome", "Revenue");
        int bebanId = await EnsureAccountAsync(db, userId, BebanCode, "Beban Operasional", "OperatingExpense", "Expense");
        return (kasId, pendapatanId, bebanId);
    }

    private static async Task AssertBalancedLedgerAsync(AumoDbContext db, Guid userId, int periodId)
    {
        var permanent = await db.GeneralLedgerPermanentAccounts.AsNoTracking()
            .Where(x => x.UserId == userId && x.PeriodId == periodId).ToListAsync();
        var temporary = await db.GeneralLedgerTemporaryAccounts.AsNoTracking()
            .Where(x => x.UserId == userId && x.PeriodId == periodId).ToListAsync();

        Assert.NotEmpty(permanent.Concat<object>(temporary));
        var totalDebit = permanent.Sum(x => x.Debit) + temporary.Sum(x => x.Debit);
        var totalCredit = permanent.Sum(x => x.Credit) + temporary.Sum(x => x.Credit);
        Assert.Equal(totalDebit, totalCredit);
    }

    private async Task AssertPostClosingSnapshotAsync(Guid userId, int periodId, string? message)
    {
        await using var verify = fixture.CreateDb();
        var snapshot = await verify.PostClosingTrialBalance.AsNoTracking()
            .Where(x => x.UserId == userId && x.PeriodId == periodId).ToListAsync();

        var details = snapshot.Where(x => !x.IsTotalRow).ToList();
        Assert.NotEmpty(details);

        var sumDebit = details.Sum(x => x.DebitBalance);
        var sumCredit = details.Sum(x => x.CreditBalance);
        Assert.Equal(sumDebit, sumCredit);
        Assert.True(sumDebit > 0m, $"Total post-closing harus > 0. Aktual: {sumDebit:N2}");

        var totalRow = Assert.Single(snapshot, x => x.IsTotalRow);
        Assert.Equal(sumDebit, totalRow.DebitBalance);
        Assert.Equal(sumCredit, totalRow.CreditBalance);
    }
}
