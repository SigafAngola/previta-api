using Previta.Application.Abstractions.Messaging;
using Previta.Application.Common;

namespace Previta.Application.Clinical.ExamTypes.ActivateExamType;

internal sealed class ActivateExamTypeCommandHandler(ExamTypeAdministration administration) : ICommandHandler<ActivateExamTypeCommand, ExamTypeDto>
{
    public Task<UseCaseResult<ExamTypeDto>> HandleAsync(ActivateExamTypeCommand request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        return administration.ChangeAsync(request.ExamTypeId, request.ExpectedVersion, ActivateExamTypeCommand.AuditAction, type => Task.FromResult(type.Activate()), cancellationToken);
    }
}
