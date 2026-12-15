using Previta.Application.Abstractions.Auditing;
using Previta.Application.Abstractions.Messaging;
using Previta.Application.Abstractions.Persistence;
using Previta.Application.Common;
using Previta.Application.Organization.Companies.Ports;
using Previta.Application.Organization.Workers.Ports;
using Previta.Application.Security;
using Previta.Domain.Identity;
using Previta.Domain.Organization.Companies;
using Previta.Domain.Organization.Workers;

namespace Previta.Application.Organization.Workers.CreateWorker;

internal sealed class CreateWorkerCommandHandler(
    AccessControl access,
    ITenantContext context,
    ICompanyRepository companies,
    IWorkerRepository workers,
    IAuditWriter audit,
    IUnitOfWork unitOfWork,
    TimeProvider clock) : ICommandHandler<CreateWorkerCommand, WorkerDto>
{
    public async Task<UseCaseResult<WorkerDto>> HandleAsync(CreateWorkerCommand request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (context.TenantId is not { } tenantId)
        {
            return AccessErrors.TenantRequired;
        }

        // ABAC: empresa de outro tenant ou fora do âmbito responde como inexistente.
        var company = await companies.GetAsync(request.CompanyId, cancellationToken);
        if (company is null || !access.CanAccessCompany(Permissions.WorkersManage, company.TenantId, company.Id).Allowed)
        {
            return CompanyErrors.NotFound;
        }

        var created = Worker.Create(Guid.CreateVersion7(), tenantId, company.Id, request.ToProfile(), WorkerProfileInput.Today(clock));
        if (created.IsFailure)
        {
            return created.Error;
        }

        var worker = created.Value;
        if (worker.DocumentNumber is { } document && await workers.DocumentNumberExistsAsync(document, null, cancellationToken))
        {
            return WorkerErrors.DocumentNumberTaken;
        }

        if (worker.EmployeeNumber is { } number && await workers.EmployeeNumberExistsAsync(company.Id, number, null, cancellationToken))
        {
            return WorkerErrors.EmployeeNumberTaken;
        }

        // Limite de trabalhadores: a empresa ocupa a vaga e muda de versão na mesma gravação.
        var admitted = company.AdmitWorker();
        if (admitted.IsFailure)
        {
            return admitted.Error;
        }

        workers.Add(worker);
        if (!await unitOfWork.TrySaveChangesAsync(cancellationToken))
        {
            return ConcurrencyErrors.Conflict;
        }

        await audit.WriteAsync(new AuditEntry(CreateWorkerCommand.AuditAction, AuditOutcomes.Success, tenantId, context.UserId, "worker", worker.Id), cancellationToken);
        return UseCaseResult<WorkerDto>.Success(WorkerDto.From(worker, company));
    }
}
