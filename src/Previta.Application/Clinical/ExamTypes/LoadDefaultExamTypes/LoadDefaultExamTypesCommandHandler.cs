using Previta.Application.Abstractions.Auditing;
using Previta.Application.Abstractions.Messaging;
using Previta.Application.Abstractions.Persistence;
using Previta.Application.Clinical.ExamTypes.Ports;
using Previta.Application.Common;
using Previta.Application.Security;
using Previta.Domain.Clinical.ExamTypes;

namespace Previta.Application.Clinical.ExamTypes.LoadDefaultExamTypes;

internal sealed class LoadDefaultExamTypesCommandHandler(ITenantContext context, IExamTypeRepository types, IAuditWriter audit, IUnitOfWork unitOfWork)
    : ICommandHandler<LoadDefaultExamTypesCommand, LoadDefaultExamTypesResult>
{
    public async Task<UseCaseResult<LoadDefaultExamTypesResult>> HandleAsync(LoadDefaultExamTypesCommand request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (context.TenantId is not { } tenantId)
        {
            return AccessErrors.TenantRequired;
        }

        var existing = await types.ListNamesAsync(cancellationToken);
        var added = 0;
        foreach (var (name, category) in ExamType.Defaults)
        {
            if (existing.Contains(name.ToLowerInvariant()))
            {
                continue;
            }

            types.Add(ExamType.Create(Guid.CreateVersion7(), tenantId, name, category).Value);
            added++;
        }

        if (added > 0 && !await unitOfWork.TrySaveChangesAsync(cancellationToken))
        {
            return ConcurrencyErrors.Conflict;
        }

        await audit.WriteAsync(new AuditEntry(LoadDefaultExamTypesCommand.AuditAction, AuditOutcomes.Success, tenantId, context.UserId, "exam_type", null, $"added={added}"), cancellationToken);
        return UseCaseResult<LoadDefaultExamTypesResult>.Success(new LoadDefaultExamTypesResult(added));
    }
}
