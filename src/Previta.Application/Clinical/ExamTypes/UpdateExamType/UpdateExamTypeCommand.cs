using Previta.Application.Abstractions.Auditing;
using Previta.Application.Abstractions.Messaging;
namespace Previta.Application.Clinical.ExamTypes.UpdateExamType;

/// <summary>Mudar o nome ou a categoria de um exame do catálogo. Os exames já pedidos guardam o nome antigo.</summary>
public sealed record UpdateExamTypeCommand(Guid ExamTypeId, string? Name, string? Category, long? ExpectedVersion) : ICommand<ExamTypeDto>, IAuditedRequest
{
    public const string AuditAction = "clinical.exam_type_update";

    string IAuditedRequest.AuditAction => AuditAction;
}
