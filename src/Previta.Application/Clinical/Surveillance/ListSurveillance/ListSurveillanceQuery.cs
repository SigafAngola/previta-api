using Previta.Application.Abstractions.Messaging;
using Previta.Application.Clinical.Surveillance.Ports;
using Previta.Application.Common;
using Previta.Application.Security;
using Previta.Domain.Clinical.Exams;
using Previta.Domain.Common;
using Previta.Domain.Identity;
using Previta.Domain.Organization.Companies;
using SurveillanceRule = Previta.Domain.Clinical.Exams.Surveillance;

namespace Previta.Application.Clinical.Surveillance.ListSurveillance;

/// <summary>
/// Exames vencidos e a vencer: os trabalhadores activos com a situação do último exame. Filtros: status
/// (Expired, Expiring, NeverExamined, Valid ou NonCompliant = vencidos e sem exame), outcome (Approved ou Failed),
/// companyId e q (nome ou documento). Ordenação por urgência por omissão. O RH só vê as suas empresas.
/// </summary>
public sealed record ListSurveillanceQuery(
    int? Page,
    int? PageSize,
    string? Sort,
    string? Search,
    string? Status,
    string? Outcome,
    Guid? CompanyId) : IQuery<PagedResult<SurveillanceRowDto>>;

internal sealed class ListSurveillanceQueryAuthorizer(AccessControl access)
    : TenantPermissionAuthorizer<ListSurveillanceQuery>(access, Permissions.ClinicalExamsRead);

internal sealed class ListSurveillanceQueryHandler(AccessControl access, ITenantContext context, ISurveillanceReader reader, TimeProvider clock)
    : IQueryHandler<ListSurveillanceQuery, PagedResult<SurveillanceRowDto>>
{
    public const string NonCompliant = "NonCompliant";

    public async Task<UseCaseResult<PagedResult<SurveillanceRowDto>>> HandleAsync(ListSurveillanceQuery request, CancellationToken cancellationToken)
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

        var page = PageRequest.Create(request.Page, request.PageSize, request.Sort, request.Search, SurveillanceSorting.Options);
        if (page.IsFailure)
        {
            return page.Error;
        }

        var statuses = ParseStatuses(request.Status);
        if (statuses.IsFailure)
        {
            return statuses.Error;
        }

        var outcome = FilterParsing.ParseEnum<ExamOutcome>(request.Outcome, "outcome");
        if (outcome.IsFailure)
        {
            return outcome.Error;
        }

        var today = DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime);
        var rows = await reader.ListAsync(context.CompanyScope, new SurveillanceFilter(statuses.Value, outcome.Value, request.CompanyId), page.Value, today, cancellationToken);
        return UseCaseResult<PagedResult<SurveillanceRowDto>>.Success(new PagedResult<SurveillanceRowDto>(
            rows.Items.Select(r => ToDto(r, today)).ToList(), rows.Page, rows.PageSize, rows.TotalCount));
    }

    private static Result<IReadOnlyList<SurveillanceStatus>> ParseStatuses(string? value)
    {
        if (string.Equals(value?.Trim(), NonCompliant, StringComparison.OrdinalIgnoreCase))
        {
            return Result<IReadOnlyList<SurveillanceStatus>>.Success([SurveillanceStatus.Expired, SurveillanceStatus.NeverExamined]);
        }

        var parsed = FilterParsing.ParseEnum<SurveillanceStatus>(value, "status");
        if (parsed.IsFailure)
        {
            return Error.Validation("FILTER.INVALID", $"Valor inválido para status. Valores permitidos: {string.Join(", ", Enum.GetNames<SurveillanceStatus>())}, {NonCompliant}.");
        }

        return Result<IReadOnlyList<SurveillanceStatus>>.Success(parsed.Value is { } one ? [one] : []);
    }

    private static SurveillanceRowDto ToDto(SurveillanceRow r, DateOnly today)
    {
        var status = SurveillanceRule.StatusOf(r.LastCompletedAt is not null, r.ValidUntil, today);
        return new SurveillanceRowDto(
            r.WorkerId,
            r.WorkerName,
            r.DocumentNumber,
            r.JobTitle,
            r.CompanyId,
            r.CompanyName,
            status.ToString(),
            SurveillanceRule.IsCompliant(status),
            SurveillanceRule.OutcomeOf(r.Aptitude)?.ToString(),
            r.LastExamId,
            r.LastKind?.ToString(),
            r.LastCompletedAt,
            r.Aptitude?.ToString(),
            r.Restrictions,
            r.ValidUntil,
            r.ValidUntil is { } until ? until.DayNumber - today.DayNumber : null,
            r.HasDocument,
            r.NextExamId,
            r.NextScheduledFor,
            r.HasPendingRequest);
    }
}
