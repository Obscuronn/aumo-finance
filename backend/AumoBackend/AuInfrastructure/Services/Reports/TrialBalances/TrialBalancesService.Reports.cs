namespace AumoBackend.AuInfrastructure.Services.Reports.TrialBalances;

using AumoBackend.AuApplication.ViewModels.Reports;
using AumoBackend.AuDomain.Models;

public partial class TrialBalancesService
{
    public async Task<List<UnadjustedTrialBalanceRow>> BuildUnadjustedTrialBalanceAsync(Guid userId, Period period)
    {
        var rows = await BuildTrialBalancesRowsAsync(userId, period, false, Unadjusted);
        await SaveSnapshotAsync(Unadjusted, userId, period, rows);
        return ToSnapshotRows<UnadjustedTrialBalanceRow>(userId, period, rows);
    }

    public async Task<List<AdjustedTrialBalanceRow>> BuildAdjustedTrialBalanceAsync(Guid userId, Period period)
    {
        var rows = await BuildTrialBalancesRowsAsync(userId, period, true, Adjusted);
        await SaveSnapshotAsync(Adjusted, userId, period, rows);
        return ToSnapshotRows<AdjustedTrialBalanceRow>(userId, period, rows);
    }

    public async Task<List<PostClosingTrialBalanceRow>> BuildPostClosingTrialBalanceAsync(Guid userId, Period period)
    {
        // Proteksi Opsi 2: Mengembalikan list kosong jika periode belum ditutup
        if (period == null || !period.IsClosed)
        {
            return new List<PostClosingTrialBalanceRow>();
        }

        var rows = await BuildTrialBalancesRowsAsync(userId, period, true, PostClosing);
        await SaveSnapshotAsync(PostClosing, userId, period, rows);
        return ToSnapshotRows<PostClosingTrialBalanceRow>(userId, period, rows);
    }
}
