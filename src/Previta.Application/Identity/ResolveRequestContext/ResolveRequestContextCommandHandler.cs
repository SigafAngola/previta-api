using Previta.Application.Abstractions.Messaging;
using Previta.Application.Common;
using Previta.Application.Identity.Ports;
using Previta.Application.Platform.Tenants.Ports;
using Previta.Application.Security;
using Previta.Domain.Identity;
using Previta.Domain.Platform.Tenants;

namespace Previta.Application.Identity.ResolveRequestContext;

internal sealed class ResolveRequestContextCommandHandler(
    RequestContext context,
    ISessionRepository sessions,
    IUserRepository users,
    IMembershipRepository memberships,
    ITenantRepository tenants,
    TimeProvider clock) : ICommandHandler<ResolveRequestContextCommand, Unit>
{
    public async Task<UseCaseResult<Unit>> HandleAsync(ResolveRequestContextCommand request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var session = await sessions.GetAsync(request.SessionId, cancellationToken);
        var user = session?.UserId == request.UserId ? await users.GetByIdAsync(request.UserId, cancellationToken) : null;
        if (session is null || !session.IsActive(clock.GetUtcNow()) || user is null || user.Status != UserStatus.Active)
        {
            return RequestContextErrors.SessionRevoked;
        }

        Membership? membership;
        if (!string.IsNullOrEmpty(request.RequestedTenant))
        {
            membership = Guid.TryParse(request.RequestedTenant, out var tenantId)
                ? await memberships.GetActiveAsync(user.Id, tenantId, cancellationToken)
                : null;
            if (membership is null)
            {
                return RequestContextErrors.NotMember;
            }
        }
        else
        {
            // Sem header: com uma única membership activa, essa é o tenant activo; com várias, nenhum.
            var all = await memberships.ListActiveForUserAsync(user.Id, cancellationToken);
            membership = all.Count == 1 ? all[0] : null;
        }

        if (membership is not null)
        {
            var tenant = await tenants.GetByIdAsync(membership.TenantId, cancellationToken);
            if (tenant is null || (tenant.Status != TenantStatus.Active && !request.AllowSuspendedTenant))
            {
                return RequestContextErrors.TenantInactive;
            }
        }

        context.Initialize(
            user.Id,
            session.Id,
            membership?.TenantId,
            membership?.Id,
            EffectivePermissions.For(user, membership),
            membership?.CompanyScope ?? [],
            user.PlatformRole);

        return UseCaseResult<Unit>.Success(Unit.Value);
    }
}
