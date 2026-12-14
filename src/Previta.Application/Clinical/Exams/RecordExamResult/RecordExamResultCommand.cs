using Previta.Application.Abstractions.Auditing;
using Previta.Application.Abstractions.Messaging;

namespace Previta.Application.Clinical.Exams.RecordExamResult;

/// <summary>Registar ou corrigir o resultado de um exame complementar (dado clínico).</summary>
public sealed record RecordExamResultCommand(Guid ExamId, Guid ItemId, string? Outcome, string? Result, DateTimeOffset? PerformedAt, long? ExpectedVersion) : ICommand<ExamDto>, IAuditedRequest
{
    public const string AuditAction = "clinical.exam_result_record";

    string IAuditedRequest.AuditAction => AuditAction;
}
