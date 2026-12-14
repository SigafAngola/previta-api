using Previta.Application.Abstractions.Messaging;
using Previta.Application.Common;
using Previta.Domain.Clinical.Exams;
using Previta.Domain.Identity;

namespace Previta.Application.Clinical.Exams.CompleteExam;

internal sealed class CompleteExamCommandHandler(ExamAdministration administration) : ICommandHandler<CompleteExamCommand, ExamDto>
{
    public Task<UseCaseResult<ExamDto>> HandleAsync(CompleteExamCommand request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var aptitude = Enum.Parse<Aptitude>(request.Aptitude!, ignoreCase: true);
        return administration.ChangeAsync(
            request.ExamId,
            request.ExpectedVersion,
            Permissions.ClinicalAptitudeIssue,
            CompleteExamCommand.AuditAction,
            (exam, userId, now) => Task.FromResult(exam.Complete(aptitude, request.ClinicalNotes, request.Restrictions, request.Recommendations, request.ValidUntil, userId, now)),
            cancellationToken);
    }
}
