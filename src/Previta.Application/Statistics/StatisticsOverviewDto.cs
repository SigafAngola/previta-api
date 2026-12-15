namespace Previta.Application.Statistics;

/// <summary>
/// Painel de estatísticas da organização activa (ADR-024). Respeita o âmbito de empresas (ABAC): quem tem âmbito só
/// conta as suas empresas. As secções <see cref="Members"/> e <see cref="Errors"/> só vêm com a permissão respectiva.
/// Os períodos são em UTC.
/// </summary>
/// <param name="Scoped">Os números estão limitados ao âmbito de empresas da membership.</param>
/// <param name="Admissions">Admissões (trabalhadores criados) por mês, nos últimos 12 meses, do mais antigo ao actual.</param>
/// <param name="Capacity">Empresas activas com mais trabalhadores activos, e o respectivo limite.</param>
/// <param name="JobTitles">Funções dos trabalhadores activos.</param>
/// <param name="Members">Utilizadores por papel; nulo sem <c>org.members.read</c>.</param>
/// <param name="Errors">Erros dos últimos 30 dias; nulo sem <c>org.support.read</c>.</param>
/// <param name="Clinical">Medicina do trabalho (exames, aptidão, vigilância); nulo sem <c>clinical.exams.read</c>.</param>
public sealed record StatisticsOverviewDto(
    DateTimeOffset GeneratedAt,
    bool Scoped,
    CompanyTotals Companies,
    WorkerTotals Workers,
    IReadOnlyList<MonthlyCount> Admissions,
    IReadOnlyList<CompanyLoad> Capacity,
    RankedCounts JobTitles,
    MemberTotals? Members,
    ErrorTotals? Errors,
    ClinicalTotals? Clinical = null);

/// <param name="WithLimit">Empresas activas com limite de trabalhadores.</param>
/// <param name="AtLimit">Empresas activas que atingiram o limite.</param>
public sealed record CompanyTotals(int Total, int Active, int Inactive, int WithLimit, int AtLimit);

/// <param name="LimitedCapacity">Soma dos limites das empresas activas com limite.</param>
/// <param name="LimitedActive">Trabalhadores activos nessas empresas.</param>
public sealed record WorkerTotals(int Total, int Active, int Inactive, int LimitedCapacity, int LimitedActive);

/// <param name="Month">Primeiro dia do mês.</param>
public sealed record MonthlyCount(DateOnly Month, int Count);

public sealed record CompanyLoad(Guid Id, string Name, int ActiveWorkers, int? MaxWorkers);

public sealed record NamedCount(string Name, int Count);

/// <param name="Top">As mais frequentes, por ordem decrescente.</param>
/// <param name="Other">Soma das restantes.</param>
/// <param name="Unspecified">Sem valor (ex.: trabalhador sem função).</param>
public sealed record RankedCounts(IReadOnlyList<NamedCount> Top, int Other, int Unspecified);

/// <param name="ByRole">Utilizadores activos por papel (ADMIN, MANAGER, USER).</param>
public sealed record MemberTotals(int Active, int Revoked, IReadOnlyList<NamedCount> ByRole);

/// <param name="Daily">Um dia por entrada, os últimos 30 dias, do mais antigo a hoje.</param>
/// <param name="TopCodes">Códigos de erro mais frequentes.</param>
public sealed record ErrorTotals(int Total, int ClientErrors, int ServerErrors, IReadOnlyList<DailyErrors> Daily, IReadOnlyList<NamedCount> TopCodes);

/// <param name="Client">Erros 4xx (pedido inválido, sem permissão, não encontrado…).</param>
/// <param name="Server">Erros 5xx (falhas do sistema).</param>
public sealed record DailyErrors(DateOnly Day, int Client, int Server);

/// <summary>
/// Medicina do trabalho no âmbito de quem consulta. A vigilância conta os trabalhadores activos pelo último exame
/// concluído de cada um: o que a empresa tem de mostrar à Inspecção Geral do Trabalho (IGT).
/// </summary>
/// <param name="Exams">Exames por estado (todos, desde sempre).</param>
/// <param name="Surveillance">Situação dos trabalhadores activos.</param>
/// <param name="Aptitude">Aptidão actual dos trabalhadores activos (último exame concluído).</param>
/// <param name="Completed">Exames concluídos por mês, nos últimos 12 meses.</param>
/// <param name="CompletedByKind">Exames concluídos nos últimos 12 meses, por motivo.</param>
/// <param name="ByCompany">Vigilância por empresa, as que precisam de mais atenção primeiro.</param>
public sealed record ClinicalTotals(
    ExamStatusTotals Exams,
    SurveillanceTotals Surveillance,
    AptitudeTotals Aptitude,
    IReadOnlyList<MonthlyCount> Completed,
    IReadOnlyList<NamedCount> CompletedByKind,
    IReadOnlyList<CompanySurveillance> ByCompany);

/// <param name="Requested">Pedidos à espera de marcação pela clínica.</param>
/// <param name="ScheduledNext7Days">Marcados para os próximos 7 dias.</param>
/// <param name="Scheduled">Marcados para hoje ou para a frente (os de data passada estão no histórico).</param>
/// <param name="ScheduledOverdue">Marcados para um dia que já passou sem serem concluídos: estão no histórico, inactivos.</param>
/// <param name="CompletedWithDocument">Concluídos com o comprovativo carregado pelo médico.</param>
public sealed record ExamStatusTotals(
    int Requested,
    int Scheduled,
    int ScheduledNext7Days,
    int ScheduledOverdue,
    int Completed,
    int CompletedWithDocument,
    int Cancelled);

/// <param name="UpToDate">Com aptidão válida por mais de 30 dias.</param>
/// <param name="Expiring">Aptidão vence nos próximos 30 dias (alerta).</param>
/// <param name="Expired">Aptidão vencida.</param>
/// <param name="NeverExamined">Sem nenhum exame concluído.</param>
/// <param name="Approved">Último exame: apto ou apto com restrições.</param>
/// <param name="Failed">Último exame: inapto ou inapto temporariamente.</param>
/// <param name="CompliancePercent">Activos que não estão vencidos nem sem exame, em percentagem inteira.</param>
public sealed record SurveillanceTotals(
    int ActiveWorkers,
    int UpToDate,
    int Expiring,
    int Expired,
    int NeverExamined,
    int Approved,
    int Failed,
    int CompliancePercent);

public sealed record AptitudeTotals(int Fit, int FitWithRestrictions, int TemporarilyUnfit, int Unfit);

/// <param name="Pending">Exames pedidos ou marcados.</param>
public sealed record CompanySurveillance(
    Guid Id,
    string Name,
    int ActiveWorkers,
    int UpToDate,
    int Expiring,
    int Expired,
    int NeverExamined,
    int Approved,
    int Failed,
    int Pending,
    int CompliancePercent);
