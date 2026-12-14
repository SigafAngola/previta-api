using Previta.Application.Abstractions.Auditing;
using Previta.Application.Abstractions.Messaging;
namespace Previta.Application.Clinical.ExamTypes.DeactivateExamType;

/// <summary>Retirar um exame das escolhas novas. Os exames já pedidos não mudam.</summary>
public sealed record DeactivateExamTypeCommand(Guid ExamTypeId, long? ExpectedVersion) : ICommand<ExamTypeDto>, IAuditedRequest
{
    public const string AuditAction = "clinical.exam_type_deactivate";

    string IAuditedRequest.AuditAction => AuditAction;
}
