using Previta.Domain.Common;

namespace Previta.Domain.Clinical.Exams;

// Sem dados clínicos: só identificadores e a conclusão que a entidade empregadora pode conhecer.

public sealed record ExamRequested(Guid ExamId, Guid TenantId, Guid WorkerId, ExamKind Kind) : DomainEvent;

public sealed record ExamCompleted(Guid ExamId, Guid TenantId, Guid WorkerId, Aptitude Aptitude, DateOnly? ValidUntil) : DomainEvent;

public sealed record ExamCancelled(Guid ExamId, Guid TenantId, Guid WorkerId) : DomainEvent;
