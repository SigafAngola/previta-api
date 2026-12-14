using Previta.Application.Abstractions.Auditing;
using Previta.Application.Abstractions.Persistence;
using Previta.Application.Clinical.ExamTypes.Ports;
using Previta.Application.Common;
using Previta.Application.Security;
using Previta.Domain.Clinical.ExamTypes;
using Previta.Domain.Common;

namespace Previta.Application.Clinical.ExamTypes;

/// <summary>Passos comuns às alterações de um exame do catálogo: carregar, verificar a versão, aplicar, gravar e auditar.</summary>
internal sealed class ExamTypeAdministration(ITenantContext context, IExamTypeRepository types, IAuditWriter audit, IUnitOfWork unitOfWork)
{
    public async Task<UseCaseResult<ExamTypeDto>> ChangeAsync(
        Guid examTypeId,
        long? expectedVersion,
        string auditAction,
        Func<ExamType, Task<Result>> change,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(change);

        var type = await types.GetAsync(examTypeId, cancellationToken);
        if (type is null)
        {
            return ExamTypeErrors.NotFound;
        }

        if (!ConcurrencyErrors.Matches(expectedVersion, type.Version))
        {
            return ConcurrencyErrors.VersionMismatch;
        }

        var changed = await change(type);
        if (changed.IsFailure)
        {
            return changed.Error;
        }

        if (!await unitOfWork.TrySaveChangesAsync(cancellationToken))
        {
            return ConcurrencyErrors.Conflict;
        }

        await audit.WriteAsync(new AuditEntry(auditAction, AuditOutcomes.Success, type.TenantId, context.UserId, "exam_type", type.Id), cancellationToken);
        return UseCaseResult<ExamTypeDto>.Success(ExamTypeDto.From(type));
    }
}
