namespace AumoBackend.AuInfrastructure.Services.Reports.GeneralLedgers;

using AumoBackend.AuDomain.Domain;
using AumoBackend.AuDomain.Models;
using Microsoft.EntityFrameworkCore;

public partial class GeneralLedgersService
{
    public async Task<BaseServiceResult> RefreshGeneralLedgersAsync(Guid userId)
    {
        var selectedPeriod = await this.ResolveSelectedPeriodAsync(userId);
        if (selectedPeriod is null)
        {
            return new BaseServiceResult { Success = false, Message = "No period is currently selected." };
        }

        return await this.RebuildAsync(userId, selectedPeriod);
    }

    // Hapus staging periode, hitung ulang lewat fungsi murni, lalu simpan. Satu transaksi.
    private async Task<BaseServiceResult> RebuildAsync(Guid userId, AuDomain.Models.Period selectedPeriod)
    {
        var strategy = this.db.Database.CreateExecutionStrategy();
        return await strategy.ExecuteAsync(async () =>
        {
            this.db.ChangeTracker.Clear();
            await using var tx = await this.db.Database.BeginTransactionAsync();
            await UserPeriodLock.AcquireAsync(this.db, userId);
            try
            {
                await this.ClearLedgerDataForPeriodAsync(userId, selectedPeriod.Id);

                var ledgerSource = await LoadLedgerSourceAsync(userId, selectedPeriod);
                var lines = ledgerSource.Item1;
                var accountTypes = ledgerSource.Item2;

                if (lines.Count == 0)
                {
                    await tx.CommitAsync();
                    return new BaseServiceResult { Success = true, Message = $"General Ledger refreshed for period {selectedPeriod.PeriodName} (0 transactions found)." };
                }

                foreach (var row in GeneralLedgerBuilder.BuildLedger(lines, accountTypes))
                {
                    if (row.Bucket == LedgerBucket.Permanent)
                    {
                        this.db.GeneralLedgerPermanentAccounts.Add(new GeneralLedgerPermanentAccount { UserId = userId, PeriodId = selectedPeriod.Id, AccountId = row.AccountId, JournalEntryId = row.JournalEntryId, JournalEntryLineId = row.LineId, EntryDate = row.EntryDate, TransactionNumber = row.TransactionNumber, LineDescription = row.LineDescription, Debit = row.Debit, Credit = row.Credit, RunningBalance = row.RunningBalance });
                    }
                    else
                    {
                        this.db.GeneralLedgerTemporaryAccounts.Add(new GeneralLedgerTemporaryAccount { UserId = userId, PeriodId = selectedPeriod.Id, AccountId = row.AccountId, JournalEntryId = row.JournalEntryId, JournalEntryLineId = row.LineId, EntryDate = row.EntryDate, TransactionNumber = row.TransactionNumber, LineDescription = row.LineDescription, Debit = row.Debit, Credit = row.Credit, RunningBalance = row.RunningBalance });
                    }
                }

                await this.db.SaveChangesAsync();
                await tx.CommitAsync();
                return new BaseServiceResult { Success = true, Message = $"General Ledger refreshed for period {selectedPeriod.PeriodName}." };
            }
            catch (Exception ex)
            {
                await tx.RollbackAsync();
                return new BaseServiceResult { Success = false, Message = $"Failed to refresh: {ex.InnerException?.Message ?? ex.Message}" };
            }
        });
    }

    public async Task<BaseServiceResult> ClearSelectedPeriodLedgersAsync(Guid userId)
    {
        var period = await this.ResolveSelectedPeriodAsync(userId);
        if (period is null)
        {
            return new BaseServiceResult { Success = true, Message = "No period selected. Clear skipped." };
        }

        await this.ClearLedgerDataForPeriodAsync(userId, period.Id);
        return new BaseServiceResult { Success = true, Message = $"Cleared staging for period {period.PeriodName}." };
    }
}
