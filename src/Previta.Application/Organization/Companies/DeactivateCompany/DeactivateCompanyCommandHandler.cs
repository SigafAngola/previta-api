using Previta.Application.Abstractions.Messaging;
using Previta.Application.Common;

namespace Previta.Application.Organization.Companies.DeactivateCompany;

internal sealed class DeactivateCompanyCommandHandler(CompanyAdministration administration) : ICommandHandler<DeactivateCompanyCommand, CompanyDto>
{
    public Task<UseCaseResult<CompanyDto>> HandleAsync(DeactivateCompanyCommand request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        return administration.ChangeAsync(request.CompanyId, request.ExpectedVersion, DeactivateCompanyCommand.AuditAction, company => company.Deactivate(), cancellationToken);
    }
}
