using Previta.Application.Security;
using Previta.Domain.Identity;

namespace Previta.Application.Organization.Companies.CreateCompany;

/// <summary>Exige <c>companies.manage</c> e uma membership sem âmbito: quem está limitado a empresas concretas não cria outras.</summary>
internal sealed class CreateCompanyCommandAuthorizer(AccessControl access, ITenantContext context) : IAuthorizer<CreateCompanyCommand>
{
    public Task<AccessDecision> AuthorizeAsync(CreateCompanyCommand request, CancellationToken cancellationToken)
    {
        var decision = access.CanInTenant(Permissions.CompaniesManage);
        if (decision.Allowed && context.CompanyScope.Count > 0)
        {
            decision = AccessDecision.Deny(Permissions.CompaniesManage, "membership com âmbito limitado");
        }

        return Task.FromResult(decision);
    }
}
