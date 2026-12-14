using Previta.Application.Abstractions.Auditing;
using Previta.Application.Abstractions.Persistence;
using Previta.Application.Clinical.Exams.Ports;
using Previta.Application.Common;
using Previta.Application.Security;
using Previta.Domain.Clinical.Exams;
using Previta.Domain.Common;

namespace Previta.Application.Clinical.Exams;

/// <summary>
/// Passos comuns às alterações de um exame: carregar no tenant activo, aplicar ABAC pela empresa do trabalhador
/// (fora do âmbito responde 404), verificar a versão do If-Match, aplicar com a hora actual, gravar e auditar.
/// </summary>
internal sealed class ExamAdministration(
    AccessControl access,
    ITenantContext context,
    IOccupationalExamRepository exams,
    ExamViews views,
    IAuditWriter audit,
    IUnitOfWork unitOfWork,
    TimeProvider clock)
{
    public async Task<UseCaseResult<ExamDto>> ChangeAsync(
        Guid examId,
        long? expectedVersion,
        string permission,
        string auditAction,
        Func<OccupationalExam, Guid, DateTimeOffset, Task<Result>> change,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(change);

        if (context.UserId is not { } userId)
        {
            return AccessErrors.Unauthenticated;
        }

        var exam = await exams.GetAsync(examId, cancellationToken);
        if (exam is null || !access.CanAccessCompany(permission, exam.TenantId, exam.CompanyId).Allowed)
        {
            return OccupationalExamErrors.NotFound;
        }

        if (!ConcurrencyErrors.Matches(expectedVersion, exam.Version))
        {
            return ConcurrencyErrors.VersionMismatch;
        }

        var changed = await change(exam, userId, clock.GetUtcNow());
        if (changed.IsFailure)
        {
            return changed.Error;
        }

        if (!await unitOfWork.TrySaveChangesAsync(cancellationToken))
        {
            return ConcurrencyErrors.Conflict;
        }

        await audit.WriteAsync(new AuditEntry(auditAction, AuditOutcomes.Success, exam.TenantId, userId, "exam", exam.Id), cancellationToken);
        return UseCaseResult<ExamDto>.Success(await views.BuildAsync(exam, cancellationToken));
    }
}
