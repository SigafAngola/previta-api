using FluentValidation;
using Previta.Domain.Identity;
using Previta.Domain.Organization.Companies;
using Previta.Domain.Platform.Billing;

namespace Previta.Application.Organization.Companies.CreateCompany;

internal sealed class CreateCompanyCommandValidator : AbstractValidator<CreateCompanyCommand>
{
    public CreateCompanyCommandValidator()
    {
        RuleFor(c => c.Name).NotEmpty().MaximumLength(Company.NameMaxLength);
        RuleFor(c => c.TaxNumber).NotEmpty().MaximumLength(TaxNumber.MaxLength);
        RuleFor(c => c.Email).NotEmpty().MaximumLength(EmailAddress.MaxLength);
        RuleFor(c => c.Phone).NotEmpty().MaximumLength(Company.PhoneMaxLength);
        RuleFor(c => c.Address).MaximumLength(Company.AddressMaxLength);
        RuleFor(c => c.ContactName).MaximumLength(Company.ContactNameMaxLength);
        RuleFor(c => c.EmployeeLimit).NotNull().InclusiveBetween(1, Subscription.MaxEmployeeLimit);
        RuleFor(c => c.Logo).NotNull().WithMessage("O logotipo da empresa é obrigatório.")
            .Must(l => l is null || l.Length <= CompanyLogo.MaxBytes).WithMessage("O logotipo tem no máximo 1 MB.");
    }
}
