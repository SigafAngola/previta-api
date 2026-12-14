using Previta.Application.Abstractions.Auditing;
using Previta.Application.Abstractions.Persistence;
using Previta.Application.Common;
using Previta.Application.Organization.Companies.Ports;
using Previta.Application.Security;
using Previta.Domain.Common;
using Previta.Domain.Identity;
using Previta.Domain.Organization.Companies;

namespace Previta.Application.Organization.Companies;

/// <summary>
/// Passos comuns às alterações de uma empresa existente: carregar no tenant activo, aplicar ABAC
/// (fora do âmbito responde 404), verificar a versão do If-Match, gravar e auditar.
/// </summary>
internal sealed class CompanyAdministration(
    AccessControl access,
    ITenantContext context,
    ICompanyRepository companies,
    IAuditWriter audit,
    IUnitOfWork unitOfWork)
{
    public async Task<UseCaseResult<CompanyDto>> ChangeAsync(
        Guid companyId,
        long? expectedVersion,
        string auditAction,
        Func<Company, Result> change,
        CancellationToken cancellationToken)
    {
        var company = await companies.GetAsync(companyId, cancellationToken);
        if (company is null || !access.CanAccessCompany(Permissions.CompaniesManage, company.TenantId, company.Id).Allowed)
        {
            return CompanyErrors.NotFound;
        }

        if (!ConcurrencyErrors.Matches(expectedVersion, company.Version))
        {
            return ConcurrencyErrors.VersionMismatch;
        }

        var changed = change(company);
        if (changed.IsFailure)
        {
            return changed.Error;
        }

        if (!await unitOfWork.TrySaveChangesAsync(cancellationToken))
        {
            return ConcurrencyErrors.Conflict;
        }

        await audit.WriteAsync(new AuditEntry(auditAction, AuditOutcomes.Success, company.TenantId, context.UserId, "company", company.Id), cancellationToken);
        return UseCaseResult<CompanyDto>.Success(CompanyDto.From(company));
    }
}
