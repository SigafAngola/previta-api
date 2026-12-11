using FluentValidation;
using Previta.Application.Common;
using Previta.Domain.Platform.Tenants;

namespace Previta.Application.Platform.Tenants;

public sealed record CreateTenantCommand(string? Name, string? Code);

public sealed class CreateTenantValidator : AbstractValidator<CreateTenantCommand>
{
    public CreateTenantValidator()
    {
        RuleFor(c => c.Name)
            .NotEmpty().WithMessage("O nome é obrigatório.")
            .MaximumLength(Tenant.NameMaxLength);

        RuleFor(c => c.Code)
            .NotEmpty().WithMessage("O código é obrigatório.")
            .Length(TenantCode.MinLength, TenantCode.MaxLength);
    }
}

/// <summary>
/// Caso de uso: registar um novo tenant na plataforma.
/// </summary>
public sealed class CreateTenantHandler(
    IValidator<CreateTenantCommand> validator,
    ITenantRepository tenants,
    IUnitOfWork unitOfWork)
{
    public async Task<UseCaseResult<TenantDto>> HandleAsync(CreateTenantCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        var validation = await validator.ValidateAsync(command, cancellationToken);
        if (!validation.IsValid)
        {
            return UseCaseResult<TenantDto>.Invalid(validation.ToError());
        }

        var created = Tenant.Create(Guid.CreateVersion7(), command.Name, command.Code);
        if (created.IsFailure)
        {
            return created.Error;
        }

        var tenant = created.Value;

        if (await tenants.CodeExistsAsync(tenant.Code, cancellationToken))
        {
            return TenantErrors.CodeTaken;
        }

        tenants.Add(tenant);

        // A verificação acima não é atómica; a constraint única da base de dados decide em caso de corrida.
        if (!await unitOfWork.TrySaveChangesAsync(cancellationToken))
        {
            return TenantErrors.CodeTaken;
        }

        return UseCaseResult<TenantDto>.Success(TenantDto.From(tenant));
    }
}
