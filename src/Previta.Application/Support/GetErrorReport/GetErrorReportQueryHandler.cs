using Previta.Application.Abstractions.Messaging;
using Previta.Application.Common;
using Previta.Application.Security;
using Previta.Application.Support.Ports;

namespace Previta.Application.Support.GetErrorReport;

internal sealed class GetErrorReportQueryHandler(ITenantContext context, IErrorReportRepository reports)
    : IQueryHandler<GetErrorReportQuery, ErrorReportDto>
{
    public async Task<UseCaseResult<ErrorReportDto>> HandleAsync(GetErrorReportQuery request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (context.TenantId is not { } tenantId)
        {
            return SupportErrors.ReportNotFound;
        }

        var reference = request.Reference!.Trim().ToLowerInvariant();
        var report = await reports.GetAsync(tenantId, reference, cancellationToken);
        return report is null ? SupportErrors.ReportNotFound : UseCaseResult<ErrorReportDto>.Success(report);
    }
}
