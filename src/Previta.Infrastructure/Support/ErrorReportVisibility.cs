using Microsoft.EntityFrameworkCore;
using Previta.Infrastructure.Persistence;

namespace Previta.Infrastructure.Support;

/// <summary>
/// Que erros o suporte de uma organização vê (ADR-023), aplicado também pelas políticas RLS de <c>ops.error_reports</c>:
/// os pedidos feitos na organização, os pedidos sem organização (ex.: login) de quem é seu membro, e os pedidos
/// anónimos (sem organização nem utilizador, ex.: login de um email sem conta).
/// </summary>
internal static class ErrorReportVisibility
{
    public static IQueryable<ErrorReport> For(PrevitaDbContext db, Guid tenantId) =>
        db.ErrorReports.AsNoTracking().Where(e =>
            e.TenantId == tenantId
            || (e.TenantId == null && e.UserId == null)
            || (e.TenantId == null && db.Memberships.IgnoreQueryFilters().Any(m => m.TenantId == tenantId && m.UserId == e.UserId)));
}
