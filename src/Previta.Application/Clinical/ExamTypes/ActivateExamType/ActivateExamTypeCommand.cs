using Previta.Application.Abstractions.Auditing;
using Previta.Application.Abstractions.Messaging;
namespace Previta.Application.Clinical.ExamTypes.ActivateExamType;

/// <summary>Voltar a disponibilizar um exame do catálogo.</summary>
public sealed record ActivateExamTypeCommand(Guid ExamTypeId, long? ExpectedVersion) : ICommand<ExamTypeDto>, IAuditedRequest
{
    public const string AuditAction = "clinical.exam_type_activate";

    string IAuditedRequest.AuditAction => AuditAction;
}
