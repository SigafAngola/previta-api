using Previta.Application.Abstractions.Messaging;
using Previta.Application.Common;
using Previta.Application.Organization.Companies.Ports;
using Previta.Application.Security;
using Previta.Domain.Identity;
using Previta.Domain.Organization.Companies;

namespace Previta.Application.Identity.AddMember;

internal sealed class AddMemberCommandHandler(ITenantContext context, AccessControl access, ICompanyRepository companies, MemberEnrollment enrollment)
    : ICommandHandler<AddMemberCommand, MemberView>
{
    public async Task<UseCaseResult<MemberView>> HandleAsync(AddMemberCommand request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (context.TenantId is not { } tenantId)
        {
            return AccessErrors.TenantRequired;
        }

        // ABAC: quem gere só algumas empresas (MANAGER) só dá acesso a essas, e nunca a todas (logo, nunca ADMIN).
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

        return await enrollment.EnrollAsync(tenantId, request, scope, cancellationToken);
    }
}
