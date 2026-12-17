namespace AumoBackend.AuApplication.ViewModels.Reports;

using System;
using System.Collections.Generic;
using System.Linq;

public class TrialBalancesViewModel
{
    public string Title { get; set; } = string.Empty;

    public List<TrialBalancesRow> Rows { get; set; } = new();

    public decimal TotalDebit => this.Rows.Sum(r => r.Debit);

    public decimal TotalCredit => this.Rows.Sum(r => r.Credit);

    public bool IsBalanced => Math.Round(this.TotalDebit - this.TotalCredit, 2) == 0;
}

public class TrialBalancesRow
{
    public long Id { get; set; }

    public Guid UserId { get; set; }

    public int PeriodId { get; set; }

    // Properti Identifikasi & Klasifikasi Akun
    public Guid AccountId { get; set; }

    public string ReferenceNumber { get; set; } = string.Empty;

    public string AccountNumber { get; set; } = string.Empty;

    public string AccountName { get; set; } = string.Empty;

    public string Type { get; set; } = string.Empty;

    public string Role { get; set; } = string.Empty;

    public bool NormalBalanceIsDebit { get; set; }

    // Properti Saldo
    public decimal NetBalance { get; set; }

    public decimal Debit { get; set; }

    public decimal Credit { get; set; }

    public decimal DebitBalance { get; set; }

    public decimal CreditBalance { get; set; }

    public bool IsTotalRow { get; set; }

    public DateTimeOffset CreatedAt { get; set; }
}

public class UnadjustedTrialBalanceRow : TrialBalancesRow
{
}

public class AdjustedTrialBalanceRow : TrialBalancesRow
{
}

public class PostClosingTrialBalanceRow : TrialBalancesRow
{
}
