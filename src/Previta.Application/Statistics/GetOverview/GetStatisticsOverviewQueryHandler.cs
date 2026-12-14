using Previta.Application.Abstractions.Messaging;
using Previta.Application.Common;
using Previta.Application.Security;
using Previta.Application.Statistics.Ports;
using Previta.Domain.Identity;

namespace Previta.Application.Statistics.GetOverview;

internal sealed class GetStatisticsOverviewQueryHandler(ITenantContext context, IStatisticsReader reader, TimeProvider clock)
    : IQueryHandler<GetStatisticsOverviewQuery, StatisticsOverviewDto>
{
    public const int Months = 12;
    public const int Days = 30;
    public const int Top = 8;
    public const int CompanyRows = 20;

    public async Task<UseCaseResult<StatisticsOverviewDto>> HandleAsync(GetStatisticsOverviewQuery request, CancellationToken cancellationToken)
    {
        if (context.TenantId is not { } tenantId)
        {
            return AccessErrors.TenantRequired;
        }

        var now = clock.GetUtcNow();
        var firstMonth = new DateOnly(now.Year, now.Month, 1).AddMonths(-(Months - 1));
        var firstDay = DateOnly.FromDateTime(now.UtcDateTime).AddDays(-(Days - 1));

        var operations = await reader.ReadOperationsAsync(context.CompanyScope, StartOf(firstMonth), Top, cancellationToken);

        var members = context.Permissions.Contains(Permissions.MembersRead)
            ? await reader.ReadMembersAsync(context.CompanyScope, cancellationToken)
            : null;

        ErrorTotals? errors = null;
        if (context.Permissions.Contains(Permissions.SupportRead))
        {
            var snapshot = await reader.ReadErrorsAsync(tenantId, StartOf(firstDay), Top, cancellationToken);
            var daily = FillDays(snapshot.Daily, firstDay);
            var client = daily.Sum(d => d.Client);
            var server = daily.Sum(d => d.Server);
            errors = new ErrorTotals(client + server, client, server, daily, snapshot.TopCodes);
        }

        ClinicalTotals? clinical = null;
        if (context.Permissions.Contains(Permissions.ClinicalExamsRead))
        {
            var snapshot = await reader.ReadClinicalAsync(context.CompanyScope, now, StartOf(firstMonth), CompanyRows, cancellationToken);
            clinical = new ClinicalTotals(
                snapshot.Exams,
                snapshot.Surveillance,
                snapshot.Aptitude,
                FillMonths(snapshot.Completed, firstMonth),
                snapshot.CompletedByKind,
                snapshot.ByCompany);
        }

        return UseCaseResult<StatisticsOverviewDto>.Success(new StatisticsOverviewDto(
            now,
            context.CompanyScope.Count > 0,
            operations.Companies,
            operations.Workers,
            FillMonths(operations.Admissions, firstMonth),
            operations.Capacity,
            operations.JobTitles,
            members,
            errors,
            clinical));
    }

    private static DateTimeOffset StartOf(DateOnly day) => new(day.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero);

    /// <summary>Uma entrada por mês, com zero onde não houve admissões, para o gráfico não saltar meses.</summary>
    private static List<MonthlyCount> FillMonths(IReadOnlyList<MonthlyCount> sparse, DateOnly first)
    {
        var counts = sparse.ToDictionary(m => m.Month, m => m.Count);
        return Enumerable.Range(0, Months)
            .Select(i => first.AddMonths(i))
            .Select(month => new MonthlyCount(month, counts.GetValueOrDefault(month)))
            .ToList();
    }

    private static List<DailyErrors> FillDays(IReadOnlyList<DailyErrors> sparse, DateOnly first)
    {
        var counts = sparse.ToDictionary(d => d.Day);
        return Enumerable.Range(0, Days)
            .Select(i => first.AddDays(i))
            .Select(day => counts.TryGetValue(day, out var found) ? found : new DailyErrors(day, 0, 0))
            .ToList();
    }
}
