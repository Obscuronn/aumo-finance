namespace AumoBackend.Test.Integration;

using AumoBackend.AuInfrastructure.Data;
using Microsoft.EntityFrameworkCore;

public partial class ClosePeriodTests
{
    private static async Task<decimal> GetRetainedEarningsCreditAsync(
        AppDbContext db, Guid userId, Guid periodId) =>
        await db.GeneralJournals
            .Where(j => j.UserId == userId
                && j.Account.AccountName == "Retained Earnings")
            .SumAsync(j => j.Credit - j.Debit);

    private static async Task<List<(string AccountNumber, decimal Debit, decimal Credit)>> LoadSnapshotAsync(
        AppDbContext db, Guid userId, int periodId) =>
        await db.PostClosingTrialBalance
            .Where(x => x.UserId == userId && x.PeriodId == periodId && !x.IsTotalRow)
            .Select(x => new ValueTuple<string, decimal, decimal>(
                x.AccountNumber, x.DebitBalance, x.CreditBalance))
            .ToListAsync();

    private static void AssertSnapshotBalancedWithNetIncome(
        IReadOnlyList<(string AccountNumber, decimal Debit, decimal Credit)> rows,
        decimal initialRetained,
        decimal netIncome)
    {
        Assert.NotEmpty(rows);
        var totalDebit = rows.Sum(r => r.Debit);
        var totalCredit = rows.Sum(r => r.Credit);
        Assert.Equal(totalDebit, totalCredit);
        Assert.True(totalDebit >= initialRetained + netIncome);
    }
}