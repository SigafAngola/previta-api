using Previta.Application.Abstractions.Messaging;
using Previta.Application.Common;
using Previta.Domain.Identity;

namespace Previta.Application.Clinical.Exams.RemoveExamItem;

internal sealed class RemoveExamItemCommandHandler(ExamAdministration administration) : ICommandHandler<RemoveExamItemCommand, ExamDto>
{
    public Task<UseCaseResult<ExamDto>> HandleAsync(RemoveExamItemCommand request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        return administration.ChangeAsync(
            request.ExamId,
            request.ExpectedVersion,
            Permissions.ClinicalExamsManage,
            RemoveExamItemCommand.AuditAction,
            (exam, _, now) => Task.FromResult(exam.RemoveItem(request.ItemId, now)),
            cancellationToken);
    }
}
