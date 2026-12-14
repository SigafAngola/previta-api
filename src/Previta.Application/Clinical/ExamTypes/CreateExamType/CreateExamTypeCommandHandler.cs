using Previta.Application.Abstractions.Auditing;
using Previta.Application.Abstractions.Messaging;
using Previta.Application.Abstractions.Persistence;
using Previta.Application.Clinical.ExamTypes.Ports;
using Previta.Application.Common;
using Previta.Application.Security;
using Previta.Domain.Clinical.ExamTypes;

namespace Previta.Application.Clinical.ExamTypes.CreateExamType;

internal sealed class CreateExamTypeCommandHandler(ITenantContext context, IExamTypeRepository types, IAuditWriter audit, IUnitOfWork unitOfWork)
    : ICommandHandler<CreateExamTypeCommand, ExamTypeDto>
{
    public async Task<UseCaseResult<ExamTypeDto>> HandleAsync(CreateExamTypeCommand request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (context.TenantId is not { } tenantId)
        {
            return AccessErrors.TenantRequired;
        }

        var created = ExamType.Create(Guid.CreateVersion7(), tenantId, request.Name, Enum.Parse<ExamTypeCategory>(request.Category!, ignoreCase: true));
        if (created.IsFailure)
        {
            return created.Error;
        }

        var type = created.Value;
        if (await types.NameExistsAsync(type.Name, null, cancellationToken))
        {
            return ExamTypeErrors.NameTaken;
        }

        types.Add(type);
        if (!await unitOfWork.TrySaveChangesAsync(cancellationToken))
        {
            return ExamTypeErrors.NameTaken;
        }

        await audit.WriteAsync(new AuditEntry(CreateExamTypeCommand.AuditAction, AuditOutcomes.Success, tenantId, context.UserId, "exam_type", type.Id), cancellationToken);
        return UseCaseResult<ExamTypeDto>.Success(ExamTypeDto.From(type));
    }
}
