using Microsoft.EntityFrameworkCore;
using Previta.Application.Support.Ports;
using Previta.Infrastructure.Persistence;

namespace Previta.Infrastructure.Support;

/// <summary>
/// INSERT directo, independente das alterações pendentes do pedido (que falhou). A RLS só aceita linhas sem
/// organização ou da organização activa da sessão.
/// </summary>
internal sealed class ErrorReportWriter(PrevitaDbContext db, TimeProvider clock) : IErrorReportWriter
{
    public async Task WriteAsync(ErrorReportEntry entry, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(entry);

        var id = Guid.CreateVersion7();
        var now = clock.GetUtcNow();
        var reference = Cut(entry.Reference.ToLowerInvariant(), ErrorReport.ReferenceMaxLength);
        var code = Cut(entry.Code, ErrorReport.CodeMaxLength);
        var message = Cut(entry.Message, ErrorReport.MessageMaxLength);
        var note = entry.Note is null ? null : Cut(entry.Note, ErrorReport.NoteMaxLength);
        var method = Cut(entry.Method, ErrorReport.MethodMaxLength);
        var path = Cut(entry.Path, ErrorReport.PathMaxLength);

        await db.Database.ExecuteSqlInterpolatedAsync(
            $"""
            INSERT INTO ops.error_reports (id, reference, occurred_at, tenant_id, user_id, status, code, message, note, method, path)
            VALUES ({id}, {reference}, {now}, {entry.TenantId}, {entry.UserId}, {entry.Status}, {code}, {message}, {note}, {method}, {path})
            """,
            cancellationToken);
    }

    private static string Cut(string value, int max) => value.Length > max ? value[..max] : value;
}
