using Previta.Application.Abstractions.Messaging;
using Previta.Application.Common;
using Previta.Application.Organization.Companies.Ports;
using Previta.Application.Security;
using Previta.Domain.Identity;
using Previta.Domain.Organization.Companies;

namespace Previta.Application.Identity.ChangeMemberAccess;

internal sealed class ChangeMemberAccessCommandHandler(AccessControl access, ICompanyRepository companies, MemberAdministration administration)
    : ICommandHandler<ChangeMemberAccessCommand, MemberView>
{
    public async Task<UseCaseResult<MemberView>> HandleAsync(ChangeMemberAccessCommand request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        // ABAC: o novo âmbito também tem de estar dentro do de quem altera (MANAGER).
        var scope = request.CompanyScope ?? [];
        if (!access.CoversScope(scope))
        {
            return IdentityErrors.ScopeOutsideOwn;
        }

        // Papéis clínicos dão acesso a dados de saúde: só quem vê toda a organização (ADMIN) os atribui.
        if (access.IsScoped && (request.Roles ?? []).Any(r => Roles.Clinical.Contains(r.Trim().ToUpperInvariant())))
        {
            return IdentityErrors.ClinicalRoleAdminOnly;
        }

        // ABAC: o âmbito só pode conter empresas do tenant activo.
        if (scope.Count > 0 && !await companies.AllExistInCurrentTenantAsync(scope, cancellationToken))
        {
            return CompanyErrors.NotFound;
        }

        return await administration.ChangeAsync(
            request.MembershipId,
            request.ExpectedVersion,
            ChangeMemberAccessCommand.AuditAction,
            membership => membership.ChangeAccess(request.Roles, scope),
            cancellationToken);
    }
}
