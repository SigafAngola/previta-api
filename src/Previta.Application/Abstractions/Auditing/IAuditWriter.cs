namespace Previta.Application.Abstractions.Auditing;

/// <summary>
/// Trilho de auditoria append-only (ADR-012). Nunca recebe passwords, tokens nem dados clínicos.
/// </summary>
public interface IAuditWriter
{
    Task WriteAsync(AuditEntry entry, CancellationToken cancellationToken);
}

public sealed record AuditEntry(
    string Action,
    string Outcome,
    Guid? TenantId = null,
    Guid? ActorUserId = null,
    string? ResourceType = null,
    Guid? ResourceId = null,
    string? Reason = null);

public static class AuditOutcomes
{
    public const string Success = "success";
    public const string Denied = "denied";
    public const string Failure = "failure";
}
