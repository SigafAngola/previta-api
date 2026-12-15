using Previta.Application.Abstractions.Auditing;
using Previta.Application.Abstractions.Messaging;
using Previta.Application.Common;
using Previta.Application.Security;
using Previta.Domain.Identity;

namespace Previta.Application.Reports.ExportAptitudeMap;

/// <summary>
/// Mapa de aptidão (CSV) para apresentar à Inspecção Geral do Trabalho (IGT): uma linha por trabalhador activo,
/// com o último exame concluído, a aptidão, as restrições, a validade, a situação (válido, a expirar, expirado,
/// sem exame) e o próximo exame marcado. O RH só exporta as suas empresas. Cada exportação fica auditada.
/// </summary>
public sealed record ExportAptitudeMapQuery(Guid? CompanyId) : IQuery<ReportFile>;

internal sealed class ExportAptitudeMapQueryAuthorizer(AccessControl access)
    : TenantPermissionAuthorizer<ExportAptitudeMapQuery>(access, Permissions.ClinicalExamsRead);

internal sealed class ExportAptitudeMapQueryHandler(ReportBuilder reports, ITenantContext context, IAuditWriter audit)
    : IQueryHandler<ExportAptitudeMapQuery, ReportFile>
{
    public const string AuditAction = "reports.aptitude_map_export";

    public async Task<UseCaseResult<ReportFile>> HandleAsync(ExportAptitudeMapQuery request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var built = await reports.AptitudeMapAsync(request.CompanyId, cancellationToken);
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
