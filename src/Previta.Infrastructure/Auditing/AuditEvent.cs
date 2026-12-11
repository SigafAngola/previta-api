namespace Previta.Infrastructure.Auditing;

/// <summary>
/// Linha do trilho de auditoria (schema <c>audit</c>). O papel da aplicação só tem INSERT nesta tabela.
/// O hash encadeado por tenant (ADR-012) chega numa fase seguinte.
/// </summary>
internal sealed class AuditEvent
{
    public Guid Id { get; set; }

    public DateTimeOffset OccurredAt { get; set; }

    public Guid? TenantId { get; set; }

    public Guid? ActorUserId { get; set; }

    public string Action { get; set; } = string.Empty;

    public string Outcome { get; set; } = string.Empty;

    public string? ResourceType { get; set; }

    public Guid? ResourceId { get; set; }

    public string? Reason { get; set; }

    public string? TraceId { get; set; }
}
