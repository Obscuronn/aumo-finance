namespace AumoBackend.Validators.ChartOfAccounts;

using System.Globalization;
using AumoBackend.AuApplication.ViewModels;
using AumoBackend.AuDomain.Models;
using FluentValidation;

public class UpdateAccountRequestValidator : AbstractValidator<UpdateAccountRequestDto>
{
    public UpdateAccountRequestValidator()
    {
        this.RuleFor(x => x.AccountName).MustBeValidAccountName();
        this.RuleFor(x => x.Type).MustBeValidAccountType();
        this.RuleFor(x => x.Role!).MustBeValidAccountRole();

        this.RuleFor(x => x.ReferenceNumber)
            .Must(n => AccountClassificationHelper.ValidateReferenceNumber(n.ToString(CultureInfo.InvariantCulture)))
            .When(x => AccountClassificationHelper.IsKnownAccountType(x.Type))
            .WithMessage(r => $"Invalid reference number {r.ReferenceNumber} for category {r.Type}.");
    }
}
