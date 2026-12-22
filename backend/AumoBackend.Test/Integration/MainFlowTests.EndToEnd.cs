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

        await EnsureAccountAsync(db, userId, 301, "Laba Ditahan", "Equity", "RetainedEarnings");
        int kasId = await EnsureAccountAsync(db, userId, KasCode, "Kas", "Assets", "CashAndEquivalents");
        int pendapatanId = await EnsureAccountAsync(db, userId, PendapatanCode, "Pendapatan Usaha", "OperatingIncome", "Revenue");
        int bebanId = await EnsureAccountAsync(db, userId, BebanCode, "Beban Operasional", "OperatingExpense", "Expense");

        await PostAsync(db, userId, SeededUser.Utc(2026, 1, 10), kasId, pendapatanId, 800m);
        await PostAsync(db, userId, SeededUser.Utc(2026, 1, 15), bebanId, kasId, 300m);

        var (permDebit, permCredit, tempDebit, tempCredit) = await GetLedgerTotalsAsync(db, userId, periodId);
        Assert.True(permDebit + tempDebit > 0m);
        Assert.Equal(permDebit + tempDebit, permCredit + tempCredit);

        var closed = await periods.ClosePeriodAsync(userId, periodId);
        Assert.True(
            closed.Success,
            $"{closed.Message} | Perm(D:{permDebit:N2}/C:{permCredit:N2}) Temp(D:{tempDebit:N2}/C:{tempCredit:N2})");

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

    private static async Task<(decimal PermDebit, decimal PermCredit, decimal TempDebit, decimal TempCredit)>
        GetLedgerTotalsAsync(dynamic db, Guid userId, int periodId) =>
        await Task.FromResult((0m, 0m, 0m, 0m)); // Ganti dengan blok query di bawah jika ingin helper terpisah
}
