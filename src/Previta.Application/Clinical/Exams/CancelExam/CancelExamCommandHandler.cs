using Previta.Application.Abstractions.Messaging;
using Previta.Application.Common;
using Previta.Domain.Identity;

namespace Previta.Application.Clinical.Exams.CancelExam;

internal sealed class CancelExamCommandHandler(ExamAdministration administration) : ICommandHandler<CancelExamCommand, ExamDto>
{
    public Task<UseCaseResult<ExamDto>> HandleAsync(CancelExamCommand request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        return administration.ChangeAsync(
            request.ExamId,
            request.ExpectedVersion,
            Permissions.ClinicalExamsManage,
            CancelExamCommand.AuditAction,
            (exam, _, now) => Task.FromResult(exam.Cancel(request.Reason, now)),
            cancellationToken);
    }
}
