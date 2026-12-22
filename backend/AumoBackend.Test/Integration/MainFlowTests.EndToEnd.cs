namespace AumoBackend.Test.Integration;

using System.Text;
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
        Assert.NotNull(opened.PeriodId);
        int periodId = opened.PeriodId.Value;

        var selected = await periods.SelectPeriodAsync(userId, periodId);
        Assert.True(selected is { Success: true }, selected?.Message);

        var (kasId, pendapatanId, bebanId) = await SeedAccountsAsync(db, userId);
        await PostAsync(db, userId, SeededUser.Utc(2026, 1, 10), kasId, pendapatanId, 800m);
        await PostAsync(db, userId, SeededUser.Utc(2026, 1, 15), bebanId, kasId, 300m);

        await AssertLedgerBalancedAsync(db, userId, periodId);

        var diagBeforeClose = await BuildCloseDiagnosticsAsync(db, userId, periodId);
        var closed = await periods.ClosePeriodAsync(userId, periodId);

        Assert.True(
            closed.Success,
            $"ClosePeriodAsync gagal (userId={userId}, periodId={periodId}): {closed.Message}{Environment.NewLine}{diagBeforeClose}");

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

    private static async Task<string> BuildCloseDiagnosticsAsync<TDbContext>(
        TDbContext db,
        Guid userId,
        int periodId)
        where TDbContext : DbContext
    {
        var sb = new StringBuilder();
        sb.AppendLine($"--- DIAG userId={userId} periodId={periodId} ---");

        var accounts = await db.Set<ChartOfAccount>()
            .AsNoTracking()
            .Where(a => a.UserId == userId)
            .OrderBy(a => a.ReferenceNumber)
            .Select(a => new { a.Id, a.ReferenceNumber, a.AccountName, a.Type, a.Role, a.IsActive })
            .ToListAsync();

        foreach (var a in accounts)
        {
            sb.AppendLine($"  Acc [{a.Id}] {a.ReferenceNumber} {a.AccountName} Type={a.Type} Role={a.Role} Active={a.IsActive}");
        }

        var journals = await db.Set<GeneralJournal>()
            .AsNoTracking()
            .Where(j => j.UserId == userId)
            .OrderBy(j => j.EntryDate)
            .Select(j => new { j.AccountId, j.JournalType, j.EntryDate, j.Debit, j.Credit })
            .ToListAsync();

        sb.AppendLine($"Journals ({journals.Count}):");
        foreach (var j in journals)
        {
            sb.AppendLine($"  Acc={j.AccountId} Type={j.JournalType} Date={j.EntryDate:O} D={j.Debit} C={j.Credit}");
        }

        sb.AppendLine($"Sum D={journals.Sum(x => x.Debit)} C={journals.Sum(x => x.Credit)}");
        return sb.ToString();
    }
}
