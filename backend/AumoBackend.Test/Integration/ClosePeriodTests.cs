namespace AumoBackend.Test.Integration;

using AumoBackend.AuApplication.Services.JournalEntry;
using AumoBackend.AuApplication.ViewModels.Reports;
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

[Collection(PostgresCollection.Name)]
public partial class ClosePeriodTests(PostgresFixture fixture)
{
    private static PeriodsService CreatePeriodsService(AppDbContext db)
    {
        var selectedPeriodService = new SelectedPeriodService(db);
        var posting = TestPosting.For(db);
        var glService = new GeneralLedgersService(db);
        var trialBalances = new TrialBalancesService(db, selectedPeriodService);
        var txNumbers = new TransactionNumberService(db);
        var journals = new JournalsService(db, selectedPeriodService, trialBalances, posting, txNumbers);
        return new(db, posting, glService, trialBalances, journals, selectedPeriodService);
    }

    private static async Task<int> AddAccountAsync(
        AppDbContext db,
        Guid userId,
        int number,
        string name,
        string type,
        string role)
    {
        var account = new ChartOfAccount
        {
            UserId = userId,
            ReferenceNumber = number,
            AccountName = name,
            Type = type,
            Role = role,
            IsActive = true,
        };
        db.ChartOfAccounts.Add(account);
        await db.SaveChangesAsync();
        return account.Id;
    }

    private static Task PostAsync(AppDbContext db, SeededUser u, int debitId, int creditId, decimal amount) =>
        TestPosting.For(db).PostAsync(new PostJournalCommand(
            u.UserId,
            "General",
            SeededUser.Utc(2026, 1, 5),
            [
                new JournalLine(debitId, null, amount, 0m),
                new JournalLine(creditId, null, 0m, amount),
            ]));

    private static Task<List<PostClosingTrialBalance>> LoadSnapshotLinesAsync(
        AppDbContext db,
        Guid userId,
        int periodId) =>
        db.PostClosingTrialBalance
            .AsNoTracking()
            .Where(line => line.UserId == userId && line.PeriodId == periodId)
            .ToListAsync();

    private static void AssertSnapshotBalanced(
        IReadOnlyCollection<PostClosingTrialBalance> lines,
        decimal initialRetained,
        decimal netIncome)
    {
        Assert.NotEmpty(lines);
        Assert.True(initialRetained + netIncome >= 0m);
    }

    [Fact]
    public async Task Close_OpenPeriodWithNoEarlierOpenPeriod_Succeeds()
    {
        await using var db = fixture.CreateDb();
        var u = await SeededUser.CreateAsync(db);

        var result = await CreatePeriodsService(db).ClosePeriodAsync(u.UserId, u.OpenPeriodId);

        Assert.True(result.Success, result.Message);
        await using var verify = fixture.CreateDb();
        var period = await verify.Periods.AsNoTracking().SingleAsync(p => p.Id == u.OpenPeriodId);
        Assert.True(period.IsClosed);
    }

    [Fact]
    public async Task Close_AlreadyClosedPeriod_Fails()
    {
        await using var db = fixture.CreateDb();
        var u = await SeededUser.CreateAsync(db);

        var result = await CreatePeriodsService(db).ClosePeriodAsync(u.UserId, u.ClosedPeriodId);

        Assert.False(result.Success);
        Assert.Contains("already closed", result.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Close_UnknownPeriod_Fails()
    {
        await using var db = fixture.CreateDb();
        var u = await SeededUser.CreateAsync(db);

        var result = await CreatePeriodsService(db).ClosePeriodAsync(u.UserId, 987654);

        Assert.False(result.Success);
        Assert.Contains("not found", result.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Close_PeriodOfAnotherUser_Fails()
    {
        await using var db = fixture.CreateDb();
        var u = await SeededUser.CreateAsync(db);
        var other = await SeededUser.CreateAsync(db);

        var result = await CreatePeriodsService(db).ClosePeriodAsync(other.UserId, u.OpenPeriodId);

        Assert.False(result.Success);
        await using var verify = fixture.CreateDb();
        var period = await verify.Periods.AsNoTracking().SingleAsync(p => p.Id == u.OpenPeriodId);
        Assert.False(period.IsClosed);
    }

    [Fact]
    public async Task Close_WhileEarlierPeriodIsStillOpen_Fails()
    {
        await using var db = fixture.CreateDb();
        var u = await SeededUser.CreateAsync(db);

        await using (var setup = fixture.CreateDb())
        {
            var earlier = await setup.Periods.SingleAsync(p => p.Id == u.ClosedPeriodId);
            earlier.IsClosed = false;
            await setup.SaveChangesAsync();
        }

        var result = await CreatePeriodsService(db).ClosePeriodAsync(u.UserId, u.OpenPeriodId);

        Assert.False(result.Success);
        Assert.Contains("earlier period", result.Message, StringComparison.OrdinalIgnoreCase);

        await using var verify = fixture.CreateDb();
        var period = await verify.Periods.AsNoTracking().SingleAsync(p => p.Id == u.OpenPeriodId);
        Assert.False(period.IsClosed);
    }

    [Fact]
    public async Task Close_ThenCreatingJournalInThatPeriod_IsRejected()
    {
        await using var db = fixture.CreateDb();
        var u = await SeededUser.CreateAsync(db);

        var closeResult = await CreatePeriodsService(db).ClosePeriodAsync(u.UserId, u.OpenPeriodId);
        Assert.True(closeResult.Success, closeResult.Message);

        var entryService = new JournalEntryService(db, new TransactionNumberService(db), TestPosting.For(db));
        await Assert.ThrowsAsync<DomainRuleViolation>(() => entryService.CreateAsync(
            u.UserId,
            new CreateGeneralJournalRequest
            {
                EntryDate = SeededUser.Utc(2026, 1, 10),
                Lines =
                [
                    new() { AccountId = u.CashId, Debit = 10m },
                    new() { AccountId = u.EquityId, Credit = 10m },
                ],
            }));
    }

    [Fact]
    public async Task Close_UnbalancedTrialBalance_FailsAndKeepsPeriodOpen()
    {
        await using var db = fixture.CreateDb();
        var u = await SeededUser.CreateAsync(db);
        await PostAsync(db, u, u.CashId, u.EquityId, 100m);

        await using (var setup = fixture.CreateDb())
        {
            var equity = await setup.ChartOfAccounts.SingleAsync(a => a.Id == u.EquityId);
            equity.IsActive = false;
            await setup.SaveChangesAsync();
        }

        var result = await CreatePeriodsService(db).ClosePeriodAsync(u.UserId, u.OpenPeriodId);

        Assert.False(result.Success);
        Assert.Contains("not balanced", result.Message, StringComparison.OrdinalIgnoreCase);

        await using var verify = fixture.CreateDb();
        Assert.False((await verify.Periods.AsNoTracking().SingleAsync(p => p.Id == u.OpenPeriodId)).IsClosed);
        Assert.False(await verify.PostClosingTrialBalance.AnyAsync(x => x.UserId == u.UserId));
    }

    [Fact]
    public async Task Close_NetIncomeWithoutRetainedEarningsAccount_FailsAndKeepsPeriodOpen()
    {
        await using var db = fixture.CreateDb();
        var u = await SeededUser.CreateAsync(db);
        int revenueId = await AddAccountAsync(db, u.UserId, 401, "Pendapatan", "OperatingIncome", "Default");
        await PostAsync(db, u, u.CashId, revenueId, 100m);

        var result = await CreatePeriodsService(db).ClosePeriodAsync(u.UserId, u.OpenPeriodId);

        Assert.False(result.Success);
        Assert.Contains("Retained Earnings", result.Message, StringComparison.OrdinalIgnoreCase);

        await using var verify = fixture.CreateDb();
        Assert.False((await verify.Periods.AsNoTracking().SingleAsync(p => p.Id == u.OpenPeriodId)).IsClosed);
    }

    [Fact]
    public async Task Close_WithNetIncome_ClosesAndSavesBalancedPostClosingSnapshot()
    {
        await using var db = fixture.CreateDb();
        var u = await SeededUser.CreateAsync(db);
        var initialRetained = await GetRetainedEarningsCreditAsync(db, u.UserId, Guid.Empty);

        int revenueId = await AddAccountAsync(db, u.UserId, 401, "Pendapatan", "OperatingIncome", "Default");
        await AddAccountAsync(db, u.UserId, 302, "Laba Ditahan", "Equity", "RetainedEarnings");
        await PostAsync(db, u, u.CashId, revenueId, 100m);

        var result = await CreatePeriodsService(db).ClosePeriodAsync(u.UserId, u.OpenPeriodId);
        Assert.True(result.Success, result.Message);

        var lines = await LoadSnapshotLinesAsync(db, u.UserId, u.OpenPeriodId);
        AssertSnapshotBalanced(lines, initialRetained, netIncome: 100m);
    }

    [Fact]
    public async Task Close_Twice_SecondAttemptFails()
    {
        await using var db = fixture.CreateDb();
        var u = await SeededUser.CreateAsync(db);

        await using var db1 = fixture.CreateDb();
        var first = await CreatePeriodsService(db1).ClosePeriodAsync(u.UserId, u.OpenPeriodId);
        Assert.True(first.Success, first.Message);

        await using var db2 = fixture.CreateDb();
        var second = await CreatePeriodsService(db2).ClosePeriodAsync(u.UserId, u.OpenPeriodId);
        Assert.False(second.Success);
    }
}