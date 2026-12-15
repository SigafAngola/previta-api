using Previta.Application.Common;
using Previta.Application.Reports.Ports;
using Previta.Application.Security;
using Previta.Domain.Clinical.Exams;
using Previta.Domain.Identity;
using Previta.Domain.Organization.Companies;

namespace Previta.Application.Reports;

/// <summary>Relatório já gerado: o ficheiro, um título legível e quantas linhas tem.</summary>
public sealed record BuiltReport(ReportFile File, string Title, int Rows, string RowsLabel);

/// <summary>
/// Gera os relatórios clínicos (CSV) para quem os descarrega ou os envia por email. Aplica o âmbito de empresas de quem
/// pede e só leva aptidão, restrições e validade, nunca resultados nem notas clínicas. Não audita: cada caso de uso
/// regista a sua acção (exportar ou enviar).
/// </summary>
internal sealed class ReportBuilder(AccessControl access, ITenantContext context, IClinicalReportReader reader, TimeProvider clock)
{
    public const string ExamsTitle = "Exames realizados e marcados";
    public const string AptitudeMapTitle = "Mapa de aptidão (IGT)";

    public async Task<UseCaseResult<BuiltReport>> ExamsAsync(Guid? companyId, DateOnly? from, DateOnly? to, string? status, CancellationToken cancellationToken)
    {
        if (CheckScope(companyId) is { } denied)
        {
            return denied;
        }

        if (from is { } start && to is { } end && start > end)
        {
            return ReportErrors.PeriodInvalid;
        }

        var parsed = FilterParsing.ParseEnum<ExamStatus>(status, "status");
        if (parsed.IsFailure)
        {
            return parsed.Error;
        }

        var filter = new ExamReportFilter(
            companyId,
            from is { } first ? new DateTimeOffset(first.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero) : null,
            to is { } last ? new DateTimeOffset(last.AddDays(1).ToDateTime(TimeOnly.MinValue), TimeSpan.Zero).AddTicks(-1) : null,
            parsed.Value);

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

        var today = DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime);
        var file = new ReportFile($"exames-{today:yyyy-MM-dd}.csv", CsvTable.ContentType, table.ToBytes());
        return UseCaseResult<BuiltReport>.Success(new BuiltReport(file, ExamsTitle, rows.Count, $"{rows.Count} exames"));
    }

    public async Task<UseCaseResult<BuiltReport>> AptitudeMapAsync(Guid? companyId, CancellationToken cancellationToken)
    {
        if (CheckScope(companyId) is { } denied)
        {
            return denied;
        }

        var now = clock.GetUtcNow();
        var rows = await reader.ReadAptitudeMapAsync(context.CompanyScope, companyId, now, ReportErrors.MaxRows + 1, cancellationToken);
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

        var file = new ReportFile($"mapa-de-aptidao-{today:yyyy-MM-dd}.csv", CsvTable.ContentType, table.ToBytes());
        return UseCaseResult<BuiltReport>.Success(new BuiltReport(file, AptitudeMapTitle, rows.Count, $"{rows.Count} trabalhadores"));
    }

    /// <summary>Empresa fora do âmbito de quem pede (ou de outro tenant): 404, sem revelar que existe.</summary>
    private Domain.Common.Error? CheckScope(Guid? companyId)
    {
        if (context.TenantId is not { } tenantId)
        {
            return AccessErrors.TenantRequired;
        }

        return companyId is { } id && !access.CanAccessCompany(Permissions.ClinicalExamsRead, tenantId, id).Allowed
            ? CompanyErrors.NotFound
            : null;
    }
}
