using FluentValidation;

namespace Previta.Application.Identity.ChangeMemberAccess;

internal sealed class ChangeMemberAccessCommandValidator : AbstractValidator<ChangeMemberAccessCommand>
{
    public ChangeMemberAccessCommandValidator()
    {
        RuleFor(c => c.Roles).NotEmpty();
        RuleFor(c => c.CompanyScope).Must(s => s is null || s.Count <= MemberLimits.MaxCompanyScope);
    }
}
