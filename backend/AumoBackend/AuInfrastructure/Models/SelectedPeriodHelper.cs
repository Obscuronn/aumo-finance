using AumoBackend.AuDomain.Helpers;
using AumoBackend.AuDomain.Models;
using AumoBackend.AuInfrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace AumoBackend.AuInfrastructure.Persistence;

public static class SelectedPeriodStore
{
    public static async Task<Period?> GetSelectedPeriodAsync(AppDbContext db, Guid userId)
    {
        if (db == null || userId == Guid.Empty)
            return null;

        return await db.Periods
            .AsNoTracking()
            .FirstOrDefaultAsync(p => p.UserId == userId && p.IsSelected);
    }

    public static async Task SelectPeriodAsync(AppDbContext db, Guid userId, int periodId)
    {
        if (db == null || userId == Guid.Empty)
            return;

        var userPeriods = await db.Periods
            .Where(p => p.UserId == userId)
            .ToListAsync();

        PeriodSelectionRules.ApplySelection(userPeriods, periodId);
        await db.SaveChangesAsync();
    }

    public static async Task ClearSelectionAsync(AppDbContext db, Guid userId)
    {
        if (db == null || userId == Guid.Empty)
            return;

        await db.Periods
            .Where(p => p.UserId == userId && p.IsSelected)
            .ExecuteUpdateAsync(s => s.SetProperty(p => p.IsSelected, false));
    }
}