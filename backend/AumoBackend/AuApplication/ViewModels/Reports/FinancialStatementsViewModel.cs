namespace AumoBackend.AuApplication.ViewModels.Reports;

using System;
using System.Collections.Generic;
using System.Linq;

public class CashFlowStatementViewModel
{
    public decimal BeginningCash { get; set; }

    public List<CashFlowLine> OperatingActivities { get; set; } = new();

    public List<CashFlowLine> InvestingActivities { get; set; } = new();

    public List<CashFlowLine> FinancingActivities { get; set; } = new();

    public decimal NetOperating => this.OperatingActivities.Sum(l => l.Amount);

    public decimal NetInvesting => this.InvestingActivities.Sum(l => l.Amount);

    public decimal NetFinancing => this.FinancingActivities.Sum(l => l.Amount);

    public decimal NetChangeInCash => this.NetOperating + this.NetInvesting + this.NetFinancing;

    public decimal EndingCash => this.BeginningCash + this.NetChangeInCash;
}

public class IncomeStatementViewModel
{
    public DateTime AsOfDate { get; set; }

    public List<IncomeStatementLine> Revenues { get; set; } = new();

    public List<IncomeStatementLine> OperatingExpenses { get; set; } = new();

    public List<IncomeStatementLine> OtherIncome { get; set; } = new();

    public List<IncomeStatementLine> OtherExpenses { get; set; } = new();

    public decimal TotalRevenue => this.Revenues.Sum(l => l.Amount);

    public decimal TotalOperatingExpenses => this.OperatingExpenses.Sum(l => l.Amount);

    public decimal OperatingIncome => this.TotalRevenue - this.TotalOperatingExpenses;

    public decimal TotalOtherIncome => this.OtherIncome.Sum(l => l.Amount);

    public decimal TotalOtherExpenses => this.OtherExpenses.Sum(l => l.Amount);

    public decimal NetIncome => this.OperatingIncome + this.TotalOtherIncome - this.TotalOtherExpenses;
}

public class StatementOfFinancialPositionViewModel
{
    public DateTime AsOfDate { get; set; }

    public bool IsPostClosing { get; set; }

    public List<FinancialPositionLine> Assets { get; set; } = new();

    public List<FinancialPositionLine> Liabilities { get; set; } = new();

    public List<FinancialPositionLine> EquityExcludingRetainedEarnings { get; set; } = new();

    public decimal RetainedEarningsEnding { get; set; }

    public decimal TotalAssets => this.Assets.Sum(l => l.Amount);

    public decimal TotalLiabilities => this.Liabilities.Sum(l => l.Amount);

    public decimal TotalEquity => this.EquityExcludingRetainedEarnings.Sum(l => l.Amount) + this.RetainedEarningsEnding;

    public decimal TotalLiabilitiesAndEquity => this.TotalLiabilities + this.TotalEquity;

    public bool IsBalanced => Math.Round(this.TotalAssets - this.TotalLiabilitiesAndEquity, 2) == 0;
}

public class RetainedEarningsViewModel
{
    public string AccountName { get; set; } = "Retained Earnings";

    public DateTime StartDate { get; set; }

    public DateTime EndDate { get; set; }

    public decimal BeginningBalance { get; set; }

    public decimal NetIncome { get; set; }

    public decimal Dividends { get; set; }

    public decimal EndingBalance => this.BeginningBalance + this.NetIncome - this.Dividends;
}

public class IncomeStatementApiResponse
{
    public string PeriodName { get; set; } = string.Empty;

    public DateTime StartDate { get; set; }

    public DateTime EndDate { get; set; }

    public DateTime AsOfDate { get; set; }

    public decimal TotalRevenues { get; set; }

    public decimal TotalExpenses { get; set; }

    public decimal TotalRevenue { get; set; }

    public decimal TotalOperatingExpenses { get; set; }

    public decimal OperatingIncome { get; set; }

    public List<IncomeStatementLineApiResponse> OtherIncome { get; set; } = new();

    public decimal TotalOtherIncome { get; set; }

    public List<IncomeStatementLineApiResponse> OtherExpenses { get; set; } = new();

    public decimal TotalOtherExpenses { get; set; }

    public decimal NetIncome { get; set; }

    public List<IncomeStatementLineApiResponse> Revenues { get; set; } = new();

    public List<IncomeStatementLineApiResponse> Expenses { get; set; } = new();

    public List<IncomeStatementLineApiResponse> OperatingExpenses { get; set; } = new();
}

public class IncomeStatementLineApiResponse
{
    public string ReferenceNumber { get; set; } = string.Empty;

    public string AccountName { get; set; } = string.Empty;

    public decimal Amount { get; set; }
}

public class RetainedEarningsApiResponse
{
    public string PeriodName { get; set; } = string.Empty;

    public string AccountName { get; set; } = string.Empty;

    public DateTime? StartDate { get; set; }

    public DateTime? EndDate { get; set; }

    public decimal BeginningBalance { get; set; }

    public decimal EndingBalance { get; set; }

    public decimal NetIncome { get; set; }

    public decimal Dividends { get; set; }
}

public class StatementOfCashFlowLineResponse
{
    public string ActivityType { get; set; } = string.Empty;

    public string Description { get; set; } = string.Empty;

    public decimal Amount { get; set; }
}

public class StatementOfCashFlowApiResponse
{
    public List<StatementOfCashFlowLineResponse> OperatingActivities { get; set; } = new();

    public decimal NetCashFromOperating { get; set; }

    public List<StatementOfCashFlowLineResponse> InvestingActivities { get; set; } = new();

    public decimal NetCashFromInvesting { get; set; }

    public List<StatementOfCashFlowLineResponse> FinancingActivities { get; set; } = new();

    public decimal NetCashFromFinancing { get; set; }

    public decimal NetChangeInCash { get; set; }

    public decimal BeginningCash { get; set; }

    public decimal EndingCash { get; set; }
}

public class StatementOfFinancialPositionApiResponse
{
    public string PeriodName { get; set; } = string.Empty;

    public DateTime AsOfDate { get; set; }

    public decimal TotalAssets { get; set; }

    public decimal TotalLiabilities { get; set; }

    public decimal TotalEquity { get; set; }

    public decimal TotalLiabilitiesAndEquity { get; set; }

    public List<FinancialPositionLineApiResponse> EquityExcludingRetainedEarnings { get; set; } = new();

    public decimal RetainedEarningsEnding { get; set; }

    public bool IsPostClosing { get; set; }

    public bool IsBalanced { get; set; }

    public List<FinancialPositionLineApiResponse> Assets { get; set; } = new();

    public List<FinancialPositionLineApiResponse> Liabilities { get; set; } = new();

    public List<FinancialPositionLineApiResponse> Equity { get; set; } = new();
}

public class FinancialPositionLineApiResponse
{
    public string ReferenceNumber { get; set; } = string.Empty;

    public string AccountName { get; set; } = string.Empty;

    public decimal Amount { get; set; }
}

public class CashFlowLine
{
    public string Description { get; set; } = string.Empty;

    public decimal Amount { get; set; }
}

public class IncomeStatementLine
{
    public string AccountName { get; set; } = string.Empty;

    public decimal Amount { get; set; }
}

public class FinancialPositionLine
{
    public string AccountName { get; set; } = string.Empty;

    public decimal Balance { get; set; }

    public decimal Amount { get; set; }
}
