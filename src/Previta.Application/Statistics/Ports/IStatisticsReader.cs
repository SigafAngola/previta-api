namespace Previta.Application.Statistics.Ports;

/// <summary>
/// Agregações de leitura para o painel. Limitadas ao tenant activo (filtro global e RLS) e, quando indicado, a um
/// âmbito de empresas. As séries são esparsas: períodos sem registos não aparecem.
/// </summary>
public interface IStatisticsReader
{
    /// <param name="restrictTo">Âmbito de empresas (ABAC); vazio = todas as do tenant.</param>
    Task<OperationsSnapshot> ReadOperationsAsync(IReadOnlyList<Guid> restrictTo, DateTimeOffset admissionsFrom, int top, CancellationToken cancellationToken);

    /// <param name="withinScope">Âmbito de quem consulta; com âmbito, só conta memberships contidas nele (nunca um ADMIN).</param>
    Task<MemberTotals> ReadMembersAsync(IReadOnlyList<Guid> withinScope, CancellationToken cancellationToken);

    /// <summary>Medicina do trabalho: exames, aptidão e vigilância dos trabalhadores activos.</summary>
    /// <param name="restrictTo">Âmbito de empresas (ABAC); vazio = todas as do tenant.</param>
    /// <param name="now">Referência para "expirado", "a expirar" e "próximos dias".</param>
    /// <param name="completedFrom">Início da série mensal de exames concluídos.</param>
    Task<ClinicalSnapshot> ReadClinicalAsync(IReadOnlyList<Guid> restrictTo, DateTimeOffset now, DateTimeOffset completedFrom, int top, CancellationToken cancellationToken);

    /// <summary>Erros visíveis ao suporte da organização (a mesma regra da consulta de erros).</summary>
    Task<ErrorsSnapshot> ReadErrorsAsync(Guid tenantId, DateTimeOffset from, int top, CancellationToken cancellationToken);
}

public sealed record OperationsSnapshot(
    CompanyTotals Companies,
    WorkerTotals Workers,
    IReadOnlyList<MonthlyCount> Admissions,
    IReadOnlyList<CompanyLoad> Capacity,
    RankedCounts JobTitles);

public sealed record ErrorsSnapshot(IReadOnlyList<DailyErrors> Daily, IReadOnlyList<NamedCount> TopCodes);

/// <param name="Completed">Série esparsa de exames concluídos por mês.</param>
public sealed record ClinicalSnapshot(
    ExamStatusTotals Exams,
    SurveillanceTotals Surveillance,
    AptitudeTotals Aptitude,
    IReadOnlyList<MonthlyCount> Completed,
    IReadOnlyList<NamedCount> CompletedByKind,
    IReadOnlyList<CompanySurveillance> ByCompany);
