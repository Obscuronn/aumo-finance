namespace AumoBackend.AuInfrastructure.Services.Dashboard;

using AumoBackend.AuApplication.Interfaces;
using AumoBackend.AuApplication.ViewModels;
using AumoBackend.AuInfrastructure.Data;
using Microsoft.EntityFrameworkCore;

public partial class DashboardService : IDashboardService
{
    private readonly AppDbContext? db;
    private readonly ISelectedPeriodService _selectedPeriodService;

    public DashboardService(AppDbContext db, ISelectedPeriodService selectedPeriodService)
    {
        this.db = db;
        _selectedPeriodService = selectedPeriodService;
    }

    public async Task<DashboardDataDto> GetDashboardDataAsync(Guid userId, string period)
    {
        var activePeriod = await _selectedPeriodService.GetSelectedPeriodAsync(userId);

        int year = activePeriod?.StartDate.Year ?? DateTime.UtcNow.Year;

        DateTime monthlyStart = activePeriod?.StartDate ?? new DateTime(DateTime.UtcNow.Year, DateTime.UtcNow.Month, 1, 0, 0, 0, DateTimeKind.Utc);
        DateTime monthlyEnd = activePeriod?.EndDate ?? monthlyStart.AddMonths(1).AddDays(-1).Date.AddHours(23).AddMinutes(59).AddSeconds(59);

        DateTime annualStart = new DateTime(year, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        DateTime annualEnd = new DateTime(year, 12, 31, 23, 59, 59, DateTimeKind.Utc);

        bool isAnnual = string.Equals(period, "annual", StringComparison.OrdinalIgnoreCase);
        DateTime reqStart = isAnnual ? annualStart : monthlyStart;
        DateTime reqEnd = isAnnual ? annualEnd : monthlyEnd;
        string displayPeriodName = isAnnual ? $"Annual {year}" : activePeriod?.PeriodName ?? "Current Period";

        // Scope per tab
        var monthlyLines = await this.db.GeneralJournals
            .AsNoTracking()
            .Where(l => l.UserId == userId && l.EntryDate >= monthlyStart && l.EntryDate <= monthlyEnd)
            .Select(l => new { l.AccountId, l.Debit, l.Credit, l.EntryDate })
            .ToListAsync();

        var annualLines = await this.db.GeneralJournals
            .AsNoTracking()
            .Where(l => l.UserId == userId && l.EntryDate >= annualStart && l.EntryDate <= annualEnd)
            .Select(l => new { l.AccountId, l.Debit, l.Credit, l.EntryDate })
            .ToListAsync();

        var periodLines = isAnnual ? annualLines : monthlyLines;

        // Kumulatif
        var cumulativeLines = await this.db.GeneralJournals
            .AsNoTracking()
            .Where(l => l.UserId == userId && l.EntryDate <= reqEnd)
            .Select(l => new { l.AccountId, l.Debit, l.Credit })
            .ToListAsync();

        var cashSummary = await this.BuildCashBankSummaryAsync(userId, isAnnual, monthlyLines, annualLines, cumulativeLines);
        var pnlSummary = await this.BuildIncomeExpenseSummaryAsync(userId, periodLines);
        var positionSummary = await this.BuildLiabilitiesEquitySummaryAsync(userId, isAnnual, monthlyLines, annualLines, cumulativeLines);
        var trendData = BuildChartTrend(isAnnual, periodLines, pnlSummary.IncomeIds, pnlSummary.ExpenseAccountIds);

        return new DashboardDataDto
        {
            Success = true,
            HasPeriodSelected = activePeriod != null,
            SelectedPeriodName = displayPeriodName,
            IsPeriodClosed = activePeriod?.IsClosed ?? false,

            TotalAssets = cashSummary.TotalAssets,
            TotalCashOnHand = cashSummary.TotalCashOnHand,
            TotalBankBalance = cashSummary.TotalBankBalance,
            TotalLiabilities = positionSummary.TotalLiabilities,

            TotalAssetsMonthly = cashSummary.TotalAssetsMonthly,
            TotalAssetsAnnual = cashSummary.TotalAssetsAnnual,
            TotalCashOnHandMonthly = cashSummary.TotalCashOnHandMonthly,
            TotalCashOnHandAnnual = cashSummary.TotalCashOnHandAnnual,
            TotalBankBalanceMonthly = cashSummary.TotalBankBalanceMonthly,
            TotalBankBalanceAnnual = cashSummary.TotalBankBalanceAnnual,
            TotalLiabilitiesMonthly = positionSummary.TotalLiabilitiesMonthly,
            TotalLiabilitiesAnnual = positionSummary.TotalLiabilitiesAnnual,

            TotalAssetsCumulative = cashSummary.TotalAssetsCumulative,
            TotalCashOnHandCumulative = cashSummary.TotalCashOnHandCumulative,
            TotalBankBalanceCumulative = cashSummary.TotalBankBalanceCumulative,
            TotalLiabilitiesCumulative = positionSummary.TotalLiabilitiesCumulative,

            TotalEquity = positionSummary.TotalEquity,
            TotalRevenue = pnlSummary.TotalRevenue,
            TotalExpenses = pnlSummary.TotalExpenses,
            NetIncome = pnlSummary.NetIncome,

            CashAccounts = cashSummary.ActiveCashBreakdown.Where(x => !x.IsBank).ToList(),
            BankAccounts = cashSummary.ActiveCashBreakdown.Where(x => x.IsBank).ToList(),
            CashAccountsMonthly = cashSummary.MonthlyCashBreakdown.Where(x => !x.IsBank).ToList(),
            BankAccountsMonthly = cashSummary.MonthlyCashBreakdown.Where(x => x.IsBank).ToList(),
            CashAccountsAnnual = cashSummary.AnnualCashBreakdown.Where(x => !x.IsBank).ToList(),
            BankAccountsAnnual = cashSummary.AnnualCashBreakdown.Where(x => x.IsBank).ToList(),

            ExpenseAccountsList = pnlSummary.ExpenseBreakdown,
            ChartTrend = trendData,
            RecentEntries = new List<AumoBackend.AuApplication.ViewModels.RecentActivityDto>(),
        };
    }
}
