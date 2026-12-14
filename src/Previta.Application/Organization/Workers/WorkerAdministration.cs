using Previta.Application.Abstractions.Auditing;
using Previta.Application.Abstractions.Persistence;
using Previta.Application.Common;
using Previta.Application.Organization.Companies.Ports;
using Previta.Application.Organization.Workers.Ports;
using Previta.Application.Security;
using Previta.Domain.Common;
using Previta.Domain.Identity;
using Previta.Domain.Organization.Companies;
using Previta.Domain.Organization.Workers;

namespace Previta.Application.Organization.Workers;

/// <summary>
/// Passos comuns às alterações de um trabalhador: carregar no tenant activo com a sua empresa, aplicar ABAC
/// (empresa fora do âmbito responde 404), verificar a versão do If-Match, aplicar, gravar e auditar.
/// A operação recebe também a empresa, porque activar e desactivar mexem no contador de vagas dela.
/// </summary>
internal sealed class WorkerAdministration(
    AccessControl access,
    ITenantContext context,
    IWorkerRepository workers,
    ICompanyRepository companies,
    IAuditWriter audit,
    IUnitOfWork unitOfWork)
{
    public async Task<UseCaseResult<WorkerDto>> ChangeAsync(
        Guid workerId,
        long? expectedVersion,
        string auditAction,
        Func<Worker, Company, Task<Result>> change,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(change);

        var worker = await workers.GetAsync(workerId, cancellationToken);
        var company = worker is null ? null : await companies.GetAsync(worker.CompanyId, cancellationToken);
        if (worker is null || company is null || !access.CanAccessCompany(Permissions.WorkersManage, worker.TenantId, worker.CompanyId).Allowed)
        {
            return WorkerErrors.NotFound;
        }

        if (!ConcurrencyErrors.Matches(expectedVersion, worker.Version))
        {
            return ConcurrencyErrors.VersionMismatch;
        }

        var changed = await change(worker, company);
        if (changed.IsFailure)
        {
            return changed.Error;
        }

        // A empresa também tem versão: duas reactivações em simultâneo para a última vaga não passam as duas.
        if (!await unitOfWork.TrySaveChangesAsync(cancellationToken))
        {
            return ConcurrencyErrors.Conflict;
        }

        await audit.WriteAsync(new AuditEntry(auditAction, AuditOutcomes.Success, worker.TenantId, context.UserId, "worker", worker.Id), cancellationToken);
        return UseCaseResult<WorkerDto>.Success(WorkerDto.From(worker, company));
    }
}
