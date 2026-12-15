using Previta.Application.Abstractions.Auditing;
using Previta.Application.Abstractions.Messaging;
using Previta.Application.Common;
using Previta.Application.Security;
using Previta.Domain.Identity;

namespace Previta.Application.Reports.ExportExams;

/// <summary>
/// Relatório (CSV) dos exames de medicina do trabalho: quem, quando, motivo, estado, aptidão, restrições, validade,
/// médico e se tem comprovativo. O período aplica-se à data de referência do exame (conclusão, marcação ou pedido).
/// O RH só exporta as suas empresas; a clínica exporta todas. Cada exportação fica auditada.
/// </summary>
public sealed record ExportExamsReportQuery(Guid? CompanyId, DateOnly? From, DateOnly? To, string? Status) : IQuery<ReportFile>;

internal sealed class ExportExamsReportQueryAuthorizer(AccessControl access)
    : TenantPermissionAuthorizer<ExportExamsReportQuery>(access, Permissions.ClinicalExamsRead);

internal sealed class ExportExamsReportQueryHandler(ReportBuilder reports, ITenantContext context, IAuditWriter audit)
    : IQueryHandler<ExportExamsReportQuery, ReportFile>
{
    public const string AuditAction = "reports.exams_export";

    public async Task<UseCaseResult<ReportFile>> HandleAsync(ExportExamsReportQuery request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var built = await reports.ExamsAsync(request.CompanyId, request.From, request.To, request.Status, cancellationToken);
        if (built.Error is { } error)
        {
            return error;
        }

        await audit.WriteAsync(
            new AuditEntry(AuditAction, AuditOutcomes.Success, context.TenantId, context.UserId, "company", request.CompanyId, built.Value.RowsLabel),
            cancellationToken);
        return UseCaseResult<ReportFile>.Success(built.Value.File);
    }
}
