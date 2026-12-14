using FluentValidation;
using Previta.Domain.Platform.Tenants;

namespace Previta.Application.Platform.Tenants.CreateTenant;

internal sealed class CreateTenantCommandValidator : AbstractValidator<CreateTenantCommand>
{
    public CreateTenantCommandValidator()
    {
        RuleFor(c => c.Name).NotEmpty().WithMessage("O nome é obrigatório.").MaximumLength(Tenant.NameMaxLength);
        RuleFor(c => c.Code).NotEmpty().WithMessage("O código é obrigatório.").Length(TenantCode.MinLength, TenantCode.MaxLength);
    }
}
