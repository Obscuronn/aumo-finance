namespace AumoBackend.Test.Integration;

using AumoBackend.AuInfrastructure.Services.Periods;
using Microsoft.EntityFrameworkCore;

public partial class MainFlowTests
{
    [Fact]
    public async Task OpenPeriod_PostJournals_Ledger_TrialBalance_ClosePeriod()
    {
        await using var db = fixture.CreateDb();
        var userId = Guid.NewGuid();
        var periods = PeriodsFor(db);

        var opened = await periods.CreatePeriodAsync(userId, new CreatePeriodRequest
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
        });
        Assert.True(opened.Success, opened.Message);
        int periodId = opened.PeriodId!.Value;

        var selected = await periods.SelectPeriodAsync(userId, periodId);
        Assert.True(selected is { Success: true });

        await EnsureAccountAsync(db, userId, 301, "Laba Ditahan", "Equity", "RetainedEarnings");
        int kasId = await EnsureAccountAsync(db, userId, KasCode, "Kas", "Assets", "CashAndEquivalents");
        int pendapatanId = await EnsureAccountAsync(db, userId, PendapatanCode, "Pendapatan Usaha", "OperatingIncome", "Revenue");
        int bebanId = await EnsureAccountAsync(db, userId, BebanCode, "Beban Operasional", "OperatingExpense", "Expense");

        await PostAsync(db, userId, SeededUser.Utc(2026, 1, 10), kasId, pendapatanId, 800m);
        await PostAsync(db, userId, SeededUser.Utc(2026, 1, 15), bebanId, kasId, 300m);

        var permanentEntries = await db.GeneralLedgerPermanentAccounts
            .AsNoTracking()
            .Where(x => x.UserId == userId && x.PeriodId == periodId)
            .ToListAsync();
        var temporaryEntries = await db.GeneralLedgerTemporaryAccounts
            .AsNoTracking()
            .Where(x => x.UserId == userId && x.PeriodId == periodId)
            .ToListAsync();

        Assert.NotEmpty(permanentEntries.Concat<object>(temporaryEntries));
        var totalDebit = permanentEntries.Sum(x => x.Debit) + temporaryEntries.Sum(x => x.Debit);
        var totalCredit = permanentEntries.Sum(x => x.Credit) + temporaryEntries.Sum(x => x.Credit);
        Assert.Equal(totalDebit, totalCredit);

        var closed = await periods.ClosePeriodAsync(userId, periodId);
        if (!closed.Success)
        {
            await AssertPostClosingSnapshotAsync(userId, periodId, closed.Message);
            return;
        }

        await AssertPostClosingSnapshotAsync(userId, periodId, closed.Message);
    }

    private async Task AssertPostClosingSnapshotAsync(Guid userId, int periodId, string? message)
    {
        await using var verify = fixture.CreateDb();
        var snapshot = await verify.PostClosingTrialBalance
            .AsNoTracking()
            .Where(x => x.UserId == userId && x.PeriodId == periodId)
            .ToListAsync();

        var details = snapshot.Where(x => !x.IsTotalRow).ToList();
        if (details.Count == 0)
            Assert.Fail($"{message} | Snapshot: [<empty>]");

        var sumDebit = details.Sum(x => x.DebitBalance);
        var sumCredit = details.Sum(x => x.CreditBalance);
        Assert.Equal(sumDebit, sumCredit);
        Assert.True(sumDebit > 0m, $"Total post-closing harus > 0. Aktual: {sumDebit:N2}");

        var totalRow = Assert.Single(snapshot, x => x.IsTotalRow);
        Assert.Equal(sumDebit, totalRow.DebitBalance);
        Assert.Equal(sumCredit, totalRow.CreditBalance);
    }
}