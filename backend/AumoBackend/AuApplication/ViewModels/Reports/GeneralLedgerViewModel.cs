namespace AumoBackend.AuApplication.ViewModels.Reports;

using System;
using System.Collections.Generic;

public class LedgerAccountViewModel
{
    public int AccountId { get; set; }

    public string? ReferenceNumber { get; set; }

    public string AccountName { get; set; } = string.Empty;

    public string Type { get; set; } = string.Empty;

    public bool NormalBalanceIsDebit { get; set; }

    public List<LedgerLineViewModel> Lines { get; set; } = new();

    public decimal EndingBalance { get; set; }
}

public class LedgerLineViewModel
{
    public DateTime EntryDate { get; set; }

    public string? Description { get; set; }

    public decimal Debit { get; set; }

    public decimal Credit { get; set; }

    public decimal RunningBalance { get; set; }
}

public class LedgerAccountResponse
{
    public int AccountId { get; set; }

    public int ReferenceNumber { get; set; }

    public string AccountName { get; set; } = string.Empty;

    public string AccountType { get; set; } = string.Empty;

    public string Type { get; set; } = string.Empty; // alias AccountType biar kompatibel FE lama

    public bool NormalBalanceIsDebit { get; set; }

    public decimal BeginningBalance { get; set; }

    public decimal EndingBalance { get; set; }

    public List<LedgerLineResponse> Lines { get; set; } = new();
}

public class LedgerLineResponse
{
    public int JournalEntryId { get; set; }

    public string TransactionNumber { get; set; } = string.Empty;

    public string EntryDate { get; set; } = string.Empty; // string format yyyy-MM-dd

    public string Description { get; set; } = string.Empty;

    public decimal Debit { get; set; }

    public decimal Credit { get; set; }

    public decimal RunningBalance { get; set; }
}

public class TemporaryLedgerGroupedResponse
{
    public string SelectedPeriodName { get; set; } = string.Empty;

    public decimal NetIncomeBeforeClosing { get; set; }

    public List<LedgerAccountResponse> Accounts { get; set; } = new();
}

public class PermanentLedgerGroupedResponse
{
    public string SelectedPeriodName { get; set; } = string.Empty;

    public List<LedgerAccountResponse> Accounts { get; set; } = new();
}

// Internal DTO untuk baca dari staging table - tetap dipakai di service
public class PermanentLedgerDto
{
    public int Id { get; set; }

    public int AccountId { get; set; }

    public string AccountName { get; set; } = string.Empty;

    public int AccountReferenceNumber { get; set; }

    public string AccountType { get; set; } = string.Empty;

    public int JournalEntryId { get; set; }

    public int JournalEntryLineId { get; set; }

    public DateTime EntryDate { get; set; }

    public string TransactionNumber { get; set; } = string.Empty;

    public string LineDescription { get; set; } = string.Empty;

    public decimal Debit { get; set; }

    public decimal Credit { get; set; }

    public decimal RunningBalance { get; set; }
}

public class TemporaryLedgerDto : PermanentLedgerDto
{
}
