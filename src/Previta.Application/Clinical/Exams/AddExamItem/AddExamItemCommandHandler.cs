using Previta.Application.Abstractions.Messaging;
using Previta.Application.Clinical.ExamTypes.Ports;
using Previta.Application.Common;
using Previta.Domain.Clinical.ExamTypes;
using Previta.Domain.Common;
using Previta.Domain.Identity;

namespace Previta.Application.Clinical.Exams.AddExamItem;

internal sealed class AddExamItemCommandHandler(ExamAdministration administration, IExamTypeRepository examTypes) : ICommandHandler<AddExamItemCommand, ExamDto>
{
    public Task<UseCaseResult<ExamDto>> HandleAsync(AddExamItemCommand request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        return administration.ChangeAsync(
            request.ExamId,
            request.ExpectedVersion,
            Permissions.ClinicalExamsManage,
            AddExamItemCommand.AuditAction,
            async (exam, _, now) =>
            {
                var type = await examTypes.GetAsync(request.ExamTypeId, cancellationToken);
                return type is null ? Result.Failure(ExamTypeErrors.NotFound) : exam.AddItem(type, now);
            },
            cancellationToken);
    }
}
