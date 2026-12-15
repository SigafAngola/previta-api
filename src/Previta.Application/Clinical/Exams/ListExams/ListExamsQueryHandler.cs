using Previta.Application.Abstractions.Messaging;
using Previta.Application.Clinical.Exams.Ports;
using Previta.Application.Common;
using Previta.Application.Security;
using Previta.Domain.Clinical.Exams;

namespace Previta.Application.Clinical.Exams.ListExams;

internal sealed class ListExamsQueryHandler(ITenantContext context, IOccupationalExamRepository exams, TimeProvider clock)
    : IQueryHandler<ListExamsQuery, PagedResult<ExamSummaryDto>>
{
    public async Task<UseCaseResult<PagedResult<ExamSummaryDto>>> HandleAsync(ListExamsQuery request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var page = PageRequest.Create(request.Page, request.PageSize, request.Sort, request.Search, ExamSorting.Options);
        if (page.IsFailure)
        {
            return page.Error;
        }

        var status = FilterParsing.ParseEnum<ExamStatus>(request.Status, "status");
        if (status.IsFailure)
        {
            return status.Error;
        }

        var kind = FilterParsing.ParseEnum<ExamKind>(request.Kind, "kind");
        if (kind.IsFailure)
        {
            return kind.Error;
        }

        var aptitude = FilterParsing.ParseEnum<Aptitude>(request.Aptitude, "aptitude");
        if (aptitude.IsFailure)
        {
            return aptitude.Error;
        }

        var validity = FilterParsing.ParseEnum<ExamValidity>(request.Validity, "validity");
        if (validity.IsFailure)
        {
            return validity.Error;
        }

        var today = DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime);
        var query = new ExamListQuery(
            page.Value, status.Value, kind.Value, aptitude.Value, request.CompanyId, request.WorkerId, request.ExpiringBefore, validity.Value, today);

        // ABAC: com âmbito, só os exames dos trabalhadores das empresas da membership.
        return UseCaseResult<PagedResult<ExamSummaryDto>>.Success(await exams.ListAsync(query, context.CompanyScope, cancellationToken));
    }
}
