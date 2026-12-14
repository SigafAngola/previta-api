using Previta.Application.Abstractions.Auditing;
using Previta.Application.Abstractions.Messaging;

namespace Previta.Application.Clinical.Exams.RemoveExamItem;

/// <summary>Retirar um exame complementar ainda sem resultado.</summary>
public sealed record RemoveExamItemCommand(Guid ExamId, Guid ItemId, long? ExpectedVersion) : ICommand<ExamDto>, IAuditedRequest
{
    public const string AuditAction = "clinical.exam_item_remove";

    string IAuditedRequest.AuditAction => AuditAction;
}
