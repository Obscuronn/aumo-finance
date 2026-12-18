using System.Globalization;

namespace AumoBackend.AuInfrastructure.Services.Dashboard;

using AumoBackend.AuApplication.ViewModels;
using Microsoft.EntityFrameworkCore;

public partial class DashboardService
{
    private sealed record CashBankSummary(
        List<CashAccountItemDto> MonthlyCashBreakdown,
        List<CashAccountItemDto> AnnualCashBreakdown,
        List<CashAccountItemDto> ActiveCashBreakdown,
        decimal TotalCashOnHandMonthly,
        decimal TotalBankBalanceMonthly,
        decimal TotalAssetsMonthly,
        decimal TotalCashOnHandAnnual,
        decimal TotalBankBalanceAnnual,
        decimal TotalAssetsAnnual,
        decimal TotalCashOnHand,
        decimal TotalBankBalance,
        decimal TotalAssets,
        decimal TotalAssetsCumulative,
        decimal TotalCashOnHandCumulative,
        decimal TotalBankBalanceCumulative);

    private async Task<CashBankSummary> BuildCashBankSummaryAsync<TLine>(
        Guid userId,
        bool isAnnual,
        List<TLine> monthlyLines,
        List<TLine> annualLines,
        IEnumerable<dynamic> cumulativeLines)
        where TLine : class
    {
        var cashBankAccounts = await this.db.ChartOfAccounts
            .Where(a => a.UserId == userId && a.IsActive && a.Role == "CashAndEquivalents")
            .OrderBy(a => a.ReferenceNumber)
            .Select(a => new { a.Id, a.ReferenceNumber, a.AccountName })
            .ToListAsync();

        var monthlyItems = monthlyLines.Cast<dynamic>().ToList();
        var annualItems = annualLines.Cast<dynamic>().ToList();
        var cumulativeItems = cumulativeLines.ToList();

        List<CashAccountItemDto> MapBreakdown(List<dynamic> source) =>
            cashBankAccounts.Select(a =>
            {
                decimal bal = source.Where(l => (int)l.AccountId == a.Id).Sum(l => (decimal)l.Debit - (decimal)l.Credit);
                bool isBank = a.AccountName.Contains("Bank", StringComparison.OrdinalIgnoreCase)
                              || a.AccountName.Contains("Rekening", StringComparison.OrdinalIgnoreCase);
                return new CashAccountItemDto
                {
                    AccountId = a.Id.ToString(CultureInfo.InvariantCulture),
                    ReferenceNumber = a.ReferenceNumber.ToString(CultureInfo.InvariantCulture),
                    AccountName = a.AccountName,
                    Balance = bal,
                    IsBank = isBank,
                };
            }).ToList();

        var monthlyCashBreakdown = MapBreakdown(monthlyItems);
        var annualCashBreakdown = MapBreakdown(annualItems);
        var cumulativeCashBreakdown = MapBreakdown(cumulativeItems);

        var totalCashOnHandMonthly = monthlyCashBreakdown.Where(x => !x.IsBank).Sum(x => x.Balance);
        var totalBankBalanceMonthly = monthlyCashBreakdown.Where(x => x.IsBank).Sum(x => x.Balance);
        var totalAssetsMonthly = monthlyCashBreakdown.Sum(x => x.Balance);

        var totalCashOnHandAnnual = annualCashBreakdown.Where(x => !x.IsBank).Sum(x => x.Balance);
        var totalBankBalanceAnnual = annualCashBreakdown.Where(x => x.IsBank).Sum(x => x.Balance);
        var totalAssetsAnnual = annualCashBreakdown.Sum(x => x.Balance);

        return new CashBankSummary(
            monthlyCashBreakdown,
            annualCashBreakdown,
            isAnnual ? annualCashBreakdown : monthlyCashBreakdown,
            totalCashOnHandMonthly,
            totalBankBalanceMonthly,
            totalAssetsMonthly,
            totalCashOnHandAnnual,
            totalBankBalanceAnnual,
            totalAssetsAnnual,
            isAnnual ? totalCashOnHandAnnual : totalCashOnHandMonthly,
            isAnnual ? totalBankBalanceAnnual : totalBankBalanceMonthly,
            isAnnual ? totalAssetsAnnual : totalAssetsMonthly,
            cumulativeCashBreakdown.Sum(x => x.Balance),
            cumulativeCashBreakdown.Where(x => !x.IsBank).Sum(x => x.Balance),
            cumulativeCashBreakdown.Where(x => x.IsBank).Sum(x => x.Balance));
    }
}
