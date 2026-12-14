using Previta.Application.Abstractions.Messaging;
using Previta.Application.Common;

namespace Previta.Application.Clinical.ExamTypes.DeactivateExamType;

internal sealed class DeactivateExamTypeCommandHandler(ExamTypeAdministration administration) : ICommandHandler<DeactivateExamTypeCommand, ExamTypeDto>
{
    public Task<UseCaseResult<ExamTypeDto>> HandleAsync(DeactivateExamTypeCommand request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        return administration.ChangeAsync(request.ExamTypeId, request.ExpectedVersion, DeactivateExamTypeCommand.AuditAction, type => Task.FromResult(type.Deactivate()), cancellationToken);
    }
}
