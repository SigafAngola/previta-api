using System.Diagnostics;
using Microsoft.EntityFrameworkCore;
using Previta.Application.Abstractions.Auditing;
using Previta.Application.Support;
using Previta.Infrastructure.Persistence;

namespace Previta.Infrastructure.Auditing;

/// <summary>
/// Escreve o evento de auditoria de imediato com um INSERT directo, independente das alterações pendentes do caso de uso.
/// Também anota o utilizador e a razão no <see cref="RequestSubject"/>, para que um erro sem sessão (ex.: login
/// falhado) chegue ao suporte da organização certa.
/// </summary>
internal sealed class AuditWriter(PrevitaDbContext db, TimeProvider clock, RequestSubject subject) : IAuditWriter
{
    public async Task WriteAsync(AuditEntry entry, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(entry);

        var id = Guid.CreateVersion7();
        var now = clock.GetUtcNow();
        var traceId = Activity.Current?.TraceId.ToString();
        var reason = entry.Reason is { Length: > 300 } r ? r[..300] : entry.Reason;
        if (entry.Outcome != AuditOutcomes.Success)
        {
            subject.Record(entry.ActorUserId, reason);
        }

        await db.Database.ExecuteSqlInterpolatedAsync(
            $"""
            INSERT INTO audit.events (id, occurred_at, tenant_id, actor_user_id, action, outcome, resource_type, resource_id, reason, trace_id)
            VALUES ({id}, {now}, {entry.TenantId}, {entry.ActorUserId}, {entry.Action}, {entry.Outcome}, {entry.ResourceType}, {entry.ResourceId}, {reason}, {traceId})
            """,
            cancellationToken);
    }
}
