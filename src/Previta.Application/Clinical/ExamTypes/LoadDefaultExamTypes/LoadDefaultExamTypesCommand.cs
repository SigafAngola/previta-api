using Previta.Application.Abstractions.Auditing;
using Previta.Application.Abstractions.Messaging;
namespace Previta.Application.Clinical.ExamTypes.LoadDefaultExamTypes;

/// <summary>Acrescentar ao catálogo os exames base que ainda não existem (pelo nome). Pode repetir-se sem duplicar.</summary>
public sealed record LoadDefaultExamTypesCommand : ICommand<LoadDefaultExamTypesResult>, IAuditedRequest
{
    public const string AuditAction = "clinical.exam_type_defaults";

    string IAuditedRequest.AuditAction => AuditAction;
}

/// <summary>Quantos exames base foram acrescentados (0 quando já existiam todos).</summary>
public sealed record LoadDefaultExamTypesResult(int Added);
