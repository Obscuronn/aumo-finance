namespace AumoBackend.AuInfrastructure.Services.Reports.FinancialStatements;

using AumoBackend.AuApplication.ViewModels.Reports;
using AumoBackend.AuDomain.Models;

public partial class FinancialStatementsService
{
    public async Task<StatementOfFinancialPositionApiResponse> BuildSofpAsync(Guid userId, Period period, bool isPostClosing)
    {
        var lines = await LoadLinesAsync(userId, period);
        var re = BuildRetainedEarnings(lines, period);

        FinancialPositionLineApiResponse ToLine(AccountLine r) => new()
        {
            ReferenceNumber = r.ReferenceNumber,
            AccountName = r.AccountName,
            Amount = r.NetBalance,
        };

        var assets = lines.Where(r => r.Type == "Assets").Select(ToLine).ToList();
        var liabilities = lines.Where(r => r.Type == "Liabilities").Select(ToLine).ToList();
        var equityExcludingRe = lines.Where(r => r.Type == "Equity" && r.Role != "RetainedEarnings").Select(ToLine).ToList();

        decimal totalAssets = assets.Sum(a => a.Amount);
        decimal totalLiabilities = liabilities.Sum(l => l.Amount);
        decimal totalEquity = equityExcludingRe.Sum(e => e.Amount) + re.EndingBalance;
        decimal totalLiabilitiesAndEquity = totalLiabilities + totalEquity;

        return new StatementOfFinancialPositionApiResponse
        {
            PeriodName = period.PeriodName,
            AsOfDate = period.EndDate,
            IsPostClosing = isPostClosing,
            Assets = assets,
            TotalAssets = totalAssets,
            Liabilities = liabilities,
            TotalLiabilities = totalLiabilities,
            EquityExcludingRetainedEarnings = equityExcludingRe,
            RetainedEarningsEnding = re.EndingBalance,
            TotalEquity = totalEquity,
            TotalLiabilitiesAndEquity = totalLiabilitiesAndEquity,
            IsBalanced = Math.Round(totalAssets - totalLiabilitiesAndEquity, 2) == 0,
        };
    }
}
