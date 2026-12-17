namespace AumoBackend.AuApi.Extensions;

using System.Linq;
using AumoBackend.AuApplication.ViewModels;
using AumoBackend.AuApplication.ViewModels.Reports;

public static class JournalEntryMappingExtensions
{
    public static CreateGeneralJournalRequest ToServiceRequest(this CreateJournalEntryRequest request)
    {
        return new CreateGeneralJournalRequest
        {
            JournalType = request.JournalType,
            EntryDate = request.EntryDate,
            CreatedAt = request.CreatedAt,
            Lines = request.Lines?.Select(l => new CreateGeneralJournalLineRequest
            {
                AccountId = l.AccountId,
                LineDescription = l.LineDescription,
                Debit = l.Debit,
                Credit = l.Credit
            }).ToList() ?? new()
        };
    }
}
