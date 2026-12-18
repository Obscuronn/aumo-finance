namespace AumoBackend.AuInfrastructure.Services.Reports.TrialBalances;

using AumoBackend.AuApplication.Interfaces;
using AumoBackend.AuDomain.Models;
using AumoBackend.AuInfrastructure.Data;
using Microsoft.EntityFrameworkCore;

public partial class TrialBalancesService : ITrialBalancesService
{
    private const string Unadjusted = "unadjusted";
    private const string Adjusted = "adjusted";
    private const string PostClosing = "post-closing";

    private readonly AppDbContext _db;
    private readonly ISelectedPeriodService _selectedPeriodService;

    public TrialBalancesService(AppDbContext db, ISelectedPeriodService selectedPeriodService)
    {
        _db = db;
        _selectedPeriodService = selectedPeriodService;
    }

    public async Task<Period?> ResolveSelectedPeriodAsync(Guid userId)
    {
        var selected = await _db.Periods.AsNoTracking().FirstOrDefaultAsync(x => x.UserId == userId && x.IsSelected);
        if (selected != null)
        {
            return selected;
        }

        var helper = await _selectedPeriodService.GetSelectedPeriodAsync(userId);
        if (helper == null)
        {
            return null;
        }

        return await _db.Periods.AsNoTracking().FirstOrDefaultAsync(x => x.Id == helper.Id && x.UserId == userId);
    }

    private static string NormalizeType(string? reportType)
    {
        var type = (reportType ?? Unadjusted).Trim().ToLowerInvariant().Replace('_', '-');
        return type switch
        {
            Adjusted => Adjusted,
            PostClosing or "postclosing" => PostClosing,
            _ => Unadjusted,
        };
    }

    private static bool IsRetainedEarnings(string? role)
        => string.Equals(role, "RetainedEarnings", StringComparison.OrdinalIgnoreCase);

    private static bool IsTemporaryType(string? type)
        => !string.IsNullOrEmpty(type) && Enum.TryParse<AumoBackend.AuDomain.Models.AccountClassification>(type, true, out var __cls) && AccountClassificationHelper.IsTemporary(__cls);

    private static string Truncate(string? value, int max)
    {
        value ??= string.Empty;
        return value.Length <= max ? value : value[..max];
    }
}
