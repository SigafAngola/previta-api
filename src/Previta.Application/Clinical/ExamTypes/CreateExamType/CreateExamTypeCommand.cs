using Previta.Application.Abstractions.Auditing;
using Previta.Application.Abstractions.Messaging;
namespace Previta.Application.Clinical.ExamTypes.CreateExamType;

/// <summary>Acrescentar um exame complementar ao catálogo da organização.</summary>
public sealed record CreateExamTypeCommand(string? Name, string? Category) : ICommand<ExamTypeDto>, IAuditedRequest
{
    public const string AuditAction = "clinical.exam_type_create";

    string IAuditedRequest.AuditAction => AuditAction;
}
