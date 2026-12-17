namespace AumoBackend.AuApplication.Services.Reports.GeneralLedgers;

using AumoBackend.AuDomain.Domain;
using AumoBackend.AuDomain.Helpers;
using AumoBackend.AuDomain.Models;
using AumoBackend.AuInfrastructure.Data;
using Microsoft.EntityFrameworkCore;

public partial class GeneralLedgersService
{
    private readonly AppDbContext db;

    public GeneralLedgersService(AppDbContext db) => this.db = db;

    /// <summary>
    /// Satu-satunya pemicu pembangunan ulang saat laporan dibaca: staging dibangun ulang hanya bila
    /// isinya berbeda dari hasil <see cref="GeneralLedgerBuilder.BuildLedger"/> atas jurnal periode.
    /// </summary>
    private async Task<BaseServiceResult> EnsureFreshAsync(Guid userId, AuDomain.Models.Period period)
    {
        if (!await this.IsLedgerStaleAsync(userId, period))
        {
            return new BaseServiceResult { Success = true };
        }

        return await this.RebuildAsync(userId, period);
    }

    // Penanda kedaluwarsa: hasil perhitungan murni dibandingkan dengan isi staging.
    // Perubahan nominal, akun, tanggal, atau keterangan terdeteksi walau jumlah baris tetap sama.
    private async Task<bool> IsLedgerStaleAsync(Guid userId, AuDomain.Models.Period period)
    {
        var (lines, accountTypes) = await this.LoadLedgerSourceAsync(userId, period);
        var expected = GeneralLedgerBuilder.BuildLedger(lines, accountTypes);
        var stored = await this.LoadStoredRowsAsync(userId, period.Id);

        return GeneralLedgerBuilder.IsStale(expected, stored);
    }

    private static (DateTime Start, DateTime End) PeriodBounds(AuDomain.Models.Period period) => (
        DateTime.SpecifyKind(period.StartDate.Date, DateTimeKind.Utc),
        DateTime.SpecifyKind(period.EndDate.Date.AddDays(1).AddTicks(-1), DateTimeKind.Utc));

    private async Task<(List<LedgerSourceLine> Lines, Dictionary<int, string?> AccountTypes)> LoadLedgerSourceAsync(
        Guid userId,
        AuDomain.Models.Period period)
    {
        var (start, end) = PeriodBounds(period);

        var raw = await this.db.GeneralJournals.AsNoTracking()
            .Where(l => l.UserId == userId && l.EntryDate >= start && l.EntryDate <= end)
            .Select(l => new
            {
                l.LineId,
                l.AccountId,
                l.JournalEntryId,
                l.LineOrder,
                l.EntryDate,
                l.TransactionNumber,
                l.LineDescription,
                l.Debit,
                l.Credit,
                AccountType = l.Account == null ? null : l.Account.Type,
            })
            .ToListAsync();

        var lines = raw
            .Select(x => new LedgerSourceLine(
                x.LineId, x.AccountId, x.JournalEntryId, x.LineOrder, x.EntryDate,
                x.TransactionNumber, x.LineDescription, x.Debit, x.Credit))
            .ToList();

        var accountTypes = raw
            .Where(x => x.AccountType != null)
            .GroupBy(x => x.AccountId)
            .ToDictionary(g => g.Key, g => (string?)g.First().AccountType);

        return (lines, accountTypes);
    }

    private async Task<List<LedgerRow>> LoadStoredRowsAsync(Guid userId, int periodId)
    {
        var permanent = await this.db.GeneralLedgerPermanentAccounts.AsNoTracking()
            .Where(x => x.UserId == userId && x.PeriodId == periodId)
            .Select(x => new { x.AccountId, x.JournalEntryId, x.JournalEntryLineId, x.EntryDate, x.TransactionNumber, x.LineDescription, x.Debit, x.Credit, x.RunningBalance })
            .ToListAsync();

        var temporary = await this.db.GeneralLedgerTemporaryAccounts.AsNoTracking()
            .Where(x => x.UserId == userId && x.PeriodId == periodId)
            .Select(x => new { x.AccountId, x.JournalEntryId, x.JournalEntryLineId, x.EntryDate, x.TransactionNumber, x.LineDescription, x.Debit, x.Credit, x.RunningBalance })
            .ToListAsync();

        return permanent
            .Select(x => new LedgerRow(LedgerBucket.Permanent, x.AccountId, x.JournalEntryId, x.JournalEntryLineId, x.EntryDate, x.TransactionNumber, x.LineDescription, x.Debit, x.Credit, x.RunningBalance))
            .Concat(temporary
                .Select(x => new LedgerRow(LedgerBucket.Temporary, x.AccountId, x.JournalEntryId, x.JournalEntryLineId, x.EntryDate, x.TransactionNumber, x.LineDescription, x.Debit, x.Credit, x.RunningBalance)))
            .ToList();
    }

    private async Task<AuDomain.Models.Period?> ResolveSelectedPeriodAsync(Guid userId)
    {
        var p = await this.db.Periods.AsNoTracking().FirstOrDefaultAsync(x => x.UserId == userId && x.IsSelected);
        if (p != null)
        {
            return p;
        }

        var helper = await SelectedPeriodHelper.GetSelectedPeriodAsync(this.db, userId);
        if (helper == null)
        {
            return null;
        }

        return await this.db.Periods.AsNoTracking().FirstOrDefaultAsync(x => x.Id == helper.Id && x.UserId == userId);
    }

    internal static bool IsDebitNormal(string? type) =>
        AccountType.IsDebitNormal(AccountType.Normalize(type));

    private async Task ClearLedgerDataForPeriodAsync(Guid userId, int periodId)
    {
        await this.db.GeneralLedgerPermanentAccounts
            .Where(x => x.UserId == userId && x.PeriodId == periodId)
            .ExecuteDeleteAsync();

        await this.db.GeneralLedgerTemporaryAccounts
            .Where(x => x.UserId == userId && x.PeriodId == periodId)
            .ExecuteDeleteAsync();
    }
}
