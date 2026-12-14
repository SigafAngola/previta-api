using Previta.Application.Abstractions.Messaging;
using Previta.Application.Common;

namespace Previta.Application.Organization.Companies.RenameCompany;

internal sealed class RenameCompanyCommandHandler(CompanyAdministration administration) : ICommandHandler<RenameCompanyCommand, CompanyDto>
{
    public Task<UseCaseResult<CompanyDto>> HandleAsync(RenameCompanyCommand request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        return administration.ChangeAsync(request.CompanyId, request.ExpectedVersion, RenameCompanyCommand.AuditAction, company => company.Rename(request.Name), cancellationToken);
    }
}
