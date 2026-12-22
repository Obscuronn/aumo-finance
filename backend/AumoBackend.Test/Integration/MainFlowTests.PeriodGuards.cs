namespace AumoBackend.Test.Integration;

using AumoBackend.AuInfrastructure.Services.Periods;
using Microsoft.EntityFrameworkCore;

public partial class MainFlowTests
{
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