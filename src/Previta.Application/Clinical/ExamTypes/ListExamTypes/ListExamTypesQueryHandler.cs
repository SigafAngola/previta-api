using Previta.Application.Abstractions.Messaging;
using Previta.Application.Clinical.ExamTypes.Ports;
using Previta.Application.Common;
using Previta.Domain.Clinical.ExamTypes;

namespace Previta.Application.Clinical.ExamTypes.ListExamTypes;

internal sealed class ListExamTypesQueryHandler(IExamTypeRepository types) : IQueryHandler<ListExamTypesQuery, PagedResult<ExamTypeDto>>
{
    public async Task<UseCaseResult<PagedResult<ExamTypeDto>>> HandleAsync(ListExamTypesQuery request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var page = PageRequest.Create(request.Page, request.PageSize, request.Sort, request.Search, ExamTypeSorting.Options);
        if (page.IsFailure)
        {
            return page.Error;
        }

        var status = FilterParsing.ParseEnum<ExamTypeStatus>(request.Status, "status");
        if (status.IsFailure)
        {
            return status.Error;
        }

        var category = FilterParsing.ParseEnum<ExamTypeCategory>(request.Category, "category");
        if (category.IsFailure)
        {
            return category.Error;
        }

        var result = await types.ListAsync(new ExamTypeListQuery(page.Value, status.Value, category.Value), cancellationToken);
        return UseCaseResult<PagedResult<ExamTypeDto>>.Success(result.Map(ExamTypeDto.From));
    }
}
