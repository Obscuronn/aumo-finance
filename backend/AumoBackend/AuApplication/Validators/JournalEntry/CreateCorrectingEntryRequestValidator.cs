namespace AumoBackend.Validators.JournalEntry;

using AumoBackend.AuApplication.ViewModels;
using FluentValidation;

public class CreateCorrectingEntryRequestValidator : AbstractValidator<CreateCorrectingEntryRequest>
{
    private const int MaxLines = 200;

    // Keterangan baris disusun "Correcting {no. transaksi}: {alasan} - {keterangan baris}" dan harus muat di 250 karakter.
    private const int MaxReasonLength = 100;
    private const int MaxLineDescriptionLength = 100;

    private static readonly DateTime MinEntryDate = new(2000, 1, 1);
    private static readonly DateTime MaxEntryDate = new(2100, 12, 31);

    public CreateCorrectingEntryRequestValidator()
    {
        this.RuleFor(x => x.EntryDate)
            .Must(d => d >= MinEntryDate && d <= MaxEntryDate)
            .WithMessage("Entry date is invalid.");

        this.RuleFor(x => x.Reason)
            .Cascade(CascadeMode.Stop)
            .NotEmpty().WithMessage("Reason for correction is required.")
            .MaximumLength(MaxReasonLength).WithMessage($"Reason must not exceed {MaxReasonLength} characters.");

        this.RuleFor(x => x.Lines)
            .Cascade(CascadeMode.Stop)
            .NotNull().WithMessage("Journal lines are required.")
            .Must(l => l.Count <= MaxLines).WithMessage($"A journal entry cannot have more than {MaxLines} lines.")
            .Must(l => l.Count(IsEffective) >= 2).WithMessage("A journal entry must have at least two line items.")
            .Must(HaveBalancedTotals).WithMessage("Total debit must equal total credit before posting.");

        this.RuleForEach(x => x.Lines)
            .Where(IsEffective)
            .SetValidator(new JournalLineDtoValidator())
            .When(x => x.Lines != null);

        this.RuleForEach(x => x.Lines)
            .Where(l => l != null)
            .Must(l => (l.LineDescription ?? string.Empty).Length <= MaxLineDescriptionLength)
            .WithMessage($"Line description must not exceed {MaxLineDescriptionLength} characters.")
            .When(x => x.Lines != null);
    }

    private static bool IsEffective(JournalEntryLineDto line)
        => line != null && line.AccountId != 0 && (line.Debit != 0 || line.Credit != 0);

    private static bool HaveBalancedTotals(List<JournalEntryLineDto> lines)
    {
        var effective = lines.Where(IsEffective).ToList();
        decimal totalDebit = effective.Sum(l => l.Debit);
        decimal totalCredit = effective.Sum(l => l.Credit);
        return totalDebit == totalCredit && totalDebit > 0;
    }
}
