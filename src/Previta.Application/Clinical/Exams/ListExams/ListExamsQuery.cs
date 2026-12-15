using Previta.Application.Abstractions.Messaging;
using Previta.Application.Common;

namespace Previta.Application.Clinical.Exams.ListExams;

/// <summary>
/// Exames do tenant activo, paginados e limitados ao âmbito de empresas. Filtros por estado, tipo, aptidão,
/// empresa, trabalhador e validade (<c>expiringBefore</c>: quem precisa de novo exame até essa data).
/// q pesquisa o nome ou o documento do trabalhador. <c>validity</c>: <c>Current</c> (exames actuais) ou <c>Expired</c>
/// (histórico de exames fora da validade, só de consulta).
/// </summary>
public sealed record ListExamsQuery(
    int? Page,
    int? PageSize,
    string? Sort,
    string? Search,
    string? Status,
    string? Kind,
    string? Aptitude,
    Guid? CompanyId,
    Guid? WorkerId,
    DateOnly? ExpiringBefore,
    string? Validity = null) : IQuery<PagedResult<ExamSummaryDto>>;
