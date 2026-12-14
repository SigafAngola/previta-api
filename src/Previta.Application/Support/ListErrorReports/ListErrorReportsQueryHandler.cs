using Previta.Application.Abstractions.Messaging;
using Previta.Application.Common;
using Previta.Application.Security;
using Previta.Application.Support.Ports;
using Previta.Domain.Common;

namespace Previta.Application.Support.ListErrorReports;

internal sealed class ListErrorReportsQueryHandler(ITenantContext context, IErrorReportRepository reports)
    : IQueryHandler<ListErrorReportsQuery, PagedResult<ErrorReportDto>>
{
    public async Task<UseCaseResult<PagedResult<ErrorReportDto>>> HandleAsync(ListErrorReportsQuery request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var page = PageRequest.Create(request.Page, request.PageSize, request.Sort, request.Search, ErrorReportSorting.Options);
        if (page.IsFailure)
        {
            return page.Error;
        }

        if (request.Status is { } status && (status < 400 || status > 599))
        {
            return Error.Validation("FILTER.INVALID", "O filtro status tem de ser um código HTTP de erro (400 a 599).");
        }

        if (context.TenantId is not { } tenantId)
        {
            return UseCaseResult<PagedResult<ErrorReportDto>>.Success(new PagedResult<ErrorReportDto>([], page.Value.Page, page.Value.PageSize, 0));
        }

        return UseCaseResult<PagedResult<ErrorReportDto>>.Success(
            await reports.ListAsync(tenantId, new ErrorReportListQuery(page.Value, request.Status), cancellationToken));
    }
}
