using Previta.Application.Abstractions.Messaging;

namespace Previta.Application.Clinical.Exams.GetExam;

/// <summary>Um exame, com os dados clínicos só para a equipa clínica. Cada leitura clínica fica auditada.</summary>
public sealed record GetExamQuery(Guid ExamId) : IQuery<ExamDto>;
