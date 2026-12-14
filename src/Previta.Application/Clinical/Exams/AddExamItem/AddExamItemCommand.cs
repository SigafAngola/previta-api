using Previta.Application.Abstractions.Auditing;
using Previta.Application.Abstractions.Messaging;

namespace Previta.Application.Clinical.Exams.AddExamItem;

/// <summary>Acrescentar um exame complementar do catálogo a um exame aberto.</summary>
public sealed record AddExamItemCommand(Guid ExamId, Guid ExamTypeId, long? ExpectedVersion) : ICommand<ExamDto>, IAuditedRequest
{
    public const string AuditAction = "clinical.exam_item_add";

    string IAuditedRequest.AuditAction => AuditAction;
}
