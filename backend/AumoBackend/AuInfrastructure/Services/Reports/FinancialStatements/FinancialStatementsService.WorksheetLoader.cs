namespace AumoBackend.AuInfrastructure.Services.Reports.FinancialStatements;

using System.Globalization;
using AumoBackend.AuDomain.Models;
using Microsoft.EntityFrameworkCore;

public partial class FinancialStatementsService
{
    // ------------------------------------------------------------------
    // Sumber data: tabel Worksheet
    // ------------------------------------------------------------------
    private async Task<List<AccountLine>> LoadLinesAsync(Guid userId, Period period)
    {
        // Role akun (RetainedEarnings, CashAndEquivalents) tidak disimpan di Worksheet; diambil dari ChartOfAccounts.
        var roles = (await _db.ChartOfAccounts
                .AsNoTracking()
                .Where(a => a.UserId == userId)
                .Select(a => new { a.Id, a.Role })
                .ToListAsync())
            .ToDictionary(a => a.Id, a => a.Role ?? "Default");

        List<AccountLine>? lines = null;

        try
        {
            var snapshot = await _db.Worksheet
                .AsNoTracking()
                .Where(x => x.UserId == userId && x.PeriodId == period.Id)
                .ToListAsync();

            var total = snapshot.FirstOrDefault(x => x.IsTotalRow);
            if (total != null && !await HasChangesAfterAsync(userId, total.CreatedAt))
            {
                lines = snapshot
                    .Where(x => !x.IsTotalRow && x.AccountId.HasValue)
                    .Select(x => ToLine(
                        x.AccountId!.Value,
                        x.AccountNumber,
                        x.AccountName,
                        x.AccountType,
                        x.NormalBalanceIsDebit,
                        x.AdjustedDebit,
                        x.AdjustedCredit,
                        roles))
                    .ToList();
            }
        }
        catch (Exception ex)
        {
            // Tabel Worksheet belum dibuat di database: laporan tetap dihitung langsung.
            _logger.LogWarning(ex, "Tabel Worksheet tidak dapat dibaca; laporan keuangan dihitung langsung.");
        }

        lines ??= await RebuildAsync(userId, period, roles);

        return lines
            .OrderBy(r => int.TryParse(r.ReferenceNumber, NumberStyles.Integer, CultureInfo.InvariantCulture, out var n) ? n : int.MaxValue)
            .ThenBy(r => r.ReferenceNumber, StringComparer.Ordinal)
            .ToList();
    }

    // Snapshot kosong atau basi: hitung kertas kerja periode terpilih, simpan ke tabel Worksheet,
    // lalu pakai hasilnya (tetap terpakai walaupun penyimpanan gagal).
    private async Task<List<AccountLine>> RebuildAsync(Guid userId, Period period, Dictionary<int, string> roles)
    {
        var result = await _worksheetService.GetWorksheetAsync(userId);
        if (!result.HasPeriodSelected)
        {
            return new List<AccountLine>();
        }

        if (result.PeriodId == period.Id)
        {
            try
            {
                await _worksheetService.SaveSnapshotAsync(userId, result);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Gagal menyimpan snapshot worksheet periode {PeriodId}.", period.Id);
            }
        }

        return result.Rows
            .Select(r => ToLine(
                r.AccountId,
                r.ReferenceNumber.ToString(CultureInfo.InvariantCulture),
                r.AccountName,
                r.Type,
                r.NormalBalanceIsDebit,
                r.AdjustedDebit,
                r.AdjustedCredit,
                roles))
            .ToList();
    }

    // Snapshot basi jika ada jurnal dibuat atau diubah sesudah snapshot disimpan. Jurnal yang dihapus dan
    // akun yang diubah tidak meninggalkan jejak waktu; keduanya membuang snapshot (WorksheetSnapshot.InvalidateAsync).
    private async Task<bool> HasChangesAfterAsync(Guid userId, DateTime? snapshotAt)
    {
        if (snapshotAt == null)
        {
            return true;
        }

        var since = snapshotAt.Value;
        return await _db.GeneralJournals
            .AsNoTracking()
            .AnyAsync(g => g.UserId == userId && (g.CreatedAt > since || (g.UpdatedAt != null && g.UpdatedAt > since)));
    }
}
