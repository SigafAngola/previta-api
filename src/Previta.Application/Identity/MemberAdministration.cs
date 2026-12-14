using Previta.Application.Abstractions.Auditing;
using Previta.Application.Abstractions.Persistence;
using Previta.Application.Common;
using Previta.Application.Identity.Ports;
using Previta.Application.Security;
using Previta.Domain.Common;
using Previta.Domain.Identity;

namespace Previta.Application.Identity;

/// <summary>
/// Serviço de aplicação partilhado por <c>ChangeMemberAccess</c> e <c>RevokeMember</c>: carrega a membership do
/// tenant activo dentro do âmbito de quem gere, impede a auto-alteração, aplica a operação do agregado, grava,
/// audita e devolve a vista do membro.
/// <para>
/// Uma organização nunca fica sem ADMIN: só quem não tem âmbito (um ADMIN) alcança um ADMIN, e ninguém altera a
/// própria membership; logo, ao alterar ou revogar um ADMIN, resta sempre pelo menos quem o fez.
/// </para>
/// </summary>
internal sealed class MemberAdministration(
    ITenantContext context,
    AccessControl access,
    IMembershipRepository memberships,
    IUserRepository users,
    IAuditWriter audit,
    IUnitOfWork unitOfWork)
{
    public async Task<UseCaseResult<MemberView>> ChangeAsync(
        Guid membershipId,
        long? expectedVersion,
        string auditAction,
        Func<Membership, Result> operation,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(operation);

        if (context.TenantId is not { } tenantId)
        {
            return AccessErrors.TenantRequired;
        }

        // Fora do âmbito de quem gere (ex.: um MANAGER e um ADMIN) responde como inexistente.
        var membership = await memberships.GetInTenantAsync(tenantId, membershipId, cancellationToken);
        if (membership is null || !access.CoversScope(membership.CompanyScope.ToList()))
        {
            return IdentityErrors.MembershipNotFound;
        }

        if (membership.UserId == context.UserId)
        {
            return IdentityErrors.CannotChangeOwnMembership;
        }

        if (!ConcurrencyErrors.Matches(expectedVersion, membership.Version))
        {
            return ConcurrencyErrors.VersionMismatch;
        }

        var changed = operation(membership);
        if (changed.IsFailure)
        {
            return changed.Error;
        }

        if (!await unitOfWork.TrySaveChangesAsync(cancellationToken))
        {
            return ConcurrencyErrors.Conflict;
        }

        await audit.WriteAsync(
            new AuditEntry(auditAction, AuditOutcomes.Success, tenantId, context.UserId, "membership", membership.Id, string.Join(',', membership.Roles)),
            cancellationToken);

        var user = await users.GetByIdAsync(membership.UserId, cancellationToken);
        return user is null
            ? IdentityErrors.MembershipNotFound
            : UseCaseResult<MemberView>.Success(MemberView.From(membership, user));
    }
}
