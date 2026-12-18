using System.Globalization;

namespace AumoBackend.AuInfrastructure.Services.Dashboard;

using AumoBackend.AuApplication.ViewModels;
using Microsoft.EntityFrameworkCore;

public partial class DashboardService
{
    private sealed record IncomeExpenseSummary(
        List<int> IncomeIds,
        List<int> ExpenseAccountIds,
        List<ExpenseAccountItemDto> ExpenseBreakdown,
        decimal TotalRevenue,
        decimal TotalExpenses,
        decimal NetIncome);

    private sealed record LiabilitiesEquitySummary(
        decimal TotalLiabilitiesMonthly,
        decimal TotalLiabilitiesAnnual,
        decimal TotalLiabilities,
        decimal TotalLiabilitiesCumulative,
        decimal TotalEquity);

    private async Task<IncomeExpenseSummary> BuildIncomeExpenseSummaryAsync<TLine>(Guid userId, List<TLine> periodLines)
        where TLine : class
    {
        var items = periodLines.Cast<dynamic>().ToList();

        var incomeTypes = new[] { "OperatingIncome", "Income", "Revenue" };
        var incomeIds = await this.db.ChartOfAccounts
            .Where(a => a.UserId == userId && a.IsActive && incomeTypes.Contains(a.Type))
            .Select(a => a.Id)
            .ToListAsync();

        var totalIncome = items
            .Where(l => incomeIds.Contains((int)l.AccountId))
            .Sum(l => (decimal)l.Credit - (decimal)l.Debit);

        var expenseTypes = new[] { "OperatingExpenses", "Expense", "Expenses" };
        var expenseAccountsMeta = await this.db.ChartOfAccounts
            .Where(a => a.UserId == userId && a.IsActive && expenseTypes.Contains(a.Type))
            .OrderBy(a => a.ReferenceNumber)
            .Select(a => new { a.Id, a.ReferenceNumber, a.AccountName })
            .ToListAsync();

        var expenseBreakdown = expenseAccountsMeta
            .Select(a => new ExpenseAccountItemDto
            {
                AccountId = a.Id.ToString(CultureInfo.InvariantCulture),
                ReferenceNumber = a.ReferenceNumber.ToString(CultureInfo.InvariantCulture),
                AccountName = a.AccountName,
                Balance = items
                    .Where(l => (int)l.AccountId == a.Id)
                    .Sum(l => (decimal)l.Debit - (decimal)l.Credit),
            })
            .Where(a => a.Balance != 0)
            .ToList();

        var totalExpense = expenseBreakdown.Where(x => x.Balance > 0).Sum(x => x.Balance);
        var netIncome = totalIncome - totalExpense;

        return new IncomeExpenseSummary(
            incomeIds,
            expenseAccountsMeta.Select(e => e.Id).ToList(),
            expenseBreakdown,
            totalIncome,
            totalExpense,
            netIncome);
    }

    private async Task<LiabilitiesEquitySummary> BuildLiabilitiesEquitySummaryAsync<TLine>(
        Guid userId,
        bool isAnnual,
        List<TLine> monthlyLines,
        List<TLine> annualLines,
        IEnumerable<dynamic> cumulativeLines)
        where TLine : class
    {
        var monthlyItems = monthlyLines.Cast<dynamic>().ToList();
        var annualItems = annualLines.Cast<dynamic>().ToList();
        var cumulativeItems = cumulativeLines.ToList();

        var liabilityTypes = new[] { "Liabilities", "Liability" };
        var liabilityIds = await this.db.ChartOfAccounts
            .Where(a => a.UserId == userId && a.IsActive && liabilityTypes.Contains(a.Type))
            .Select(a => a.Id)
            .ToListAsync();

        var totalLiabilitiesMonthly = monthlyItems
            .Where(l => liabilityIds.Contains((int)l.AccountId))
            .Sum(l => (decimal)l.Credit - (decimal)l.Debit);

        var totalLiabilitiesAnnual = annualItems
            .Where(l => liabilityIds.Contains((int)l.AccountId))
            .Sum(l => (decimal)l.Credit - (decimal)l.Debit);

        var totalLiabilities = isAnnual ? totalLiabilitiesAnnual : totalLiabilitiesMonthly;

        var totalLiabilitiesCumulative = cumulativeItems
            .Where(l => liabilityIds.Contains((int)l.AccountId))
            .Sum(l => (decimal)l.Credit - (decimal)l.Debit);

        var equityIds = await this.db.ChartOfAccounts
            .Where(a => a.UserId == userId && a.IsActive && a.Type == "Equity")
            .Select(a => a.Id)
            .ToListAsync();

        var totalEquity = cumulativeItems
            .Where(l => equityIds.Contains((int)l.AccountId))
            .Sum(l => (decimal)l.Credit - (decimal)l.Debit);

        return new LiabilitiesEquitySummary(
            totalLiabilitiesMonthly,
            totalLiabilitiesAnnual,
            totalLiabilities,
            totalLiabilitiesCumulative,
            totalEquity);
    }

    private static List<ChartTrendItemDto> BuildChartTrend<TLine>(
        bool isAnnual,
        List<TLine> periodLines,
        List<int> incomeIds,
        List<int> expenseAccountIds)
        where TLine : class
    {
        var items = periodLines.Cast<dynamic>().ToList();

        return isAnnual
            ? Enumerable.Range(1, 12).Select(m =>
            {
                var monthLines = items.Where(l => ((DateTime)l.EntryDate).Month == m).ToList();
                var rev = monthLines.Where(l => incomeIds.Contains((int)l.AccountId)).Sum(l => (decimal)l.Credit - (decimal)l.Debit);
                var exp = monthLines.Where(l => expenseAccountIds.Contains((int)l.AccountId)).Sum(l => (decimal)l.Debit - (decimal)l.Credit);
                return new ChartTrendItemDto
                {
                    Label = new DateTime(2000, m, 1).ToString("MMM", CultureInfo.InvariantCulture),
                    Revenue = rev,
                    Expense = exp,
                    Net = rev - exp,
                };
            }).ToList()
            : items.GroupBy(l => ((DateTime)l.EntryDate).Date).OrderBy(g => g.Key).Select(g =>
            {
                var rev = g.Where(l => incomeIds.Contains((int)l.AccountId)).Sum(l => (decimal)l.Credit - (decimal)l.Debit);
                var exp = g.Where(l => expenseAccountIds.Contains((int)l.AccountId)).Sum(l => (decimal)l.Debit - (decimal)l.Credit);
                return new ChartTrendItemDto
                {
                    Label = g.Key.ToString("dd MMM", CultureInfo.InvariantCulture),
                    Revenue = rev,
                    Expense = exp,
                    Net = rev - exp,
                };
            }).ToList();
    }
}
