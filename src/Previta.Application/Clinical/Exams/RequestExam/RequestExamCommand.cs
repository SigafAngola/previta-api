using Previta.Application.Abstractions.Auditing;
using Previta.Application.Abstractions.Messaging;

namespace Previta.Application.Clinical.Exams.RequestExam;

/// <summary>Pedir um exame de medicina do trabalho para um trabalhador activo, com os exames complementares e, opcionalmente, a data.</summary>
public sealed record RequestExamCommand(Guid WorkerId, string? Kind, DateTimeOffset? ScheduledFor, IReadOnlyList<Guid>? ExamTypeIds)
    : ICommand<ExamDto>, IAuditedRequest
{
    public const string AuditAction = "clinical.exam_request";

    string IAuditedRequest.AuditAction => AuditAction;
}
