using Previta.Application.Abstractions.Messaging;
using Previta.Application.Common;

namespace Previta.Application.Organization.Companies.SetWorkerLimit;

internal sealed class SetWorkerLimitCommandHandler(CompanyAdministration administration) : ICommandHandler<SetWorkerLimitCommand, CompanyDto>
{
    public Task<UseCaseResult<CompanyDto>> HandleAsync(SetWorkerLimitCommand request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        return administration.ChangeAsync(
            request.CompanyId,
            request.ExpectedVersion,
            SetWorkerLimitCommand.AuditAction,
            company => company.SetWorkerLimit(request.MaxWorkers),
            cancellationToken);
    }
}
