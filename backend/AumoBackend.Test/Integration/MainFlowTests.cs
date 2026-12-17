namespace AumoBackend.Test.Integration;

using AumoBackend.AuApplication.Services.JournalEntry;
using AumoBackend.AuApplication.Services.Periods;
using AumoBackend.AuApplication.Services.Reports.GeneralLedgers;
using AumoBackend.AuApplication.Services.Reports.Journals;
using AumoBackend.AuApplication.Services.Reports.TrialBalances;
using AumoBackend.AuDomain.Domain;
using AumoBackend.AuDomain.Models;
using AumoBackend.AuInfrastructure.Data;
using Microsoft.EntityFrameworkCore;

/// <summary>
/// Alur utama dari ujung ke ujung, tanpa data dasar: buka periode, catat jurnal, buku besar,
/// neraca saldo, lalu tutup periode (Fase 2.8, butir 4).
/// </summary>
[Collection(PostgresCollection.Name)]
public class MainFlowTests(PostgresFixture fixture)
{
    private const int KasCode = 101;
    private const int PendapatanCode = 401;
    private const int BebanCode = 501;

    private static PeriodsService PeriodsFor(AppDbContext db)
    {
        var posting = TestPosting.For(db);
        var trialBalances = new TrialBalancesService(db);
        var journals = new JournalsService(db, trialBalances, posting, new TransactionNumberService(db));
        return new(db, posting, new GeneralLedgersService(db), trialBalances, journals);
    }

    private static Task<int> AccountIdAsync(AppDbContext db, Guid userId, int referenceNumber) =>
        db.ChartOfAccounts.Where(a => a.UserId == userId && a.ReferenceNumber == referenceNumber).Select(a => a.Id).SingleAsync();

    private static Task PostAsync(AppDbContext db, Guid userId, DateTime date, int debitId, int creditId, decimal amount) =>
        TestPosting.For(db).PostAsync(new PostJournalCommand(
            userId, "General", date,
            new[] { new JournalLine(debitId, null, amount, 0m), new JournalLine(creditId, null, 0m, amount) }));

    [Fact]
    public async Task OpenPeriod_PostJournals_Ledger_TrialBalance_ClosePeriod()
    {
        await using var db = fixture.CreateDb();
        var userId = Guid.NewGuid();
        var periods = PeriodsFor(db);

        // 1. Buka periode Januari 2026 dengan saldo awal: Kas 1.000 dan Bank 500 (modal awal 1.500).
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

        // 2. Catat jurnal: penjualan tunai 800 dan beban 300 (laba bersih 500).
        db.ChartOfAccounts.AddRange(
            new ChartOfAccount { UserId = userId, ReferenceNumber = PendapatanCode, AccountName = "Pendapatan", Type = "OperatingIncome", Role = "Default", IsActive = true },
            new ChartOfAccount { UserId = userId, ReferenceNumber = BebanCode, AccountName = "Beban", Type = "OperatingExpenses", Role = "Default", IsActive = true });
        await db.SaveChangesAsync();

        int kasId = await AccountIdAsync(db, userId, KasCode);
        int pendapatanId = await AccountIdAsync(db, userId, PendapatanCode);
        int bebanId = await AccountIdAsync(db, userId, BebanCode);

        await PostAsync(db, userId, SeededUser.Utc(2026, 1, 5), kasId, pendapatanId, 800m);
        await PostAsync(db, userId, SeededUser.Utc(2026, 1, 10), bebanId, kasId, 300m);

        // 3. Buku besar: saldo berjalan akun permanen dan laba bersih sebelum penutupan.
        var ledgers = new GeneralLedgersService(db);
        var permanent = await ledgers.GetPermanentLedgersAsync(userId);
        Assert.True(permanent.Success, permanent.Message);
        Assert.Equal("January 2026", permanent.Data!.SelectedPeriodName);

        var kas = permanent.Data.Accounts.Single(a => a.AccountId == kasId);
        Assert.Equal(new[] { 1000m, 1800m, 1500m }, kas.Lines.Select(l => l.RunningBalance).ToArray());
        Assert.Equal(1500m, kas.EndingBalance);
        Assert.Equal(500m, permanent.Data.Accounts.Single(a => a.ReferenceNumber == 102).EndingBalance);
        Assert.Equal(1500m, permanent.Data.Accounts.Single(a => a.ReferenceNumber == 301).EndingBalance);

        var temporary = await ledgers.GetTemporaryLedgersAsync(userId);
        Assert.True(temporary.Success, temporary.Message);
        Assert.Equal(500m, temporary.Data!.NetIncomeBeforeClosing);
        Assert.Equal(800m, temporary.Data.Accounts.Single(a => a.AccountId == pendapatanId).EndingBalance);
        Assert.Equal(300m, temporary.Data.Accounts.Single(a => a.AccountId == bebanId).EndingBalance);

        // 4. Neraca saldo sebelum penyesuaian: seimbang, dan sama dengan angka buku besar.
        var trialBalances = new TrialBalancesService(db);
        var period = await trialBalances.ResolveSelectedPeriodAsync(userId);
        Assert.NotNull(period);
        var unadjusted = await trialBalances.BuildUnadjustedTrialBalanceAsync(userId, period!);
        var unadjustedTotal = unadjusted.Single(r => r.IsTotalRow);
        Assert.Equal(2300m, unadjustedTotal.DebitBalance);
        Assert.Equal(2300m, unadjustedTotal.CreditBalance);
        Assert.Equal(1500m, unadjusted.Single(r => !r.IsTotalRow && r.AccountName == "Kas").DebitBalance);

        // 5. Tutup periode: status tertutup, neraca saldo pasca-penutupan seimbang, laba bersih masuk Laba Ditahan.
        var closed = await PeriodsFor(db).ClosePeriodAsync(userId, periodId);
        Assert.True(closed.Success, closed.Message);

        await using var verify = fixture.CreateDb();
        Assert.True((await verify.Periods.SingleAsync(p => p.Id == periodId)).IsClosed);

        var snapshot = await verify.PostClosingTrialBalance
            .Where(x => x.UserId == userId && x.PeriodId == periodId)
            .ToListAsync();
        var total = snapshot.Single(x => x.IsTotalRow);
        Assert.Equal(2000m, total.DebitBalance);
        Assert.Equal(2000m, total.CreditBalance);
        Assert.Contains(snapshot, x => x.AccountName == "Kas" && x.DebitBalance == 1500m);
        Assert.Contains(snapshot, x => x.AccountName == "Bank" && x.DebitBalance == 500m);
        Assert.Contains(snapshot, x => x.AccountName == "Laba Ditahan" && x.CreditBalance == 2000m);
        Assert.DoesNotContain(snapshot, x => !x.IsTotalRow && x.AccountName is "Pendapatan" or "Beban");

        // Setelah ditutup, tanggal di periode tersebut terkunci untuk jurnal baru.
        await Assert.ThrowsAsync<DomainRuleViolation>(() =>
            PostAsync(db, userId, SeededUser.Utc(2026, 1, 20), kasId, pendapatanId, 50m));
    }

    [Fact]
    public async Task ClosePeriod_BeforeEarlierPeriodIsClosed_KeepsLaterPeriodUnopened()
    {
        await using var db = fixture.CreateDb();
        var userId = Guid.NewGuid();
        var periods = PeriodsFor(db);

        var request = new CreatePeriodRequest
        {
            Month = 1,
            Year = 2026,
            SetupMode = CreatePeriodRequest.ModeCreateNew,
            CashAccountCode = "101",
            CashAccountName = "Kas",
            CashBalance = 100m,
            BankAccountCode = "102",
            BankAccountName = "Bank",
            BankBalance = 0m,
            RetainedEarningsAccountCode = "301",
            RetainedEarningsAccountName = "Laba Ditahan",
        };
        Assert.True((await periods.CreatePeriodAsync(userId, request)).Success);

        // Periode Februari tidak boleh dibuka selama Januari masih terbuka.
        request.Month = 2;
        var february = await periods.CreatePeriodAsync(userId, request);

        Assert.False(february.Success);
        await using var verify = fixture.CreateDb();
        Assert.Equal(1, await verify.Periods.CountAsync(p => p.UserId == userId));
    }
}
