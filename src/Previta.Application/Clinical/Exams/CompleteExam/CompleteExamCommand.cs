using Previta.Application.Abstractions.Auditing;
using Previta.Application.Abstractions.Messaging;

namespace Previta.Application.Clinical.Exams.CompleteExam;

/// <summary>Concluir o exame e emitir a aptidão (ficha de aptidão). Só o médico do trabalho.</summary>
public sealed record CompleteExamCommand(Guid ExamId, string? Aptitude, string? ClinicalNotes, string? Restrictions, string? Recommendations, DateOnly? ValidUntil, long? ExpectedVersion) : ICommand<ExamDto>, IAuditedRequest
{
    public const string AuditAction = "clinical.exam_complete";

    string IAuditedRequest.AuditAction => AuditAction;
}
