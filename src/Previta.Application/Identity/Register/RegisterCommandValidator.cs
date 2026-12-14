using FluentValidation;
using Previta.Domain.Identity;
using Previta.Domain.Platform.Tenants;

namespace Previta.Application.Identity.Register;

internal sealed class RegisterCommandValidator : AbstractValidator<RegisterCommand>
{
    public RegisterCommandValidator(AuthOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        RuleFor(c => c.OrganizationName).NotEmpty().WithMessage("O nome da organização é obrigatório.").MaximumLength(Tenant.NameMaxLength);
        RuleFor(c => c.DisplayName).NotEmpty().WithMessage("O seu nome é obrigatório.").MaximumLength(User.DisplayNameMaxLength);
        RuleFor(c => c.Email).NotEmpty().MaximumLength(EmailAddress.MaxLength);
        RuleFor(c => c.Password)
            .NotEmpty()
            .MinimumLength(options.MinPasswordLength).WithMessage($"A password tem de ter pelo menos {options.MinPasswordLength} caracteres.")
            .MaximumLength(1024);
    }
}
