using FluentValidation;
using Previta.Domain.Organization.Companies;

namespace Previta.Application.Organization.Companies.RenameCompany;

internal sealed class RenameCompanyCommandValidator : AbstractValidator<RenameCompanyCommand>
{
    public RenameCompanyCommandValidator()
    {
        RuleFor(c => c.Name).NotEmpty().WithMessage("O nome é obrigatório.").MaximumLength(Company.NameMaxLength);
    }
}
