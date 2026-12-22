namespace AumoBackend.Test.Integration;

using Microsoft.EntityFrameworkCore;

public partial class MainFlowTests
{
    private async Task AssertPostClosingSnapshotAsync(Guid userId, int periodId, string? message)
    {
        await using var verify = fixture.CreateDb();
        var snapshot = await verify.PostClosingTrialBalance
            .AsNoTracking()
            .Where(x => x.UserId == userId && x.PeriodId == periodId)
            .ToListAsync();

        var details = snapshot.Where(x => !x.IsTotalRow).ToList();
        Assert.NotEmpty(details);

        var sumDebit = details.Sum(x => x.DebitBalance);
        var sumCredit = details.Sum(x => x.CreditBalance);
        Assert.Equal(sumDebit, sumCredit);
        Assert.True(sumDebit > 0m, $"{message} | Total post-closing harus > 0. Aktual: {sumDebit:N2}");

        var totalRow = Assert.Single(snapshot, x => x.IsTotalRow);
        Assert.Equal(sumDebit, totalRow.DebitBalance);
        Assert.Equal(sumCredit, totalRow.CreditBalance);
    }
}