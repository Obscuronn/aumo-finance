namespace AumoBackend.AuInfrastructure.Services.Reports.TrialBalances;

using System.Linq.Expressions;
using AumoBackend.AuApplication.ViewModels.Reports;
using AumoBackend.AuDomain.Models;
using Microsoft.EntityFrameworkCore;

public partial class TrialBalancesService
{
    // ------------------------------------------------------------------
    // Snapshot ke tiga tabel neraca saldo
    // ------------------------------------------------------------------
    private readonly record struct SnapshotLine(string Number, string Name, decimal Debit, decimal Credit, bool IsTotal);

    public async Task SaveSnapshotAsync(string reportType, Guid userId, Period period, IReadOnlyList<TrialBalancesRow> rows)
    {
        var type = NormalizeType(reportType);

        // Snapshot post-closing hanya boleh dibuat untuk periode yang sudah ditutup.
        if (type == PostClosing && !period.IsClosed)
        {
            return;
        }

        var periodId = period.Id;
        var lines = BuildSnapshotLines(rows);

        switch (type)
        {
            case Adjusted:
                await ReplaceSnapshotAsync(
                    _db.AdjustedTrialBalance,
                    x => x.UserId == userId && x.PeriodId == periodId,
                    lines.Select(l => new AdjustedTrialBalance
                    {
                        UserId = userId,
                        PeriodId = periodId,
                        AccountNumber = l.Number,
                        AccountName = l.Name,
                        DebitBalance = l.Debit,
                        CreditBalance = l.Credit,
                        IsTotalRow = l.IsTotal,
                    }));
                break;

            case PostClosing:
                await ReplaceSnapshotAsync(
                    _db.PostClosingTrialBalance,
                    x => x.UserId == userId && x.PeriodId == periodId,
                    lines.Select(l => new PostClosingTrialBalance
                    {
                        UserId = userId,
                        PeriodId = periodId,
                        AccountNumber = l.Number,
                        AccountName = l.Name,
                        DebitBalance = l.Debit,
                        CreditBalance = l.Credit,
                        IsTotalRow = l.IsTotal,
                    }));
                break;

            default:
                await ReplaceSnapshotAsync(
                    _db.UnadjustedTrialBalance,
                    x => x.UserId == userId && x.PeriodId == periodId,
                    lines.Select(l => new UnadjustedTrialBalance
                    {
                        UserId = userId,
                        PeriodId = periodId,
                        AccountNumber = l.Number,
                        AccountName = l.Name,
                        DebitBalance = l.Debit,
                        CreditBalance = l.Credit,
                        IsTotalRow = l.IsTotal,
                    }));
                break;
        }
    }

    private static List<SnapshotLine> BuildSnapshotLines(IReadOnlyList<TrialBalancesRow> rows)
    {
        var lines = rows
            .Select(r => new SnapshotLine(
                Truncate(r.ReferenceNumber, 50),
                Truncate(r.AccountName, 255),
                Math.Round(r.Debit, 2),
                Math.Round(r.Credit, 2),
                false))
            .ToList();

        lines.Add(new SnapshotLine(
            string.Empty,
            "Total",
            Math.Round(rows.Sum(r => r.Debit), 2),
            Math.Round(rows.Sum(r => r.Credit), 2),
            true));

        return lines;
    }

    private static List<T> ToSnapshotRows<T>(Guid userId, Period period, IReadOnlyList<TrialBalancesRow> rows)
        where T : TrialBalancesRow, new()
    {
        var now = DateTimeOffset.UtcNow;

        return BuildSnapshotLines(rows)
            .Select(l => new T
            {
                UserId = userId,
                PeriodId = period.Id,
                AccountNumber = l.Number,
                AccountName = l.Name,
                DebitBalance = l.Debit,
                CreditBalance = l.Credit,
                IsTotalRow = l.IsTotal,
                CreatedAt = now,
            })
            .ToList();
    }

    private async Task ReplaceSnapshotAsync<T>(DbSet<T> set, Expression<Func<T, bool>> predicate, IEnumerable<T> fresh)
        where T : class
    {
        var old = await set.Where(predicate).ToListAsync();
        set.RemoveRange(old);
        await set.AddRangeAsync(fresh);
        await _db.SaveChangesAsync();
    }
}
