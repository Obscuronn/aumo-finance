using AumoBackend.AuApplication.Interfaces;
using AumoBackend.AuDomain.Models;
using AumoBackend.AuInfrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace AumoBackend.AuInfrastructure.Persistence;

public sealed class SelectedPeriodService(AppDbContext db) : ISelectedPeriodService
{
    public async Task<Period?> GetSelectedPeriodAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        if (userId == Guid.Empty)
        {
            return null;
        }

        return await db.Periods
            .AsNoTracking()
            .FirstOrDefaultAsync(p => p.UserId == userId && p.IsSelected, cancellationToken);
    }

    public async Task SelectPeriodAsync(Guid userId, int periodId, CancellationToken cancellationToken = default)
    {
        if (userId == Guid.Empty)
        {
            return;
        }

        var userPeriods = await db.Periods
            .Where(p => p.UserId == userId)
            .ToListAsync(cancellationToken);

        foreach (var period in userPeriods)
        {
            period.IsSelected = period.Id == periodId;
        }

        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task ClearSelectionAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        if (userId == Guid.Empty)
        {
            return;
        }

        await db.Periods
            .Where(p => p.UserId == userId && p.IsSelected)
            .ExecuteUpdateAsync(s => s.SetProperty(p => p.IsSelected, false), cancellationToken);
    }
}
