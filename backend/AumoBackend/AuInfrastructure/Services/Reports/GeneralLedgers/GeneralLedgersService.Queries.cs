using AumoBackend.AuApplication.Services.Reports.GeneralLedgers;
namespace AumoBackend.AuInfrastructure.Services.Reports.GeneralLedgers;

using System.Globalization;
using AumoBackend.AuApplication.ViewModels.Reports;
using AumoBackend.AuDomain.Domain;
using Microsoft.EntityFrameworkCore;

public partial class GeneralLedgersService : IGeneralLedgersService
{
    public async Task<BaseServiceResult<PermanentLedgerGroupedResponse>> GetPermanentLedgersAsync(Guid userId)
    {
        var period = await this.ResolveSelectedPeriodAsync(userId);
        if (period == null)
        {
            return new BaseServiceResult<PermanentLedgerGroupedResponse> { Success = false, Message = "No accounting period selected." };
        }

        // Staging dibangun ulang hanya bila berbeda dari hasil perhitungan jurnal periode (satu pemicu).
        var fresh = await this.EnsureFreshAsync(userId, period);
        if (!fresh.Success)
        {
            return new BaseServiceResult<PermanentLedgerGroupedResponse> { Success = false, Message = fresh.Message };
        }

        var flat = await this.FetchPermanentDtosAsync(userId, period.Id);
        var grouped = MapToGrouped(flat);

        return new BaseServiceResult<PermanentLedgerGroupedResponse>
        {
            Success = true,
            Data = new PermanentLedgerGroupedResponse { SelectedPeriodName = period.PeriodName, Accounts = grouped },
        };
    }

    public async Task<BaseServiceResult<TemporaryLedgerGroupedResponse>> GetTemporaryLedgersAsync(Guid userId)
    {
        var period = await this.ResolveSelectedPeriodAsync(userId);
        if (period == null)
        {
            return new BaseServiceResult<TemporaryLedgerGroupedResponse> { Success = false, Message = "No accounting period selected." };
        }

        // Staging dibangun ulang hanya bila berbeda dari hasil perhitungan jurnal periode (satu pemicu).
        var fresh = await this.EnsureFreshAsync(userId, period);
        if (!fresh.Success)
        {
            return new BaseServiceResult<TemporaryLedgerGroupedResponse> { Success = false, Message = fresh.Message };
        }

        var flat = await this.FetchTemporaryDtosAsync(userId, period.Id);
        var grouped = MapToGrouped(flat);

        decimal totalRev = flat.Where(x => AccountType.IsRevenue(AccountType.Normalize(x.AccountType))).Sum(x => x.Credit - x.Debit);
        decimal totalExp = flat.Where(x => AccountType.IsExpense(AccountType.Normalize(x.AccountType))).Sum(x => x.Debit - x.Credit);

        return new BaseServiceResult<TemporaryLedgerGroupedResponse>
        {
            Success = true,
            Data = new TemporaryLedgerGroupedResponse
            {
                SelectedPeriodName = period.PeriodName,
                NetIncomeBeforeClosing = totalRev - totalExp,
                Accounts = grouped
            },
        };
    }

    private Task<List<PermanentLedgerDto>> FetchPermanentDtosAsync(Guid userId, int periodId) =>
        this.db.GeneralLedgerPermanentAccounts.AsNoTracking().Include(x => x.Account)
           .Where(x => x.UserId == userId && x.PeriodId == periodId)
           .OrderBy(x => x.AccountId).ThenBy(x => x.EntryDate).ThenBy(x => x.Id)
           .Select(x => new PermanentLedgerDto { Id = (int)x.Id, AccountId = x.AccountId, AccountName = x.Account!.AccountName, AccountReferenceNumber = x.Account.ReferenceNumber, AccountType = x.Account.Type ?? string.Empty, JournalEntryId = x.JournalEntryId, JournalEntryLineId = x.JournalEntryLineId, EntryDate = x.EntryDate, TransactionNumber = x.TransactionNumber ?? string.Empty, LineDescription = x.LineDescription ?? string.Empty, Debit = x.Debit, Credit = x.Credit, RunningBalance = x.RunningBalance })
           .ToListAsync();

    private Task<List<TemporaryLedgerDto>> FetchTemporaryDtosAsync(Guid userId, int periodId) =>
        this.db.GeneralLedgerTemporaryAccounts.AsNoTracking().Include(x => x.Account)
           .Where(x => x.UserId == userId && x.PeriodId == periodId)
           .OrderBy(x => x.AccountId).ThenBy(x => x.EntryDate).ThenBy(x => x.Id)
           .Select(x => new TemporaryLedgerDto { Id = (int)x.Id, AccountId = x.AccountId, AccountName = x.Account!.AccountName, AccountReferenceNumber = x.Account.ReferenceNumber, AccountType = x.Account.Type ?? string.Empty, JournalEntryId = x.JournalEntryId, JournalEntryLineId = x.JournalEntryLineId, EntryDate = x.EntryDate, TransactionNumber = x.TransactionNumber ?? string.Empty, LineDescription = x.LineDescription ?? string.Empty, Debit = x.Debit, Credit = x.Credit, RunningBalance = x.RunningBalance })
           .ToListAsync();

    // TemporaryLedgerDto mewarisi PermanentLedgerDto, sehingga satu pemetaan melayani keduanya.
    private static List<LedgerAccountResponse> MapToGrouped(IEnumerable<PermanentLedgerDto> flat)
    {
        return flat.GroupBy(x => x.AccountId).Select(g =>
        {
            var first = g.First();
            bool isDebitNormal = IsDebitNormal(first.AccountType);
            var ordered = g.OrderBy(x => x.EntryDate).ThenBy(x => x.Id).ToList();
            decimal beginning = 0;
            if (ordered.Count > 0)
            {
                var f = ordered.First();
                beginning = GeneralLedgerBuilder.BeginningBalance(isDebitNormal, f.Debit, f.Credit, f.RunningBalance);
            }

            return new LedgerAccountResponse
            {
                AccountId = first.AccountId,
                ReferenceNumber = first.AccountReferenceNumber,
                AccountName = first.AccountName,
                AccountType = first.AccountType,
                Type = first.AccountType,
                NormalBalanceIsDebit = isDebitNormal,
                BeginningBalance = beginning,
                EndingBalance = ordered.LastOrDefault()?.RunningBalance ?? beginning,
                Lines = ordered.Select(x => new LedgerLineResponse
                {
                    JournalEntryId = x.JournalEntryId,
                    TransactionNumber = x.TransactionNumber,
                    EntryDate = x.EntryDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                    Description = x.LineDescription,
                    Debit = x.Debit,
                    Credit = x.Credit,
                    RunningBalance = x.RunningBalance
                }).ToList(),
            };
        }).OrderBy(x => x.ReferenceNumber).ToList();
    }
}
