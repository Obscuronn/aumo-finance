namespace AumoBackend.AuApplication.ViewModels;

using System;

public class JournalEntryDto
{
    public DateTime Date { get; set; }

    public decimal TotalDebit { get; set; }

    public decimal TotalCredit { get; set; }
}

public class JournalEntryLineDto
{
    public int AccountId { get; set; }

    public string LineDescription { get; set; } = string.Empty;

    public decimal Debit { get; set; }

    public decimal Credit { get; set; }

    public int LineOrder { get; set; }
}

public class JournalEntryResponseDto
{
    public int Id { get; set; }

    public string TransactionNumber { get; set; } = string.Empty;

    public string JournalType { get; set; } = string.Empty;

    public DateTime EntryDate { get; set; }

    public DateTime CreatedAt { get; set; }

    public DateTime? UpdatedAt { get; set; }

    public bool IsLocked { get; set; }

    public List<JournalEntryLineResponseDto> Lines { get; set; } = new();
}

public class JournalEntryLineResponseDto
{
    public int Id { get; set; }

    public int AccountId { get; set; }

    public string? LineDescription { get; set; }

    public decimal Debit { get; set; }

    public decimal Credit { get; set; }

    public int LineOrder { get; set; }
}

public class CreateJournalEntryRequest
{
    public string JournalType { get; set; } = "General";

    public DateTime EntryDate { get; set; }

    public DateTime CreatedAt { get; set; }

    public List<JournalEntryLineDto> Lines { get; set; } = new();
}

public class CreateJournalEntryResponseDto
{
    public int EntryId { get; set; }

    public string TransactionNumber { get; set; } = string.Empty;

    public string Message { get; set; } = string.Empty;
}

public class CreateJournalEntryLineRequest
{
    public int AccountId { get; set; }

    public decimal Debit { get; set; }

    public decimal Credit { get; set; }

    public string? LineDescription { get; set; }

    public int LineOrder { get; set; }
}

public class JournalEntryLineRequest
{
    public int AccountId { get; set; }

    public string LineDescription { get; set; } = string.Empty;

    public decimal Debit { get; set; }

    public decimal Credit { get; set; }

    public int LineOrder { get; set; }
}

/// <summary>
/// Permintaan Correcting Entry. Jurnal sumber ditunjuk lewat rute dan tidak pernah diubah atau dihapus;
/// permintaan ini hanya membawa jurnal koreksi BARU. Tidak ada id jurnal maupun id baris yang diterima.
/// </summary>
public class CreateCorrectingEntryRequest
{
    public DateTime EntryDate { get; set; }

    public string Reason { get; set; } = string.Empty;

    public List<JournalEntryLineDto> Lines { get; set; } = new();
}
