using FluentValidation;
using Previta.Domain.Platform.Tenants;

namespace Previta.Application.Organization.Profile.RenameOrganization;

internal sealed class RenameOrganizationCommandValidator : AbstractValidator<RenameOrganizationCommand>
{
    public RenameOrganizationCommandValidator()
    {
        RuleFor(c => c.Name).NotEmpty().WithMessage("O nome é obrigatório.").MaximumLength(Tenant.NameMaxLength);
    }
}
