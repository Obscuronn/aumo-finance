namespace AumoBackend.AuInfrastructure.Services.JournalEntry;

using AumoBackend.AuApplication.ViewModels;
using AumoBackend.AuApplication.ViewModels.Reports;
using AumoBackend.AuDomain.Domain;
using AumoBackend.AuDomain.Models;
using AumoBackend.AuInfrastructure.Data;
using Microsoft.EntityFrameworkCore;

public class JournalEntryService : IJournalEntryService
{
    private const string GeneralType = "General";
    private const string AdjustingType = "Adjusting";

    // Hanya menentukan prefix nomor transaksi koreksi (CE); JournalType tetap mengikuti jurnal sumber.
    private const string CorrectingNumberingType = "Correcting";
    private const int MaxLineDescriptionLength = 250; // selaras HasMaxLength(250) di AppDbContext

    private readonly AppDbContext db;
    private readonly ITransactionNumberService transactionNumberService;
    private readonly IJournalPostingService posting;

    public JournalEntryService(
        AppDbContext db,
        ITransactionNumberService transactionNumberService,
        IJournalPostingService posting)
    {
        this.db = db;
        this.transactionNumberService = transactionNumberService;
        this.posting = posting;
    }

    public async Task<GeneralJournalResponseDto?> GetByIdAsync(Guid userId, int id)
    {
        var rows = await this.db.GeneralJournals
            .Where(gj => gj.JournalEntryId == id && gj.UserId == userId)
            .OrderBy(gj => gj.LineOrder)
            .ToListAsync();

        if (rows.Count == 0)
        {
            return null;
        }

        var firstRow = rows.First();

        var closedPeriods = await this.db.Periods
            .Where(p => p.UserId == userId && p.IsClosed)
            .ToListAsync();

        bool isLocked = PeriodLock.IsDateLocked(firstRow.EntryDate, closedPeriods);

        return new GeneralJournalResponseDto
        {
            Id = firstRow.JournalEntryId,
            TransactionNumber = firstRow.TransactionNumber,
            JournalType = firstRow.JournalType,
            EntryDate = firstRow.EntryDate,
            CreatedAt = firstRow.CreatedAt,
            UpdatedAt = firstRow.UpdatedAt,
            IsLocked = isLocked,
            Lines = rows.Select(l => new GeneralJournalLineDto
            {
                Id = l.LineId,
                AccountId = l.AccountId,
                LineDescription = l.LineDescription,
                Debit = l.Debit,
                Credit = l.Credit,
                LineOrder = l.LineOrder
            }).ToList(),
        };
    }

    public async Task<List<GeneralJournalResponseDto>> GetByTransactionNumberAsync(Guid userId, string transactionNumber)
    {
        var rows = await this.db.GeneralJournals
            .Where(gj => gj.TransactionNumber == transactionNumber && gj.UserId == userId)
            .OrderBy(gj => gj.LineOrder)
            .ToListAsync();

        if (rows.Count == 0)
        {
            return new List<GeneralJournalResponseDto>();
        }

        var closedPeriods = await this.db.Periods
            .Where(p => p.UserId == userId && p.IsClosed)
            .ToListAsync();

        return rows
            .GroupBy(row => row.JournalEntryId)
            .Select(group =>
            {
                var firstRow = group.First();
                return new GeneralJournalResponseDto
                {
                    Id = firstRow.JournalEntryId,
                    TransactionNumber = firstRow.TransactionNumber,
                    JournalType = firstRow.JournalType,
                    EntryDate = firstRow.EntryDate,
                    CreatedAt = firstRow.CreatedAt,
                    UpdatedAt = firstRow.UpdatedAt,
                    IsLocked = PeriodLock.IsDateLocked(firstRow.EntryDate, closedPeriods),
                    Lines = group.Select(l => new GeneralJournalLineDto
                    {
                        Id = l.LineId,
                        AccountId = l.AccountId,
                        LineDescription = l.LineDescription,
                        Debit = l.Debit,
                        Credit = l.Credit,
                        LineOrder = l.LineOrder
                    }).ToList(),
                };
            })
            .ToList();
    }

    public async Task<GeneralJournalResponseDto> CreateAsync(Guid userId, CreateGeneralJournalRequest request)
    {
        var effectiveLines = ValidateAndExtractLines(request.Lines);

        // Akun aktif milik pengguna dan kunci periode (menurut tanggal) diperiksa oleh pintu posting.
        // Penulisan ke GeneralJournals hanya lewat IJournalPostingService.
        var posted = await this.posting.PostAsync(new PostJournalCommand(
            userId,
            request.JournalType,
            request.EntryDate,
            effectiveLines.Select(l => new JournalLine(l.AccountId, l.LineDescription, l.Debit, l.Credit)).ToList(),
            request.CreatedAt));

        return new GeneralJournalResponseDto
        {
            Id = posted.JournalEntryId,
            TransactionNumber = posted.TransactionNumber,
            JournalType = posted.JournalType,
            EntryDate = posted.EntryDate,
            CreatedAt = posted.CreatedAt,
            UpdatedAt = null,
            IsLocked = false,
            Lines = posted.Rows.Select(l => new GeneralJournalLineDto
            {
                Id = l.LineId,
                AccountId = l.AccountId,
                LineDescription = l.LineDescription,
                Debit = l.Debit,
                Credit = l.Credit,
                LineOrder = l.LineOrder
            }).ToList(),
        };
    }

    public async Task<GeneralJournalResponseDto> CreateCorrectingAsync(Guid userId, int sourceJournalEntryId, CreateCorrectingEntryRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (string.IsNullOrWhiteSpace(request.Reason))
        {
            throw new DomainRuleViolation("Reason for correction is required.");
        }

        // Jurnal sumber hanya dibaca (AsNoTracking). Tidak ada jalur di sini yang menulis ulang atau menghapusnya.
        var source = await this.db.GeneralJournals
            .AsNoTracking()
            .Where(g => g.UserId == userId && g.JournalEntryId == sourceJournalEntryId)
            .OrderBy(g => g.LineOrder)
            .FirstOrDefaultAsync()
            ?? throw new KeyNotFoundException($"Journal entry {sourceJournalEntryId} was not found.");

        if (source.JournalType != GeneralType && source.JournalType != AdjustingType)
        {
            throw new DomainRuleViolation("Only General and Adjusting journal entries can be corrected.");
        }

        if (request.EntryDate.Date < source.EntryDate.Date)
        {
            throw new DomainRuleViolation("The correcting entry date cannot be earlier than the date of the entry being corrected.");
        }

        string reference = $"Correcting {source.TransactionNumber}: {request.Reason.Trim()}";
        var lines = (request.Lines ?? new List<JournalEntryLineDto>())
            .Where(l => l is not null)
            .Select(l => new JournalLine(
                l.AccountId,
                FitDescription(string.IsNullOrWhiteSpace(l.LineDescription) ? reference : $"{reference} - {l.LineDescription.Trim()}"),
                l.Debit,
                l.Credit))
            .ToList();

        // Jenis jurnal koreksi mengikuti jurnal sumber agar laporan (neraca saldo belum/sudah disesuaikan) menggolongkannya sama.
        // Aturan domain, akun aktif, dan kunci periode pada tanggal koreksi diperiksa oleh pintu posting; koreksi pada
        // periode tertutup ditolak, sehingga kesalahan periode lalu dikoreksi pada tanggal di periode yang terbuka.
        var posted = await this.posting.PostAsync(new PostJournalCommand(
            userId,
            source.JournalType,
            request.EntryDate,
            lines,
            null,
            source.JournalEntryId,
            CorrectingNumberingType));

        return new GeneralJournalResponseDto
        {
            Id = posted.JournalEntryId,
            TransactionNumber = posted.TransactionNumber,
            JournalType = posted.JournalType,
            EntryDate = posted.EntryDate,
            UserId = userId,
            Status = GeneralJournalWriter.PostedStatus,
            CreatedAt = posted.CreatedAt,
            UpdatedAt = null,
            IsLocked = false,
            Lines = posted.Rows.Select(l => new GeneralJournalLineDto
            {
                Id = l.LineId,
                AccountId = l.AccountId,
                LineDescription = l.LineDescription,
                Debit = l.Debit,
                Credit = l.Credit,
                LineOrder = l.LineOrder
            }).ToList(),
        };
    }

    public async Task<List<string>> SearchLineDescriptionsAsync(Guid userId, string query)
    {
        if (string.IsNullOrWhiteSpace(query) || query.Trim().Length < 2)
        {
            return new List<string>();
        }

        var keyword = query.Trim();

        return await this.db.GeneralJournals
            .Where(gj => gj.UserId == userId
                      && gj.LineDescription != null && gj.LineDescription != string.Empty
                      && EF.Functions.ILike(gj.LineDescription, $"%{keyword}%"))
            .GroupBy(gj => gj.LineDescription)
            .OrderByDescending(g => g.Count())
            .ThenByDescending(g => g.Max(gj => gj.LineId))
            .Select(g => g.Key!)
            .Take(8)
            .ToListAsync();
    }

    public async Task<string> GetNextTransactionNumberAsync(Guid userId, string journalType, DateTime? entryDate)
    {
        string type = string.IsNullOrWhiteSpace(journalType) ? "General" : journalType;
        return await this.transactionNumberService.PeekNextAsync(userId, type, entryDate ?? DateTime.Today);
    }

    internal static List<CreateGeneralJournalLineRequest> ValidateAndExtractLines(List<CreateGeneralJournalLineRequest> lines)
    {
        // Seluruh aturan jurnal berada di AumoBackend.AuDomain.Domain.JournalEntry; di sini hanya dipanggil.
        var entry = JournalEntry.Create(
            lines.Select(l => new JournalLine(l.AccountId, l.LineDescription, l.Debit, l.Credit)));

        return entry.Lines
            .Select(l => new CreateGeneralJournalLineRequest
            {
                AccountId = l.AccountId,
                LineDescription = l.Description,
                Debit = l.Debit,
                Credit = l.Credit,
            })
            .ToList();
    }

    private static string FitDescription(string description)
        => description.Length <= MaxLineDescriptionLength ? description : description[..MaxLineDescriptionLength];
}
