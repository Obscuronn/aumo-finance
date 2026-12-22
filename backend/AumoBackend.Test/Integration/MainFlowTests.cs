namespace AumoBackend.Test.Integration;

using AumoBackend.AuApplication.Services.JournalEntry;
using AumoBackend.AuDomain.Domain;
using AumoBackend.AuDomain.Models;
using AumoBackend.AuInfrastructure.Data;
using AumoBackend.AuInfrastructure.Persistence;
using AumoBackend.AuInfrastructure.Services.JournalEntry;
using AumoBackend.AuInfrastructure.Services.Periods;
using AumoBackend.AuInfrastructure.Services.Reports.GeneralLedgers;
using AumoBackend.AuInfrastructure.Services.Reports.Journals;
using AumoBackend.AuInfrastructure.Services.Reports.TrialBalances;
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
        var selectedPeriodService = new SelectedPeriodService(db);
        var posting = TestPosting.For(db);
        var glService = new GeneralLedgersService(db);
        var trialBalances = new TrialBalancesService(db, selectedPeriodService);
        var journals = new JournalsService(db, selectedPeriodService, trialBalances, posting, new TransactionNumberService(db));
        return new(db, posting, glService, trialBalances, journals, selectedPeriodService);
    }

    private static async Task<int> EnsureAccountAsync(
        AppDbContext db,
        Guid userId,
        int referenceNumber,
        string accountName,
        string type,
        string role = "Default")
    {
        var existing = await db.ChartOfAccounts
            .Where(a => a.UserId == userId && a.ReferenceNumber == referenceNumber)
            .FirstOrDefaultAsync();

        if (existing is not null)
        {
            if (!string.Equals(existing.Role, role, StringComparison.Ordinal) && role != "Default")
            {
                existing.Role = role;
                await db.SaveChangesAsync();
            }

            return existing.Id;
        }

        var account = new ChartOfAccount
        {
            UserId = userId,
            ReferenceNumber = referenceNumber,
            AccountName = accountName,
            Type = type,
            Role = role,
            IsActive = true,
        };

        db.ChartOfAccounts.Add(account);
        await db.SaveChangesAsync();
        return account.Id;
    }

    private static Task PostAsync(AppDbContext db, Guid userId, DateTime date, int debitId, int creditId, decimal amount) =>
        TestPosting.For(db).PostAsync(new PostJournalCommand(
            userId,
            "General",
            date,
            [
                new JournalLine(debitId, null, amount, 0m),
                new JournalLine(creditId, null, 0m, amount),
            ]));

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

        // Pastikan akun Laba Ditahan (301) memiliki role yang konsisten jika sudah dibuat.
        await EnsureAccountAsync(db, userId, 301, "Laba Ditahan", "Equity", "RetainedEarnings");

        // 2. Catat jurnal: penjualan tunai 800 dan beban 300 (laba bersih 500).
        int kasId = await EnsureAccountAsync(db, userId, KasCode, "Kas", "Assets", "CashAndEquivalents");
        int pendapatanId = await EnsureAccountAsync(db, userId, PendapatanCode, "Pendapatan Usaha", "OperatingIncome", "Revenue");
        int bebanId = await EnsureAccountAsync(db, userId, BebanCode, "Beban Operasional", "OperatingExpense", "Expense");

        await PostAsync(db, userId, SeededUser.Utc(2026, 1, 10), kasId, pendapatanId, 800m);
        await PostAsync(db, userId, SeededUser.Utc(2026, 1, 15), bebanId, kasId, 300m);

        // 3. Cek buku besar & neraca saldo sebelum tutup buku.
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

        // 4. Tutup periode Januari 2026.
        var closed = await periods.ClosePeriodAsync(userId, periodId);
        if (!closed.Success)
        {
            await using var diagDb = fixture.CreateDb();
            var diagRows = await diagDb.PostClosingTrialBalance
                .AsNoTracking()
                .Where(x => x.UserId == userId && x.PeriodId == periodId)
                .ToListAsync();

            var summary = string.Join(" | ", diagRows.Select(r =>
                $"D={r.DebitBalance:N2}, C={r.CreditBalance:N2}, TotalRow={r.IsTotalRow}"));

            Assert.Fail($"{closed.Message} | Snapshot: [{summary}]");
        }

        // 5. Verifikasi snapshot post-closing trial balance tersimpan, non-kosong, dan seimbang.
        await using var verify = fixture.CreateDb();
        var postCloseSnapshot = await verify.PostClosingTrialBalance
            .AsNoTracking()
            .Where(x => x.UserId == userId && x.PeriodId == periodId)
            .ToListAsync();

        Assert.NotEmpty(postCloseSnapshot);

        var detailRows = postCloseSnapshot.Where(x => !x.IsTotalRow).ToList();
        Assert.NotEmpty(detailRows);

        var sumDebit = detailRows.Sum(x => x.DebitBalance);
        var sumCredit = detailRows.Sum(x => x.CreditBalance);

        Assert.True(sumDebit > 0m, $"Total debit post-closing tidak boleh 0. Aktual: {sumDebit:N2}");
        Assert.Equal(sumDebit, sumCredit);

        var totalRow = Assert.Single(postCloseSnapshot, x => x.IsTotalRow);
        Assert.Equal(sumDebit, totalRow.DebitBalance);
        Assert.Equal(sumCredit, totalRow.CreditBalance);
        Assert.Equal(totalRow.DebitBalance, totalRow.CreditBalance);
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