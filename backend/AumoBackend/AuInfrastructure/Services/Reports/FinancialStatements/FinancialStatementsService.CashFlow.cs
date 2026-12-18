namespace AumoBackend.AuInfrastructure.Services.Reports.FinancialStatements;

using System.Globalization;
using AumoBackend.AuApplication.ViewModels.Reports;
using AumoBackend.AuDomain.Helpers;
using AumoBackend.AuDomain.Models;

public partial class FinancialStatementsService
{
    public async Task<StatementOfCashFlowApiResponse> BuildCashFlowAsync(Guid userId, Period period)
    {
        var lines = await LoadLinesAsync(userId, period);
        var incomeStatement = BuildIncomeStatement(lines, period);

        decimal endingCash = lines.Where(r => r.Role == "CashAndEquivalents").Sum(r => r.NetBalance);

        var operating = new List<StatementOfCashFlowLineResponse>
        {
            new() { Description = "Net Income per Income Statement", Amount = incomeStatement.NetIncome },
        };
        var investing = new List<StatementOfCashFlowLineResponse>();
        var financing = new List<StatementOfCashFlowLineResponse>();

        foreach (var r in lines)
        {
            if (r.NetBalance == 0 || r.Role == "CashAndEquivalents" || r.Role == "RetainedEarnings")
            {
                continue;
            }

            int.TryParse(r.ReferenceNumber, NumberStyles.Integer, CultureInfo.InvariantCulture, out var refNum);

            if (Enum.TryParse<AumoBackend.AuDomain.Models.AccountClassification>(r.Type, true, out var __cls) && AccountClassificationHelper.IsTemporary(__cls) || refNum >= 400)
            {
                continue;
            }

            if (r.Type == "Assets" || (refNum >= 100 && refNum <= 199))
            {
                bool isFixedAsset = refNum >= 150
                    || Contains(r.AccountName, "Equipment")
                    || Contains(r.AccountName, "Depreciation")
                    || Contains(r.AccountName, "Asset");

                if (isFixedAsset)
                {
                    investing.Add(new() { Description = $"Capital expenditure / Sale of {r.AccountName}", Amount = -r.NetBalance });
                }
                else
                {
                    operating.Add(new() { Description = $"Change in {r.AccountName}", Amount = -r.NetBalance });
                }
            }
            else if (r.Type == "Liabilities" || (refNum >= 200 && refNum <= 299))
            {
                bool isLongTermDebt = refNum >= 250
                    || Contains(r.AccountName, "Bank Loan")
                    || Contains(r.AccountName, "Long Term");

                if (isLongTermDebt)
                {
                    financing.Add(new() { Description = $"Change in {r.AccountName}", Amount = r.NetBalance });
                }
                else
                {
                    operating.Add(new() { Description = $"Change in {r.AccountName}", Amount = r.NetBalance });
                }
            }
            else if (r.Type == "Equity" || (refNum >= 300 && refNum <= 399))
            {
                financing.Add(new() { Description = $"Change in {r.AccountName}", Amount = r.NetBalance });
            }
            else
            {
                operating.Add(new() { Description = $"Adjustment for {r.AccountName}", Amount = -r.NetBalance });
            }
        }

        decimal netOperating = operating.Sum(a => a.Amount);
        decimal netInvesting = investing.Sum(a => a.Amount);
        decimal netFinancing = financing.Sum(a => a.Amount);
        decimal netChange = netOperating + netInvesting + netFinancing;

        return new StatementOfCashFlowApiResponse
        {
            OperatingActivities = operating,
            NetCashFromOperating = netOperating,
            InvestingActivities = investing,
            NetCashFromInvesting = netInvesting,
            FinancingActivities = financing,
            NetCashFromFinancing = netFinancing,
            NetChangeInCash = netChange,
            BeginningCash = endingCash - netChange,
            EndingCash = endingCash,
        };
    }
}
