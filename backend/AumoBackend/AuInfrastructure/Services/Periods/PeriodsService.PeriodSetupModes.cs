namespace AumoBackend.AuInfrastructure.Services.Periods;

using AumoBackend.AuApplication.Services.JournalEntry;
using AumoBackend.AuDomain.Domain;
using AumoBackend.AuDomain.Models;
using Microsoft.EntityFrameworkCore;

public partial class PeriodsService
{
    private async Task<CreatePeriodResult> CreatePeriodFromExistingAsync(
        Guid userId,
        string periodName,
        DateTime startDate,
        DateTime endDate,
        CreatePeriodRequest request)
    {
        var cashAccount = await this.db.ChartOfAccounts.FirstOrDefaultAsync(a => a.Id == request.CashAccountId && a.UserId == userId);
        var bankAccount = await this.db.ChartOfAccounts.FirstOrDefaultAsync(a => a.Id == request.BankAccountId && a.UserId == userId);
        var retainedAccount = await this.db.ChartOfAccounts.FirstOrDefaultAsync(a => a.Id == request.RetainedEarningsAccountId && a.UserId == userId);

        if (cashAccount == null || bankAccount == null || retainedAccount == null)
        {
            return new CreatePeriodResult { Success = false, Message = "One or more selected accounts could not be found." };
        }

        if (retainedAccount.Role != "RetainedEarnings")
        {
            return new CreatePeriodResult { Success = false, Message = "The selected Retained Earnings account is not a Retained Earnings account." };
        }

        var newPeriod = new Period
        {
            UserId = userId,
            PeriodName = periodName,
            StartDate = startDate,
            EndDate = endDate,
            IsClosed = false,
            IsSelected = false,
        };
        this.db.Periods.Add(newPeriod);
        await this.db.SaveChangesAsync();

        var opening = await this.AddOpeningBalanceJournalAsync(userId, startDate, retainedAccount);
        if (opening.Error != null)
        {
            return new CreatePeriodResult { Success = false, Message = opening.Error };
        }

        var carryInfo = opening.AccountCount > 0
            ? $" Saldo Awal journal created for {opening.AccountCount} permanent accounts."
            : " No previous period balances to carry forward.";

        return new CreatePeriodResult
        {
            Success = true,
            Message = $"Period {newPeriod.PeriodName} has been opened successfully.{carryInfo}",
            PeriodId = newPeriod.Id,
        };
    }

    private async Task<CreatePeriodResult> CreatePeriodWithNewAccountsAsync(
        Guid userId,
        string periodName,
        DateTime startDate,
        DateTime endDate,
        CreatePeriodRequest request)
    {
        if (!int.TryParse(request.CashAccountCode, out var cashCode)
            || !int.TryParse(request.BankAccountCode, out var bankCode)
            || !int.TryParse(request.RetainedEarningsAccountCode, out var retainedCode))
        {
            return new CreatePeriodResult { Success = false, Message = "Account reference codes must be numeric." };
        }

        if (cashCode == bankCode || cashCode == retainedCode || bankCode == retainedCode)
        {
            return new CreatePeriodResult { Success = false, Message = "Cash, Bank, and Retained Earnings accounts must use different reference numbers." };
        }

        var codeInUse = await this.db.ChartOfAccounts.AnyAsync(a => a.UserId == userId
            && (a.ReferenceNumber == cashCode || a.ReferenceNumber == bankCode || a.ReferenceNumber == retainedCode));
        if (codeInUse)
        {
            return new CreatePeriodResult { Success = false, Message = "One or more account reference numbers are already in use in your Chart of Accounts." };
        }

        var cashAccount = new ChartOfAccount { UserId = userId, ReferenceNumber = cashCode, AccountName = request.CashAccountName!.Trim(), Type = "Assets", Role = "CashAndEquivalents", IsActive = true };
        var bankAccount = new ChartOfAccount { UserId = userId, ReferenceNumber = bankCode, AccountName = request.BankAccountName!.Trim(), Type = "Assets", Role = "CashAndEquivalents", IsActive = true };
        var retainedAccount = new ChartOfAccount { UserId = userId, ReferenceNumber = retainedCode, AccountName = request.RetainedEarningsAccountName!.Trim(), Type = "Equity", Role = "RetainedEarnings", IsActive = true };

        this.db.ChartOfAccounts.AddRange(cashAccount, bankAccount, retainedAccount);

        var newPeriod = new Period
        {
            UserId = userId,
            PeriodName = periodName,
            StartDate = startDate,
            EndDate = endDate,
            IsClosed = false,
            IsSelected = false,
        };
        this.db.Periods.Add(newPeriod);
        await this.db.SaveChangesAsync();

        var cashBalance = request.CashBalance ?? 0;
        var bankBalance = request.BankBalance ?? 0;
        var totalOpeningBalance = cashBalance + bankBalance;

        if (totalOpeningBalance != 0)
        {
            var openingLines = new List<JournalLine>();
            if (cashBalance != 0)
            {
                openingLines.Add(new JournalLine(cashAccount.Id, "Saldo Awal", cashBalance, 0));
            }

            if (bankBalance != 0)
            {
                openingLines.Add(new JournalLine(bankAccount.Id, "Saldo Awal", bankBalance, 0));
            }

            openingLines.Add(new JournalLine(retainedAccount.Id, "Saldo Awal", 0, totalOpeningBalance));

            await this.posting.PostAsync(new PostJournalCommand(userId, "General", startDate, openingLines));
        }

        return new CreatePeriodResult
        {
            Success = true,
            Message = $"Period {newPeriod.PeriodName} has been opened successfully.",
            PeriodId = newPeriod.Id,
        };
    }
}
