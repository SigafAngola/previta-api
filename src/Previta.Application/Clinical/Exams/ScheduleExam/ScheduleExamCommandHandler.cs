using Previta.Application.Abstractions.Messaging;
using Previta.Application.Common;
using Previta.Domain.Identity;

namespace Previta.Application.Clinical.Exams.ScheduleExam;

internal sealed class ScheduleExamCommandHandler(ExamAdministration administration) : ICommandHandler<ScheduleExamCommand, ExamDto>
{
    public Task<UseCaseResult<ExamDto>> HandleAsync(ScheduleExamCommand request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        return administration.ChangeAsync(
            request.ExamId,
            request.ExpectedVersion,
            Permissions.ClinicalExamsSchedule,
            ScheduleExamCommand.AuditAction,
            (exam, _, now) => Task.FromResult(exam.Schedule(request.ScheduledFor!.Value, now)),
            cancellationToken);
    }
}
