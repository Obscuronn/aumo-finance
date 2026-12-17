namespace AumoBackend.Validators.Queries;

using AumoBackend.AuApplication.ViewModels;
using FluentValidation;

public class GetDashboardQueryValidator : AbstractValidator<GetDashboardQuery>
{
    public GetDashboardQueryValidator()
    {
        this.RuleFor(x => x.Period)
            .Must(p => string.IsNullOrWhiteSpace(p)
                || p.Equals("monthly", StringComparison.OrdinalIgnoreCase)
                || p.Equals("annual", StringComparison.OrdinalIgnoreCase))
            .WithMessage("Period must be 'monthly' or 'annual'.");
    }
}
