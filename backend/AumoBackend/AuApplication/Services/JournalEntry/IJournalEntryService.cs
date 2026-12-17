namespace AumoBackend.AuApplication.Services.JournalEntry;

using AumoBackend.AuApplication.ViewModels;
using AumoBackend.AuApplication.ViewModels.Reports;

public interface IJournalEntryService
{
    Task<GeneralJournalResponseDto?> GetByIdAsync(Guid userId, int id);
    Task<List<GeneralJournalResponseDto>> GetByTransactionNumberAsync(Guid userId, string transactionNumber);
    Task<GeneralJournalResponseDto> CreateAsync(Guid userId, CreateGeneralJournalRequest request);

    /// <summary>
    /// Mencatat jurnal koreksi (Correcting Entry) atas jurnal yang sudah diposting. Jurnal sumber tidak diubah
    /// dan tidak dihapus; koreksi selalu berupa jurnal baru yang menunjuk jurnal sumber (<c>SourceJournalEntryId</c>).
    /// Melempar KeyNotFoundException bila jurnal sumber tidak ada dan DomainRuleViolation bila jenis jurnal sumber
    /// tidak dapat dikoreksi, tanggal koreksi lebih awal dari jurnal sumber, atau aturan jurnal umum dilanggar
    /// (saldo tidak seimbang, akun tidak aktif, periode tertutup).
    /// </summary>
    Task<GeneralJournalResponseDto> CreateCorrectingAsync(Guid userId, int sourceJournalEntryId, CreateCorrectingEntryRequest request);
    Task<List<string>> SearchLineDescriptionsAsync(Guid userId, string query);
    Task<string> GetNextTransactionNumberAsync(Guid userId, string journalType, DateTime? entryDate);
}
