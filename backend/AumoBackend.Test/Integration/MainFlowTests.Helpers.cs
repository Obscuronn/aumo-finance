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

[Collection(PostgresCollection.Name)]
public partial class MainFlowTests(PostgresFixture fixture)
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
}