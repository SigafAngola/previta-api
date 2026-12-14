using Previta.Application.Abstractions.Auditing;
using Previta.Application.Abstractions.Messaging;

namespace Previta.Application.Clinical.Exams.CancelExam;

/// <summary>Cancelar um exame aberto, com motivo.</summary>
public sealed record CancelExamCommand(Guid ExamId, string? Reason, long? ExpectedVersion) : ICommand<ExamDto>, IAuditedRequest
{
    public const string AuditAction = "clinical.exam_cancel";

    string IAuditedRequest.AuditAction => AuditAction;
}
