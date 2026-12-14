using Previta.Application.Abstractions.Auditing;
using Previta.Application.Abstractions.Messaging;
using Previta.Application.Common;
using Previta.Application.Reports.Ports;
using Previta.Application.Security;
using Previta.Domain.Clinical.Exams;
using Previta.Domain.Identity;
using Previta.Domain.Organization.Companies;

namespace Previta.Application.Reports.ExportAptitudeMap;

/// <summary>
/// Mapa de aptidão (CSV) para apresentar à Inspecção Geral do Trabalho (IGT): uma linha por trabalhador activo,
/// com o último exame concluído, a aptidão, as restrições, a validade, a situação (válido, a expirar, expirado,
/// sem exame) e o próximo exame marcado. O RH só exporta as suas empresas. Cada exportação fica auditada.
/// </summary>
public sealed record ExportAptitudeMapQuery(Guid? CompanyId) : IQuery<ReportFile>;

internal sealed class ExportAptitudeMapQueryAuthorizer(AccessControl access)
    : TenantPermissionAuthorizer<ExportAptitudeMapQuery>(access, Permissions.ClinicalExamsRead);

internal sealed class ExportAptitudeMapQueryHandler(
    AccessControl access,
    ITenantContext context,
    IClinicalReportReader reader,
    IAuditWriter audit,
    TimeProvider clock) : IQueryHandler<ExportAptitudeMapQuery, ReportFile>
{
    public const string AuditAction = "reports.aptitude_map_export";

    public async Task<UseCaseResult<ReportFile>> HandleAsync(ExportAptitudeMapQuery request, CancellationToken cancellationToken)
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

        var now = clock.GetUtcNow();
        var rows = await reader.ReadAptitudeMapAsync(context.CompanyScope, request.CompanyId, now, ReportErrors.MaxRows + 1, cancellationToken);
        if (rows.Count > ReportErrors.MaxRows)
        {
            return ReportErrors.TooLarge;
        }

        var today = DateOnly.FromDateTime(now.UtcDateTime);
        var table = new CsvTable(
            "Empresa", "NIF", "Trabalhador", "Documento", "Função", "Situação", "Conforme", "Resultado", "Aptidão", "Restrições", "Válido até",
            "Último exame", "Motivo do último exame", "Médico", "Comprovativo", "Próximo exame marcado");
        foreach (var row in rows)
        {
            var status = Surveillance.StatusOf(row.LastCompletedAt is not null, row.ValidUntil, today);
            table.Row(
                row.CompanyName,
                row.CompanyTaxNumber,
                row.WorkerName,
                row.WorkerDocument,
                row.JobTitle,
                SurveillanceLabels.Of(status),
                ReportLabels.YesNo(Surveillance.IsCompliant(status)),
                SurveillanceLabels.Of(Surveillance.OutcomeOf(row.Aptitude)),
                ReportLabels.Of(row.Aptitude),
                row.Restrictions,
                CsvTable.Date(row.ValidUntil),
                CsvTable.Date(row.LastCompletedAt),
                ReportLabels.Of(row.LastKind),
                row.ExaminedBy,
                row.LastCompletedAt is null ? string.Empty : ReportLabels.YesNo(row.HasDocument),
                CsvTable.DateTime(row.NextScheduledFor));
        }

        await audit.WriteAsync(new AuditEntry(AuditAction, AuditOutcomes.Success, tenantId, context.UserId, "company", request.CompanyId, $"{rows.Count} trabalhadores"), cancellationToken);

        return UseCaseResult<ReportFile>.Success(new ReportFile($"mapa-de-aptidao-{today:yyyy-MM-dd}.csv", CsvTable.ContentType, table.ToBytes()));
    }
}
