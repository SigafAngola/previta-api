using Previta.Application.Abstractions.Auditing;
using Previta.Application.Abstractions.Messaging;
using Previta.Application.Abstractions.Persistence;
using Previta.Application.Clinical.Exams.Ports;
using Previta.Application.Clinical.ExamTypes.Ports;
using Previta.Application.Common;
using Previta.Application.Organization.Workers.Ports;
using Previta.Application.Security;
using Previta.Domain.Clinical.Exams;
using Previta.Domain.Clinical.ExamTypes;
using Previta.Domain.Identity;
using Previta.Domain.Organization.Workers;

namespace Previta.Application.Clinical.Exams.RequestExam;

internal sealed class RequestExamCommandHandler(
    AccessControl access,
    ITenantContext context,
    IWorkerRepository workers,
    IExamTypeRepository examTypes,
    IOccupationalExamRepository exams,
    ExamViews views,
    IAuditWriter audit,
    IUnitOfWork unitOfWork,
    TimeProvider clock) : ICommandHandler<RequestExamCommand, ExamDto>
{
    public async Task<UseCaseResult<ExamDto>> HandleAsync(RequestExamCommand request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (context.TenantId is not { } tenantId || context.UserId is not { } userId)
        {
            return AccessErrors.TenantRequired;
        }

        // ABAC: trabalhador de outro tenant ou de empresa fora do âmbito responde como inexistente.
        var worker = await workers.GetAsync(request.WorkerId, cancellationToken);
        if (worker is null || !access.CanAccessCompany(Permissions.ClinicalExamsManage, worker.TenantId, worker.CompanyId).Allowed)
        {
            return WorkerErrors.NotFound;
        }

        if (worker.Status != WorkerStatus.Active)
        {
            return OccupationalExamErrors.WorkerInactive;
        }

        var ids = request.ExamTypeIds!.Distinct().ToList();
        var types = await examTypes.ListByIdsAsync(ids, cancellationToken);
        if (types.Count != ids.Count)
        {
            return ExamTypeErrors.NotFound;
        }

        var kind = Enum.Parse<ExamKind>(request.Kind!, ignoreCase: true);
        var created = OccupationalExam.Request(Guid.CreateVersion7(), tenantId, worker.CompanyId, worker.Id, kind, userId, request.ScheduledFor, types, clock.GetUtcNow());
        if (created.IsFailure)
        {
            return created.Error;
        }

        var exam = created.Value;
        exams.Add(exam);
        if (!await unitOfWork.TrySaveChangesAsync(cancellationToken))
        {
            return ConcurrencyErrors.Conflict;
        }

        await audit.WriteAsync(new AuditEntry(RequestExamCommand.AuditAction, AuditOutcomes.Success, tenantId, userId, "exam", exam.Id), cancellationToken);
        return UseCaseResult<ExamDto>.Success(await views.BuildAsync(exam, cancellationToken));
    }
}
