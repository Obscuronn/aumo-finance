namespace AumoBackend.Validators.JournalEntry;

using AumoBackend.ViewModels;

public class CreateJournalEntryRequestValidator : JournalEntryValidatorBase<CreateJournalEntryRequest>
{
    public CreateJournalEntryRequestValidator()
        : base(x => x.EntryDate, x => x.JournalType, x => x.Lines)
    {
    }
}
