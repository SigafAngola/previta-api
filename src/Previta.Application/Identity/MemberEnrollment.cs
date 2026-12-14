using Previta.Application.Abstractions.Auditing;
using Previta.Application.Abstractions.Persistence;
using Previta.Application.Common;
using Previta.Application.Identity.Ports;
using Previta.Application.Platform.Onboarding.Ports;
using Previta.Application.Platform.Tenants.Ports;
using Previta.Application.Security;
using Previta.Domain.Identity;
using Previta.Domain.Platform.Tenants;

namespace Previta.Application.Identity;

/// <summary>
/// Serviço de aplicação: inscreve um utilizador (existente ou novo) como membro de um tenant activo.
/// A password inicial só é usada se o utilizador ainda não existir; nunca altera a de uma conta existente.
/// </summary>
internal sealed class MemberEnrollment(
    ITenantContext context,
    ITenantRepository tenants,
    IUserRepository users,
    IMembershipRepository memberships,
    IPasswordHasher passwords,
    IWelcomeEmails emails,
    IAuditWriter audit,
    IUnitOfWork unitOfWork)
{
    public const string AuditAction = "identity.member_add";

    /// <param name="allowSuspendedTenant">
    /// Só a equipa PREVITA: uma organização nova nasce suspensa até ter licença, e o primeiro administrador tem de
    /// poder entrar para a submeter.
    /// </param>
    public async Task<UseCaseResult<MemberView>> EnrollAsync(
        Guid tenantId,
        IMemberRegistration data,
        IReadOnlyList<Guid> companyScope,
        CancellationToken cancellationToken,
        bool allowSuspendedTenant = false)
    {
        ArgumentNullException.ThrowIfNull(data);
        ArgumentNullException.ThrowIfNull(companyScope);

        var tenant = await tenants.GetByIdAsync(tenantId, cancellationToken);
        if (tenant is null || (tenant.Status != TenantStatus.Active && !(allowSuspendedTenant && tenant.Status == TenantStatus.Suspended)))
        {
            return TenantErrors.NotFound;
        }

        var email = EmailAddress.Create(data.Email);
        if (email.IsFailure)
        {
            return email.Error;
        }

        var user = await users.GetByEmailAsync(email.Value, cancellationToken);
        var isNewAccount = user is null;
        if (user is null)
        {
            var created = User.Create(Guid.CreateVersion7(), data.Email, data.DisplayName, passwords.Hash(data.InitialPassword!));
            if (created.IsFailure)
            {
                return created.Error;
            }

            user = created.Value;
            users.Add(user);
        }
        else if (await memberships.ExistsAsync(user.Id, tenantId, cancellationToken))
        {
            return IdentityErrors.MembershipExists;
        }

        var membership = Membership.Create(Guid.CreateVersion7(), tenantId, user.Id, data.Roles, companyScope);
        if (membership.IsFailure)
        {
            return membership.Error;
        }

        memberships.Add(membership.Value);
        if (!await unitOfWork.TrySaveChangesAsync(cancellationToken))
        {
            return IdentityErrors.MembershipExists;
        }

        await audit.WriteAsync(
            new AuditEntry(AuditAction, AuditOutcomes.Success, tenantId, context.UserId, "membership", membership.Value.Id, string.Join(',', membership.Value.Roles)),
            cancellationToken);

        // A password inicial nunca vai no email: o administrador comunica-a por outro canal ou o utilizador
        // usa "Esqueci-me da password".
        await emails.SendUserWelcomeAsync(
            new UserWelcomeEmail(user.Email.Value, user.DisplayName, tenant.Name, membership.Value.Roles, isNewAccount),
            cancellationToken);

        return UseCaseResult<MemberView>.Success(MemberView.From(membership.Value, user));
    }
}
