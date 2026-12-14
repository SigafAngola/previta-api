using Previta.Application.Abstractions.Auditing;
using Previta.Application.Abstractions.Messaging;

namespace Previta.Application.Clinical.Exams.ScheduleExam;

/// <summary>Marcar ou remarcar a data de um exame aberto.</summary>
public sealed record ScheduleExamCommand(Guid ExamId, DateTimeOffset? ScheduledFor, long? ExpectedVersion) : ICommand<ExamDto>, IAuditedRequest
{
    public const string AuditAction = "clinical.exam_schedule";

    string IAuditedRequest.AuditAction => AuditAction;
}
