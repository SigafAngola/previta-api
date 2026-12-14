using Previta.Application.Abstractions.Auditing;
using Previta.Application.Abstractions.Messaging;
using Previta.Application.Abstractions.Persistence;
using Previta.Application.Common;
using Previta.Application.Platform.Tenants;
using Previta.Application.Platform.Tenants.Ports;
using Previta.Application.Security;
using Previta.Domain.Platform.Tenants;

namespace Previta.Application.Organization.Profile.RenameOrganization;

internal sealed class RenameOrganizationCommandHandler(
    ITenantContext context,
    ITenantRepository tenants,
    IAuditWriter audit,
    IUnitOfWork unitOfWork) : ICommandHandler<RenameOrganizationCommand, TenantDto>
{
    public async Task<UseCaseResult<TenantDto>> HandleAsync(RenameOrganizationCommand request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        // Sempre a organização activa: o identificador nunca vem do pedido.
        if (context.TenantId is not { } tenantId)
        {
            return AccessErrors.TenantRequired;
        }

        var tenant = await tenants.GetByIdAsync(tenantId, cancellationToken);
        if (tenant is null)
        {
            return TenantErrors.NotFound;
        }

        if (!ConcurrencyErrors.Matches(request.ExpectedVersion, tenant.Version))
        {
            return ConcurrencyErrors.VersionMismatch;
        }

        var renamed = tenant.Rename(request.Name);
        if (renamed.IsFailure)
        {
            return renamed.Error;
        }

        if (!await unitOfWork.TrySaveChangesAsync(cancellationToken))
        {
            return ConcurrencyErrors.Conflict;
        }

        await audit.WriteAsync(new AuditEntry(RenameOrganizationCommand.AuditAction, AuditOutcomes.Success, tenant.Id, context.UserId, "tenant", tenant.Id), cancellationToken);
        return UseCaseResult<TenantDto>.Success(TenantDto.From(tenant));
    }
}
