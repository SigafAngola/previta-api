using FluentValidation;
using Previta.Application.Auditing;
using Previta.Application.Common;
using Previta.Application.Security;
using Previta.Domain.Identity;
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
    ITenantContext context,
    AccessControl access,
    ITenantRepository tenants,
    IAuditWriter audit,
    IUnitOfWork unitOfWork)
{
    public async Task<UseCaseResult<TenantDto>> HandleAsync(CreateTenantCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        var decision = access.CanOnPlatform(Permissions.PlatformTenantsManage);
        if (!decision.Allowed)
        {
            await audit.WriteAsync(new AuditEntry("platform.tenant_create", AuditOutcomes.Denied, ActorUserId: context.UserId, Reason: decision.Reason), cancellationToken);
            return AccessControl.ToError(decision, context);
        }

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

        await audit.WriteAsync(new AuditEntry("platform.tenant_create", AuditOutcomes.Success, tenant.Id, context.UserId, "tenant", tenant.Id), cancellationToken);
        return UseCaseResult<TenantDto>.Success(TenantDto.From(tenant));
    }
}
