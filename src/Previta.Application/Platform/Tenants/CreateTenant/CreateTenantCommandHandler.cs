using Previta.Application.Abstractions.Auditing;
using Previta.Application.Abstractions.Messaging;
using Previta.Application.Abstractions.Persistence;
using Previta.Application.Common;
using Previta.Application.Platform.Tenants.Ports;
using Previta.Application.Security;
using Previta.Domain.Platform.Tenants;

namespace Previta.Application.Platform.Tenants.CreateTenant;

internal sealed class CreateTenantCommandHandler(
    ITenantContext context,
    ITenantRepository tenants,
    IAuditWriter audit,
    IUnitOfWork unitOfWork) : ICommandHandler<CreateTenantCommand, TenantDto>
{
    public async Task<UseCaseResult<TenantDto>> HandleAsync(CreateTenantCommand request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var created = Tenant.Create(Guid.CreateVersion7(), request.Name, request.Code);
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

        await audit.WriteAsync(new AuditEntry(CreateTenantCommand.AuditAction, AuditOutcomes.Success, tenant.Id, context.UserId, "tenant", tenant.Id), cancellationToken);
        return UseCaseResult<TenantDto>.Success(TenantDto.From(tenant));
    }
}
