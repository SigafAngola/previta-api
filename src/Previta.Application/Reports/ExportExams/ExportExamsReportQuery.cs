using Previta.Application.Abstractions.Auditing;
using Previta.Application.Abstractions.Messaging;
using Previta.Application.Common;
using Previta.Application.Reports.Ports;
using Previta.Application.Security;
using Previta.Domain.Clinical.Exams;
using Previta.Domain.Identity;
using Previta.Domain.Organization.Companies;

namespace Previta.Application.Reports.ExportExams;

/// <summary>
/// Relatório (CSV) dos exames de medicina do trabalho: quem, quando, motivo, estado, aptidão, restrições, validade,
/// médico e se tem comprovativo. O período aplica-se à data de referência do exame (conclusão, marcação ou pedido).
/// O RH só exporta as suas empresas; a clínica exporta todas. Cada exportação fica auditada.
/// </summary>
public sealed record ExportExamsReportQuery(Guid? CompanyId, DateOnly? From, DateOnly? To, string? Status) : IQuery<ReportFile>;

internal sealed class ExportExamsReportQueryAuthorizer(AccessControl access)
    : TenantPermissionAuthorizer<ExportExamsReportQuery>(access, Permissions.ClinicalExamsRead);

internal sealed class ExportExamsReportQueryHandler(
    AccessControl access,
    ITenantContext context,
    IClinicalReportReader reader,
    IAuditWriter audit,
    TimeProvider clock) : IQueryHandler<ExportExamsReportQuery, ReportFile>
{
    public const string AuditAction = "reports.exams_export";

    public async Task<UseCaseResult<ReportFile>> HandleAsync(ExportExamsReportQuery request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (context.TenantId is not { } tenantId)
        {
            return AccessErrors.TenantRequired;
        }

        if (request.CompanyId is { } companyId && !access.CanAccessCompany(Permissions.ClinicalExamsRead, tenantId, companyId).Allowed)
        {
            return CompanyErrors.NotFound;
        }

        if (request.From is { } from && request.To is { } to && from > to)
        {
            return ReportErrors.PeriodInvalid;
        }

        var status = FilterParsing.ParseEnum<ExamStatus>(request.Status, "status");
        if (status.IsFailure)
        {
            return status.Error;
        }

        var filter = new ExamReportFilter(
            request.CompanyId,
            request.From is { } start ? new DateTimeOffset(start.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero) : null,
            request.To is { } end ? new DateTimeOffset(end.AddDays(1).ToDateTime(TimeOnly.MinValue), TimeSpan.Zero).AddTicks(-1) : null,
            status.Value);

        var rows = await reader.ReadExamsAsync(context.CompanyScope, filter, ReportErrors.MaxRows + 1, cancellationToken);
        if (rows.Count > ReportErrors.MaxRows)
        {
            return ReportErrors.TooLarge;
        }

        var table = new CsvTable(
            "Empresa", "NIF", "Trabalhador", "Documento", "Função", "Motivo", "Estado", "Pedido em", "Marcado para",
            "Concluído em", "Aptidão", "Restrições", "Válido até", "Médico", "Comprovativo", "Motivo do cancelamento");
        foreach (var row in rows)
        {
            table.Row(
                row.CompanyName,
                row.CompanyTaxNumber,
                row.WorkerName,
                row.WorkerDocument,
                row.JobTitle,
                ReportLabels.Of(row.Kind),
                ReportLabels.Of(row.Status),
                CsvTable.Date(row.RequestedAt),
                CsvTable.DateTime(row.ScheduledFor),
                CsvTable.Date(row.CompletedAt),
                ReportLabels.Of(row.Aptitude),
                row.Restrictions,
                CsvTable.Date(row.ValidUntil),
                row.ExaminedBy,
                ReportLabels.YesNo(row.HasDocument),
                row.CancellationReason);
        }

        await audit.WriteAsync(new AuditEntry(AuditAction, AuditOutcomes.Success, tenantId, context.UserId, "company", request.CompanyId, $"{rows.Count} exames"), cancellationToken);

        var today = DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime);
        return UseCaseResult<ReportFile>.Success(new ReportFile($"exames-{today:yyyy-MM-dd}.csv", CsvTable.ContentType, table.ToBytes()));
    }
}
