namespace AumoBackend.AuInfrastructure.Services.Reports.FinancialStatements;

using AumoBackend.AuApplication.ViewModels.Reports;
using AumoBackend.AuDomain.Models;

public partial class FinancialStatementsService
{
    public async Task<IncomeStatementApiResponse> BuildIncomeStatementAsync(Guid userId, Period period)
    {
        var lines = await LoadLinesAsync(userId, period);
        return BuildIncomeStatement(lines, period);
    }

    public async Task<RetainedEarningsApiResponse> BuildRetainedEarningsAsync(Guid userId, Period period)
    {
        var lines = await LoadLinesAsync(userId, period);
        return BuildRetainedEarnings(lines, period);
    }

    // ------------------------------------------------------------------
    // Pembangun laporan dari baris kertas kerja
    // ------------------------------------------------------------------
    private static IncomeStatementApiResponse BuildIncomeStatement(List<AccountLine> lines, Period period)
    {
        IncomeStatementLineApiResponse ToLine(AccountLine r) => new()
        {
            ReferenceNumber = r.ReferenceNumber,
            AccountName = r.AccountName,
            Amount = r.NetBalance,
        };

        var revenues = lines.Where(r => r.Type == "OperatingIncome").Select(ToLine).ToList();
        var operatingExpenses = lines.Where(r => r.Type == "OperatingExpenses").Select(ToLine).ToList();
        var otherIncome = lines.Where(r => r.Type == "OtherIncome").Select(ToLine).ToList();
        var otherExpenses = lines.Where(r => r.Type == "OtherExpenses").Select(ToLine).ToList();

        decimal totalRevenue = revenues.Sum(r => r.Amount);
        decimal totalOperatingExpenses = operatingExpenses.Sum(e => e.Amount);
        decimal operatingIncome = totalRevenue - totalOperatingExpenses;
        decimal totalOtherIncome = otherIncome.Sum(i => i.Amount);
        decimal totalOtherExpenses = otherExpenses.Sum(e => e.Amount);

        return new IncomeStatementApiResponse
        {
            PeriodName = period.PeriodName,
            StartDate = period.StartDate,
            EndDate = period.EndDate,
            AsOfDate = period.EndDate,
            Revenues = revenues,
            TotalRevenue = totalRevenue,
            TotalRevenues = totalRevenue,
            OperatingExpenses = operatingExpenses,
            Expenses = operatingExpenses,
            TotalOperatingExpenses = totalOperatingExpenses,
            TotalExpenses = totalOperatingExpenses,
            OperatingIncome = operatingIncome,
            OtherIncome = otherIncome,
            TotalOtherIncome = totalOtherIncome,
            OtherExpenses = otherExpenses,
            TotalOtherExpenses = totalOtherExpenses,
            NetIncome = operatingIncome + totalOtherIncome - totalOtherExpenses,
        };
    }

    private static RetainedEarningsApiResponse BuildRetainedEarnings(List<AccountLine> lines, Period period)
    {
        var incomeStatement = BuildIncomeStatement(lines, period);
        var reAccount = lines.Find(r => r.Role == "RetainedEarnings");

        decimal beginningBalance = reAccount?.NetBalance ?? 0m;
        decimal dividends = 0m;

        return new RetainedEarningsApiResponse
        {
            PeriodName = period.PeriodName,
            AccountName = reAccount?.AccountName ?? "Retained Earnings",
            StartDate = period.StartDate,
            EndDate = period.EndDate,
            BeginningBalance = beginningBalance,
            NetIncome = incomeStatement.NetIncome,
            Dividends = dividends,
            EndingBalance = beginningBalance + incomeStatement.NetIncome - dividends,
        };
    }
}
