using Previta.Application.Abstractions.Messaging;
using Previta.Application.Common;
using Previta.Domain.Clinical.Exams;
using Previta.Domain.Identity;

namespace Previta.Application.Clinical.Exams.RecordExamResult;

internal sealed class RecordExamResultCommandHandler(ExamAdministration administration) : ICommandHandler<RecordExamResultCommand, ExamDto>
{
    public Task<UseCaseResult<ExamDto>> HandleAsync(RecordExamResultCommand request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var outcome = Enum.Parse<ExamItemOutcome>(request.Outcome!, ignoreCase: true);
        return administration.ChangeAsync(
            request.ExamId,
            request.ExpectedVersion,
            Permissions.ClinicalResultsWrite,
            RecordExamResultCommand.AuditAction,
            (exam, userId, now) => Task.FromResult(exam.RecordResult(request.ItemId, outcome, request.Result, request.PerformedAt, userId, now)),
            cancellationToken);
    }
}
