namespace AumoBackend.Test.Integration;

using AumoBackend.AuDomain.Models;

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
        Assert.NotNull(opened.PeriodId);
        int periodId = opened.PeriodId.Value;

        var selected = await periods.SelectPeriodAsync(userId, periodId);
        Assert.True(selected is { Success: true }, selected?.Message);

        var (kasId, pendapatanId, bebanId) = await SeedAccountsAsync(db, userId);
        await PostAsync(db, userId, SeededUser.Utc(2026, 1, 10), kasId, pendapatanId, 800m);
        await PostAsync(db, userId, SeededUser.Utc(2026, 1, 15), bebanId, kasId, 300m);

        await AssertLedgerBalancedAsync(db, userId, periodId);
        await AssertPreCloseTotalsAsync(db, userId, periodId, expectedOpening: 1500m, expectedNetIncome: 500m);

        var closed = await periods.ClosePeriodAsync(userId, periodId);
        Assert.True(
            closed.Success,
            $"ClosePeriodAsync gagal (userId={userId}, periodId={periodId}): {closed.Message}");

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
}
