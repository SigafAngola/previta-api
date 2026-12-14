using Microsoft.EntityFrameworkCore;
using Previta.Application.Common;
using Previta.Application.Support;
using Previta.Application.Support.Ports;
using Previta.Domain.Identity;
using Previta.Infrastructure.Support;

namespace Previta.Infrastructure.Persistence.Repositories;

/// <summary>
/// A regra de visibilidade é aplicada aqui e, em profundidade, pelas políticas RLS de <c>ops.error_reports</c>.
/// </summary>
internal sealed class ErrorReportRepository(PrevitaDbContext db) : IErrorReportRepository
{
    public async Task<ErrorReportDto?> GetAsync(Guid tenantId, string reference, CancellationToken cancellationToken)
    {
        var row = await Visible(tenantId)
            .Where(r => r.Report.Reference == reference)
            .OrderByDescending(r => r.Report.OccurredAt)
            .FirstOrDefaultAsync(cancellationToken);
        return row is null ? null : ToDto(row);
    }

    public async Task<PagedResult<ErrorReportDto>> ListAsync(Guid tenantId, ErrorReportListQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);

        var rows = Visible(tenantId);
        if (query.Status is { } status)
        {
            rows = rows.Where(r => r.Report.Status == status);
        }

        if (query.Page.Search is { } search)
        {
            var pattern = QueryableExtensions.ContainsPattern(search);
            rows = rows.Where(r => EF.Functions.ILike(r.Report.Reference, pattern)
                || EF.Functions.ILike(r.Report.Code, pattern)
                || EF.Functions.ILike(r.Report.Path, pattern)
                || (r.Email != null && EF.Functions.ILike((string)(object)r.Email, pattern)));
        }

        var descending = query.Page.Sort.Descending;
        var sorted = query.Page.Sort.Field switch
        {
            ErrorReportSorting.Status => descending ? rows.OrderByDescending(r => r.Report.Status) : rows.OrderBy(r => r.Report.Status),
            ErrorReportSorting.Code => descending ? rows.OrderByDescending(r => r.Report.Code) : rows.OrderBy(r => r.Report.Code),
            _ => descending ? rows.OrderByDescending(r => r.Report.OccurredAt) : rows.OrderBy(r => r.Report.OccurredAt),
        };

        var page = await sorted.ThenByDescending(r => r.Report.Id).ToPagedAsync(query.Page, cancellationToken);
        return page.Map(ToDto);
    }

    private IQueryable<ReportRow> Visible(Guid tenantId) =>
        from e in ErrorReportVisibility.For(db, tenantId)
        join u in db.Users.AsNoTracking() on e.UserId equals (Guid?)u.Id into users
        from u in users.DefaultIfEmpty()
        select new ReportRow { Report = e, Email = u == null ? null : u.Email, DisplayName = u == null ? null : u.DisplayName };

    private static ErrorReportDto ToDto(ReportRow row) => new(
        row.Report.Id,
        row.Report.Reference,
        row.Report.OccurredAt,
        row.Report.Status,
        row.Report.Code,
        row.Report.Message,
        row.Report.Note,
        row.Report.Method,
        row.Report.Path,
        row.Report.UserId,
        row.Email?.Value,
        row.DisplayName);

    private sealed class ReportRow
    {
        public required ErrorReport Report { get; init; }

        public EmailAddress? Email { get; init; }

        public string? DisplayName { get; init; }
    }
}
