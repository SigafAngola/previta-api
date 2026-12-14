using Previta.Application.Abstractions.Messaging;
using Previta.Application.Clinical.ExamTypes.Ports;
using Previta.Application.Common;
using Previta.Domain.Clinical.ExamTypes;
using Previta.Domain.Common;

namespace Previta.Application.Clinical.ExamTypes.UpdateExamType;

internal sealed class UpdateExamTypeCommandHandler(ExamTypeAdministration administration, IExamTypeRepository types)
    : ICommandHandler<UpdateExamTypeCommand, ExamTypeDto>
{
    public Task<UseCaseResult<ExamTypeDto>> HandleAsync(UpdateExamTypeCommand request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var category = Enum.Parse<ExamTypeCategory>(request.Category!, ignoreCase: true);

        return administration.ChangeAsync(request.ExamTypeId, request.ExpectedVersion, UpdateExamTypeCommand.AuditAction, async type =>
        {
            var updated = type.Update(request.Name, category);
            if (updated.IsFailure)
            {
                return updated;
            }

            return await types.NameExistsAsync(type.Name, type.Id, cancellationToken) ? Result.Failure(ExamTypeErrors.NameTaken) : Result.Success();
        }, cancellationToken);
    }
}
